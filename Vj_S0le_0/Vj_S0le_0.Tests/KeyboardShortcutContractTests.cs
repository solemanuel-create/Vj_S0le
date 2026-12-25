using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato dos atalhos de teclado e botões: os handlers existem, os
/// atalhos não disparam durante edição de texto e painéis flutuantes
/// (janelas separadas) continuam recebendo as teclas. Regressão do bug
/// "S/G não trocam shader/generativo" — causa real: foco fora da janela
/// principal; estas regras tornam o comportamento explícito e testável.
/// </summary>
public class KeyboardShortcutContractTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Vj_S0le_0.slnx")))
            dir = dir.Parent;
        return dir?.FullName
            ?? throw new DirectoryNotFoundException("Vj_S0le_0.slnx not found above " + AppContext.BaseDirectory);
    }

    private static string ReadSource(string relativePath)
        => File.ReadAllText(Path.Combine(RepoRoot(), relativePath));

    private static string ReadMainWindowCode()
        => string.Concat(Directory
            .GetFiles(Path.Combine(RepoRoot(), "Vj_S0le_0"), "MainWindow*.cs")
            .OrderBy(f => f)
            .Select(File.ReadAllText));

    [Fact]
    public void EditingGuardBlocksSingleKeyShortcutsWhileTyping()
    {
        var cs = ReadMainWindowCode();

        // O guard precisa existir dentro de MainWindow_PreviewKeyDown e
        // antes dos atalhos de letra única (S shader, G generativo...).
        var handler = cs.IndexOf("MainWindow_PreviewKeyDown", StringComparison.Ordinal);
        Assert.True(handler >= 0, "MainWindow_PreviewKeyDown not found");
        var guard = cs.IndexOf("FocusedElement is System.Windows.Controls.Primitives.TextBoxBase", handler, StringComparison.Ordinal);
        var shaderKey = cs.IndexOf("Key.S && !e.IsRepeat", handler, StringComparison.Ordinal);
        var genKey = cs.IndexOf("Key.G && !e.IsRepeat", handler, StringComparison.Ordinal);
        Assert.True(guard > handler, "editing guard missing after PreviewKeyDown start");
        Assert.True(shaderKey > guard, "guard must precede the S (shader) shortcut");
        Assert.True(genKey > guard, "guard must precede the G (generative) shortcut");
        Assert.Contains("focusedCombo is { IsDropDownOpen: true }", cs);
        Assert.Contains("audioToggleFromClosedCombo", cs);
    }

    [Fact]
    public void FloatPanelsForwardKeysToMainWindowHandler()
    {
        var cs = ReadMainWindowCode();

        // Painel flutuante = Window separada; sem o forward, S/G/W morrem
        // quando o foco está nela.
        Assert.Contains("win.PreviewKeyDown += MainWindow_PreviewKeyDown", cs);
    }

    [Fact]
    public void DeactivatedShowsFocusHint()
    {
        var cs = ReadMainWindowCode();
        Assert.Contains("Deactivated +=", cs);
        Assert.Contains("janela sem foco", cs);
    }

    [Fact]
    public void EveryXamlClickHandlerExistsInCodeBehind()
    {
        var xaml = ReadSource(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));
        var cs = ReadMainWindowCode();
        var shaderBrowser = ReadSource(Path.Combine("Vj_S0le_0", "ShaderBrowserWindow.xaml.cs"));
        var shaderBrowserXaml = ReadSource(Path.Combine("Vj_S0le_0", "ShaderBrowserWindow.xaml"));

        var allCode = cs + shaderBrowser;
        var missing = Regex.Matches(xaml + shaderBrowserXaml, "Click=\"([A-Za-z_][A-Za-z0-9_]*)\"")
            .Select(m => m.Groups[1].Value)
            .Where(handler => !Regex.IsMatch(allCode, $@"\b{Regex.Escape(handler)}\s*\("))
            .Distinct()
            .ToList();

        Assert.True(missing.Count == 0, "Click handlers sem implementação: " + string.Join(", ", missing));
    }
}
