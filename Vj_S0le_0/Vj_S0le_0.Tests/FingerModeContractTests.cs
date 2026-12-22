using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato da Fase 24.8 — emissores de dedo com modo selecionavel
/// (glow/orbe/portal) nos shaders .fs. OpenGL/WinRT nao rodam no host de
/// testes, entao estes testes fixam no codigo-fonte: o setting persiste e
/// sanitiza, o renderer registra/escreve u_finger_mode, e todos os .fs da
/// biblioteca declaram o uniform e implementam os 3 modos.
/// </summary>
public class FingerModeContractTests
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

    private static string ReadRepo(params string[] parts)
        => File.ReadAllText(Path.Combine(new[] { RepoRoot() }.Concat(parts).ToArray()));

    // RenderModule é partial (RenderModule.*.cs) — o contrato cobre o
    // renderer inteiro, então lê todas as partes concatenadas.
    private static string ReadRenderModule()
        => string.Concat(Directory
            .GetFiles(Path.Combine(RepoRoot(), "Vj_S0le_0", "Render"), "RenderModule*.cs")
            .OrderBy(f => f)
            .Select(File.ReadAllText));

    [Fact]
    public void EveryFsShader_DeclaresFingerMode_AndImplementsThreeModes()
    {
        var dir = Path.Combine(RepoRoot(), "Vj_S0le_0", "ShaderLibrary");
        var files = Directory.GetFiles(dir, "*.fs");
        Assert.NotEmpty(files);
        foreach (var path in files)
        {
            var src = File.ReadAllText(path);
            var name = Path.GetFileName(path);
            Assert.Contains("uniform float u_finger_mode;", src);
            Assert.Contains("uniform float u_finger_l_on;", src);
            Assert.Contains("uniform float u_finger_pinch_r;", src);
            // Portal precisa do feed de video declarado (depth-fog ganhou na 24.8).
            Assert.Contains("uniform sampler2D u_video;", src);
            Assert.Contains("uniform float u_video_on;", src);
            // Os 3 ramos do modo: glow (suavidade radial), orbe (nucleo+rim)
            // e portal (mix com u_video fora das esferas).
            Assert.Contains("mode < 0.5", src);
            Assert.Contains("mode > 1.5 && u_video_on > 0.5", src);
            Assert.Contains("texture2D(u_video, fc)", src);
            Assert.Contains("fwidth(dL)", src);
        }
    }

    [Fact]
    public void RenderModule_Registers_AndWrites_FingerMode()
    {
        var render = ReadRenderModule();
        Assert.Contains("\"u_finger_mode\"", render);
        Assert.Contains("SetShaderUniform(gl, \"u_finger_mode\"", render);
        // Mapeamento: orb->1, portal->2, resto->0 (glow default).
        Assert.Contains("\"orb\"", render);
        Assert.Contains("\"portal\"", render);
    }

    [Fact]
    public void TrackingSettings_FingerMode_DefaultsToGlow()
    {
        var settings = new Vj_S0le_0.Project.TrackingSettings();
        Assert.Equal("glow", settings.FingerMode);
    }
}
