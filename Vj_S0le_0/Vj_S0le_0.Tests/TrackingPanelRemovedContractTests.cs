using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato da remoção do painel // TRACKING da interface (2026-12-28):
/// só a UI saiu; o tracking genérico (Fase 14) continua no runtime e no
/// schema de projeto (TrackingSettings).
/// </summary>
public sealed class TrackingPanelRemovedContractTests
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

    [Fact]
    public void Xaml_Has_No_Tracking_Panel()
    {
        var xaml = File.ReadAllText(Path.Combine(RepoRoot(), "Vj_S0le_0", "MainWindow.xaml"));
        var banned = new[]
        {
            "// TRACKING", "TrackingSourceCombo", "TrackingMidiCombo", "TrackingSmoothSlider",
            "TrackingSmoothText", "TrackingStatusText", "TrackingBtn", "TrackingBtnText",
            "TrackingInfoText", "TrackingBtn_Click", "TrackingSource_SelectionChanged",
            "TrackingMidi_SelectionChanged", "TrackingSmooth_ValueChanged"
        };
        foreach (var needle in banned)
            Assert.False(xaml.Contains(needle, StringComparison.Ordinal), $"MainWindow.xaml ainda contém '{needle}'");
    }

    [Fact]
    public void Panel_Code_Behind_Is_Gone()
    {
        var root = RepoRoot();
        Assert.False(File.Exists(Path.Combine(root, "Vj_S0le_0", "MainWindow.Tracking.cs")));
        var app = Path.Combine(root, "Vj_S0le_0");
        var files = Directory.GetFiles(app, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));
        var banned = new[]
        {
            "SyncTrackingUi", "RefreshTrackingPanel", "_syncingTrackingUi",
            "TrackingBtn_Click", "TrackingSource_SelectionChanged",
            "TrackingMidi_SelectionChanged", "TrackingSmooth_ValueChanged"
        };
        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            foreach (var needle in banned)
                Assert.False(text.Contains(needle, StringComparison.Ordinal),
                    $"{Path.GetFileName(file)} ainda contém '{needle}'");
        }
    }

    [Fact]
    public void Runtime_Tracking_Is_Preserved()
    {
        var module = typeof(Vj_S0le_0.Tracking.TrackingModule);
        Assert.NotNull(module);
        var settings = new Vj_S0le_0.Project.TrackingSettings();
        Assert.Equal("kinect_skeleton", settings.Source);
        Assert.NotNull(typeof(Vj_S0le_0.Project.TrackingSettings).GetProperty("Source", BindingFlags.Public | BindingFlags.Instance));
        Assert.NotNull(typeof(Vj_S0le_0.Project.TrackingSettings).GetProperty("MidiChannel", BindingFlags.Public | BindingFlags.Instance));
        Assert.NotNull(typeof(Vj_S0le_0.Project.TrackingSettings).GetProperty("Smoothing", BindingFlags.Public | BindingFlags.Instance));
        Assert.NotNull(typeof(Vj_S0le_0.Project.TrackingSettings).GetProperty("Enabled", BindingFlags.Public | BindingFlags.Instance));
    }
}
