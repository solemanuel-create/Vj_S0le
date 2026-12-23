using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato da auto-expansão de seções colapsáveis. Regressão do bug
/// reportado em 2026-12-23: com um módulo ligado (piano, OSC, luz,
/// program-out, kinect, wall), os refreshes periódicos
/// (RefreshConsoleUi ~1 s e o tick GL por frame) re-executavam
/// `if (enabled && exp.IsExpanded == false) exp.IsExpanded = true;` —
/// o usuário clicava para fechar e a seção reabria sozinha no próximo
/// tick. A correção centraliza em AutoExpandSectionOnce: expande só na
/// transição off→on observada; depois o estado é do usuário.
/// O painel "Efeitos globais" (GenParamsBox) tinha uma segunda falha:
/// dois escritores de Visibility com condições diferentes (GlDraw olhava
/// só generativo, RefreshGenerativePanel generativo+shader) — a faixa
/// "Ajustes do efeito" abria/fechava sozinha. Ambos os lados devem usar
/// a mesma condição.
/// </summary>
public class ExpanderAutoExpandContractTests
{
    private static string RepoFile(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (Directory.GetFiles(dir.FullName, "Vj_S0le_0.slnx").Length > 0)
                break;
            dir = dir.Parent;
        }
        Assert.NotNull(dir);
        return Path.Combine(new[] { dir!.FullName, "Vj_S0le_0" }.Concat(parts).ToArray());
    }

    private static string AllWindowSources()
        => string.Join("\n", Directory.GetFiles(RepoFile(), "MainWindow*.cs")
            .Select(File.ReadAllText));

    [Fact]
    public void AutoExpand_Exists_And_Only_Expands_On_OffToOn_Transition()
    {
        var src = File.ReadAllText(RepoFile("MainWindow.ConsoleUi.cs"));
        Assert.Contains("_sectionWasEnabled", src);
        Assert.Contains("enabled && !was && !exp.IsExpanded", src);
        // O helper precisa gravar o estado mesmo quando desligado — senão a
        // transição nunca é detectada depois de um ciclo off.
        Assert.Contains("_sectionWasEnabled[key] = enabled;", src);
    }

    [Fact]
    public void No_Refresh_Path_Force_Expands_While_Enabled()
    {
        // O padrão antigo — expandir sempre que enabled — não pode voltar
        // em nenhum MainWindow*.cs (o único IsExpanded=true permitido é o
        // do próprio helper e os handlers iniciados pelo usuário).
        var all = AllWindowSources();
        var offenders = System.Text.RegularExpressions.Regex.Matches(all,
            @"if \([^\n]*Enabled[^\n]*\)\s*\n?\s*\w+\.IsExpanded = true")
            .Select(m => m.Value).ToList();
        Assert.Empty(offenders);
    }

    [Fact]
    public void All_Auto_Managed_Sections_Use_The_Helper()
    {
        var all = AllWindowSources();
        foreach (var key in new[] { "wall", "piano", "kinect", "light", "osc", "programout", "schedule" })
        {
            Assert.Contains($"AutoExpandSectionOnce(", all);
            Assert.Contains($", \"{key}\")", all);
        }
        // As 7 seções gerenciadas chamam o helper (piano/wall/kinect/light/osc/programout/schedule).
        Assert.Equal(7, System.Text.RegularExpressions.Regex.Matches(all, "AutoExpandSectionOnce\\(").Count - 1); // -1 = definição
    }

    [Fact]
    public void GenParamsBox_Visibility_Condition_Is_Consistent_Everywhere()
    {
        var gl = File.ReadAllText(RepoFile("MainWindow.GlDraw.cs"));
        var panels = File.ReadAllText(RepoFile("MainWindow.PlaybackPanels.cs"));

        // Os dois escritores devem usar a MESMA condição (generativo OU
        // shader) — a divergência causava o abre/fecha sozinho.
        Assert.Contains("g.Enabled || _shader?.Enabled == true", gl);
        Assert.Contains("g.Enabled || shaderOn", panels);
        // O lado do tick GL não pode voltar a olhar só o generativo.
        Assert.DoesNotContain("GenParamsBox.Visibility = g.Enabled ?", gl);
    }
}
