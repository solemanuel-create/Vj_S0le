using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato da barra de menus após a reorganização 2026-12-23 (Opções +
/// Configurações → Saída + Dispositivos). Regra de organização adotada
/// (convenção VJ — Resolume separa conteúdo/efeitos/saída):
///   Arquivo     — projeto
///   Saída       — tudo que determina o frame final (REC, fullscreen,
///                 test card, wall, program out, NDI out, qualidade, mídia)
///   Dispositivos— entradas de hardware e protocolos (drivers, áudio,
///                 câmera, Kinect, MIDI/OSC/DMX)
///   Efeitos     — shader/generativo/só-vídeo
///   Ajuda       — guias
/// O teste congela a ordem, proíbe menus órfãos de handler e garante que
/// o sync de checkmarks (scale:/media:/out:) varre a barra inteira —
/// antes iterava só OptionsMenuRoot e os itens movidos de menu
/// perderiam o check.
/// </summary>
public class MenuStructureContractTests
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

    private static string Xaml => File.ReadAllText(RepoFile("MainWindow.xaml"));

    /// <summary>Bloco do Menu da barra superior (do <Menu até </Menu>).</summary>
    private static string MenuBarBlock()
    {
        var xaml = Xaml;
        var start = xaml.IndexOf("<Menu ", StringComparison.Ordinal);
        Assert.True(start >= 0, "<Menu> da barra superior não encontrado");
        var end = xaml.IndexOf("</Menu>", start, StringComparison.Ordinal);
        Assert.True(end > start, "</Menu> não encontrado");
        return xaml.Substring(start, end - start);
    }

    [Fact]
    public void Top_Level_Menus_Are_The_Five_Coherent_Groups_In_Order()
    {
        var block = MenuBarBlock();
        // MenuItems de 1º nível: os que abrem com "<MenuItem Header=" no
        // início de linha com indentação de 8 espaços.
        var top = Regex.Matches(block, @"^\s{8}<MenuItem Header=""([^""]+)""", RegexOptions.Multiline)
            .Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(new[] { "Arquivo", "Saída", "Dispositivos", "Efeitos", "Ajuda" }, top);
    }

    [Fact]
    public void Every_MenuItem_Click_Handler_Exists()
    {
        var block = MenuBarBlock();
        var handlers = Regex.Matches(block, @"Click=""(\w+)""")
            .Select(m => m.Groups[1].Value).Distinct();
        var code = string.Join("\n", Directory.GetFiles(RepoFile(), "MainWindow*.cs")
            .Select(File.ReadAllText));
        foreach (var h in handlers)
            Assert.True(Regex.IsMatch(code, $@"void\s+{Regex.Escape(h)}\s*\("),
                $"MenuItem Click=\"{h}\" sem handler no code-behind");
    }

    [Fact]
    public void Output_Tagged_Items_Live_Under_Saida_Menu()
    {
        var block = MenuBarBlock();
        var saidaStart = block.IndexOf("Header=\"Saída\"", StringComparison.Ordinal);
        var dispositivosStart = block.IndexOf("Header=\"Dispositivos\"", StringComparison.Ordinal);
        Assert.True(saidaStart >= 0 && dispositivosStart > saidaStart);
        var saida = block.Substring(saidaStart, dispositivosStart - saidaStart);

        // Itens com Tag de saída/checkmark devem estar no menu Saída.
        foreach (var tag in new[] { "out:record", "out:testcard", "scale:1", "media:fill", "wall" })
            Assert.Contains($"Tag=\"{tag}\"", saida);
    }

    [Fact]
    public void Options_Sync_Scans_Whole_Menu_Bar()
    {
        var menus = File.ReadAllText(RepoFile("MainWindow.Menus.cs"));
        // SyncOptionsMenu não pode voltar a iterar um único menu nomeado —
        // itens com Tag podem estar em qualquer menu após a reorganização.
        Assert.Contains("MainMenuBar.Items", menus);
        Assert.DoesNotContain("OptionsMenuRoot", menus);
        var xaml = Xaml;
        Assert.Contains("x:Name=\"MainMenuBar\"", xaml);
        Assert.DoesNotContain("OptionsMenuRoot", xaml);
    }

    [Fact]
    public void Old_Menu_Names_Do_Not_Return()
    {
        var block = MenuBarBlock();
        Assert.DoesNotContain("Header=\"Opcoes\"", block);
        Assert.DoesNotContain("Header=\"Configuracoes\"", block);
        Assert.DoesNotContain("Header=\"Opções\"", block);
        Assert.DoesNotContain("Header=\"Configurações\"", block);
    }
}
