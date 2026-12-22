using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Vj_S0le_0;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato do smoke generativo. O probe antigo lia 1 pixel no centro e deu
/// falso negativo em `pointcloud` (a composição tinha 8-100% de area nao-preta
/// enquanto px=0,0,0). OpenGL/WinRT nao podem ser instanciados no host de
/// testes, então estes testes fixam no codigo-fonte a amostragem em grade da
/// composição e exercitam diretamente o parser que decide o gate do smoke.
/// </summary>
public class GenerativeProbeContractTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Vj_S0le_0.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Vj_S0le_0.slnx not found above " + AppContext.BaseDirectory);
    }

    private static string ReadSource(string relativePath)
        => File.ReadAllText(Path.Combine(RepoRoot(), relativePath));

    // RenderModule é partial (RenderModule.*.cs) — lê todas as partes.
    private static string ReadRenderModule()
        => string.Concat(Directory
            .GetFiles(Path.Combine(RepoRoot(), "Vj_S0le_0", "Render"), "RenderModule*.cs")
            .OrderBy(f => f)
            .Select(File.ReadAllText));

    private static string MethodBody(string source, string signature)
    {
        var start = source.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start >= 0, $"metodo '{signature}' nao encontrado");
        var open = source.IndexOf('{', start);
        Assert.True(open >= 0, $"chave de abertura de '{signature}' nao encontrada");
        var depth = 0;
        for (var i = open; i < source.Length; i++)
        {
            if (source[i] == '{') depth++;
            else if (source[i] == '}')
            {
                depth--;
                if (depth == 0) return source.Substring(start, i - start + 1);
            }
        }
        throw new InvalidOperationException($"chaves desbalanceadas em '{signature}'");
    }

    [Fact]
    public void GenerativeProbeReadsCompositionGridInsteadOfCenterPixel()
    {
        var render = ReadRenderModule();
        var method = MethodBody(render, "private void ProbeGenerative");

        // Depois do frame inteiro (shader incluido), nao dentro de DrawGenerative:
        // feedback/pointcloud sao escuros no primeiro frame da troca de modo.
        var drawGenerative = MethodBody(render, "private void DrawGenerative");
        Assert.DoesNotContain("ProbeGenerative(gl)", drawGenerative);
        var frameProbe = render.IndexOf("if (_probeFrameRequested) ProbeFrame(gl);", StringComparison.Ordinal);
        var genProbe = render.IndexOf("if (_probeGenRequested) ProbeGenerative(gl);", StringComparison.Ordinal);
        Assert.True(frameProbe >= 0 && genProbe > frameProbe,
            "o probe generativo deve rodar depois do ProbeFrame, sobre a composicao final");

        Assert.Contains("_compositionFrameActive", method);
        Assert.Contains("_compositionW", method);
        Assert.Contains("gl.BindFramebufferEXT(OpenGL.GL_FRAMEBUFFER_EXT, _compositionFbo[0])", method);
        Assert.Contains("GL_FRAMEBUFFER_BINDING_EXT", method);
        Assert.Contains("finally", method);
        Assert.Contains("const int GRID = 3", method);
        Assert.Contains("for (var gy = 0; gy < GRID; gy++)", method);
        Assert.Contains("for (var gx = 0; gx < GRID; gx++)", method);
        Assert.Contains("gl.ReadPixels(x, y, N, N, OpenGL.GL_RGBA, OpenGL.GL_UNSIGNED_BYTE, px)", method);
        Assert.DoesNotContain("ViewportWidth / 2", method);
        Assert.DoesNotContain(", 1, 1,", method);
    }

    [Fact]
    public void GenerativeProbeEmitsLiteralLitCountForTheGate()
    {
        var method = MethodBody(ReadRenderModule(),
            "private void ProbeGenerative");

        Assert.Contains("LastGenerativeProbe = $\"avg=", method);
        Assert.Contains("lit={nonBlack}/{samples}", method);
        Assert.DoesNotContain("px={px[0]}", method);
    }

    [Fact]
    public void ProbeNonBlackAcceptsGridAndLegacyFormats()
    {
        // Metodo privado e estatico: nao exige instancia nem STA do WPF.
        var parser = typeof(MainWindow).GetMethod("ProbeNonBlack", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(parser);

        var cases = new (string Probe, bool Expected)[]
        {
            ("avg=9,1:nonblack=41%:lit=947/2304", true),
            ("avg=0,2:nonblack=0%:lit=1/2304", true),  // arredondou a 0%, mas houve amostra acesa
            ("avg=0,0:nonblack=0%:lit=0/2304", false),
            ("px=0,0,0", false),
            ("px=30,40,50", true),
            ("error:boom", false),
            ("na", false)
        };
        foreach (var (probe, expected) in cases)
            Assert.Equal(expected, (bool)parser!.Invoke(null, new object[] { probe })!);
    }
}
