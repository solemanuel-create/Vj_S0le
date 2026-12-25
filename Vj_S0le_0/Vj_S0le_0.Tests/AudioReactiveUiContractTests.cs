using System;
using System.IO;
using Xunit;

namespace Vj_S0le_0.Tests;

public class AudioReactiveUiContractTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Vj_S0le_0.slnx")))
            dir = dir.Parent;
        return dir?.FullName
            ?? throw new DirectoryNotFoundException("Vj_S0le_0.slnx not found above " + AppContext.BaseDirectory);
    }

    [Fact]
    public void ReactiveAudio_HasVisibleToggleAndInputSetupInItsPanel()
    {
        var xaml = File.ReadAllText(Path.Combine(RepoRoot(), "Vj_S0le_0", "MainWindow.xaml"));
        Assert.Contains("x:Name=\"AudioReactiveToggleBtn\"", xaml);
        Assert.Contains("x:Name=\"AudioReactiveStatusText\"", xaml);
        Assert.Contains("Click=\"AudioReactiveConfig_Click\"", xaml);
        Assert.Contains("Áudio reativo: ligar/desligar (A)", xaml);
        Assert.Contains("x:Name=\"AudioInRefreshBtn\"", xaml);
    }

    [Fact]
    public void SwitchingCaptureBackend_DoesNotSilentlyResetInputToDefault()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "Vj_S0le_0", "MainWindow.Menus.cs"));
        var start = source.IndexOf("private void AudioInDriverCombo_SelectionChanged", StringComparison.Ordinal);
        Assert.True(start >= 0);
        var tail = source.Substring(start, Math.Min(1400, source.Length - start));
        Assert.Contains("PopulateAudioInputChoices();", tail);
        Assert.DoesNotContain("AudioInCombo.SelectedItem = \"(padrão)\"", tail);
        Assert.Contains("_audio?.SetInputDevice(selectedName);", tail);
    }

    [Fact]
    public void AudioToggle_RefreshesVisibleStatusImmediately()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "Vj_S0le_0", "MainWindow.Menus.cs"));
        var start = source.IndexOf("private void ToggleAudioReactive()", StringComparison.Ordinal);
        Assert.True(start >= 0);
        var tail = source.Substring(start, Math.Min(900, source.Length - start));
        Assert.Contains("RefreshAudioPanel();", tail);
    }
}
