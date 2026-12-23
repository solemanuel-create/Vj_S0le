using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato das abas do inspector após a reorganização 2026-12-23.
/// Antes a aba SISTEMA era gaveta (schedule + OSC + WALL + PROGRAM OUT)
/// e SAÍDA misturava áudio com transform de projetor. Agora cada aba =
/// uma função: FONTES (entradas+tracking), CAMADAS (composição), LUZ,
/// SISTEMA (schedule+OSC — automação/protocolos), SAÍDA (tudo de saída:
/// áudio monitor, transform, WALL, PROGRAM OUT). O teste verifica que
/// os Expanders estão DENTRO do painel da aba certa no XAML — mover um
/// bloco de aba sem atualizar ShowInspectorTab/Cfg*Tab quebraria a
/// navegação (foi o caso de CfgProgramOut_Click → "sistema"→"saida").
/// </summary>
public class InspectorTabContractTests
{
    private static string Xaml => File.ReadAllText(RepoFile("MainWindow.xaml"));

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

    /// <summary>Extrai o bloco de um TabPanel pelo x:Name até o próximo TabPanel ou fim do ScrollViewer.</summary>
    private static string PanelBlock(string name)
    {
        var xaml = Xaml;
        var start = xaml.IndexOf($"x:Name=\"{name}\"", StringComparison.Ordinal);
        Assert.True(start >= 0, $"{name} não encontrado");
        // retrocede ao "<StackPanel" que contém o x:Name
        var open = xaml.LastIndexOf("<StackPanel", start, StringComparison.Ordinal);
        Assert.True(open >= 0);
        // avança até o fechamento "</StackPanel>" balanceado — como os
        // painéis não aninham StackPanel de mesmo nível no topo, o primeiro
        // "</StackPanel>\n" seguido de outro "<StackPanel x:Name=\"TabPanel"
        // ou do fim do ScrollViewer delimita. Simplificação: próximo
        // "x:Name=\"TabPanel" ou "</ScrollViewer>".
        var nextPanel = xaml.IndexOf("x:Name=\"TabPanel", start + 10, StringComparison.Ordinal);
        var scrollEnd = xaml.IndexOf("</ScrollViewer>", start, StringComparison.Ordinal);
        var candidates = new[] { nextPanel, scrollEnd }.Where(i => i > start).ToArray();
        Assert.NotEmpty(candidates);
        var end = candidates.Min();
        return xaml.Substring(open, end - open);
    }

    [Fact]
    public void Wall_And_ProgramOut_Expanders_Live_Inside_Saida_Panel()
    {
        var saida = PanelBlock("TabPanelSaida");
        Assert.Contains("x:Name=\"WallSectionExp\"", saida);
        Assert.Contains("x:Name=\"ProgramOutSectionExp\"", saida);
        Assert.Contains("x:Name=\"OutTransformExp\"", saida);
    }

    [Fact]
    public void Sistema_Panels_Do_Not_Contain_Output_Expanders()
    {
        var schedule = PanelBlock("TabPanelSchedule");
        var sistemaa = PanelBlock("TabPanelSistemaA");
        var mapa = PanelBlock("TabPanelMapa");
        foreach (var (name, block) in new[] { ("schedule", schedule), ("sistemaa", sistemaa), ("mapa", mapa) })
        {
            Assert.DoesNotContain("x:Name=\"WallSectionExp\"", block);
            Assert.DoesNotContain("x:Name=\"ProgramOutSectionExp\"", block);
        }
        // SISTEMA = automação (schedule) + protocolo (OSC).
        Assert.Contains("x:Name=\"OscSectionExp\"", sistemaa);
        Assert.Contains("x:Name=\"ScheduleSectionExp\"", schedule);
    }

    [Fact]
    public void ProgramOut_Config_Button_Opens_Saida_Tab()
    {
        var code = string.Join("\n", Directory.GetFiles(RepoFile(), "MainWindow*.cs")
            .Select(File.ReadAllText));
        // O item de menu Dispositivos→Saída que foca o painel precisa abrir
        // a aba onde o expander realmente vive — regressão do move de aba.
        Assert.Contains("OpenInspectorExpander(ProgramOutSectionExp, \"saida\")", code);
        Assert.DoesNotContain("OpenInspectorExpander(ProgramOutSectionExp, \"sistema\")", code);
    }

    [Fact]
    public void Piano_Has_Own_Always_Visible_Strip_Outside_Status_Block()
    {
        var xaml = Xaml;
        var piano = xaml.IndexOf("x:Name=\"PianoSectionExp\"", StringComparison.Ordinal);
        var status = xaml.IndexOf("// STATUS DO SISTEMA", StringComparison.Ordinal);
        Assert.True(piano >= 0 && status >= 0);
        // Piano é uma FONTE de input (câmera→notas), não leitura de módulo:
        // vive na própria faixa sempre visível, acima do bloco de status.
        Assert.True(piano < status, "PianoSectionExp deve aparecer antes do bloco // STATUS DO SISTEMA");
        var statusBlock = xaml.Substring(status, xaml.IndexOf("</Border>", status, StringComparison.Ordinal) - status);
        Assert.DoesNotContain("PianoSectionExp", statusBlock);
    }

    [Fact]
    public void Tab_Visibility_Map_Covers_All_Panels()
    {
        var code = File.ReadAllText(RepoFile("MainWindow.Inspector.cs"));
        // ShowInspectorTab precisa mapear os 6 painéis — um painel esquecido
        // ficaria sempre visível ou nunca abriria.
        foreach (var panel in new[] { "TabPanelFontes", "TabPanelMapa", "TabPanelLuz", "TabPanelSchedule", "TabPanelSistemaA", "TabPanelSaida" })
            Assert.Contains($"SetPanelVis({panel}", code);
    }
}
