using System;
using System.IO;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contratos estruturais das pendencias #10 (documentacao de campos),
/// #11 (composition root) e #12 (handler de teclado em parcial dedicado).
/// </summary>
public class ArchitectureRefactorContractTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Vj_S0le_0.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Vj_S0le_0.slnx not found");
    }

    private static string Read(string file)
        => File.ReadAllText(Path.Combine(RepoRoot(), "Vj_S0le_0", file));

    [Fact]
    public void MainWindow_PrivateFields_AllHaveXmlDocSummary()
    {
        var lines = Read("MainWindow.xaml.cs").Replace("\r\n", "\n").Split('\n');
        var missing = new System.Collections.Generic.List<string>();
        for (var i = 0; i < lines.Length; i++)
        {
            var trimmed = lines[i].Trim();
            if (!trimmed.StartsWith("private ", StringComparison.Ordinal) || !trimmed.EndsWith(";", StringComparison.Ordinal))
                continue;
            var prev = i > 0 ? lines[i - 1].Trim() : "";
            if (!prev.StartsWith("/// <summary>", StringComparison.Ordinal))
                missing.Add($"line {i + 1}: {trimmed}");
        }
        Assert.True(missing.Count == 0, "Campos sem XML summary:\n" + string.Join("\n", missing));
    }

    [Fact]
    public void CompositionRoot_BootstrapOwnsModuleConstruction()
    {
        var bootstrap = Read("MainWindow.Bootstrap.cs");
        Assert.Contains("private void BootstrapModules(FileLogger logger)", bootstrap);
        Assert.Contains("_modules = new ModuleManager(_logger);", bootstrap);
        Assert.Contains("new ProjectModule(", bootstrap);
        Assert.Contains("new MediaModule(", bootstrap);
        Assert.Contains("new RenderModule(", bootstrap);
        Assert.Contains("new AudioModule(", bootstrap);
        Assert.Contains("new ShaderModule(", bootstrap);
        Assert.Contains("new Lighting.LightingModule(", bootstrap);

        var main = Read("MainWindow.xaml.cs");
        Assert.Contains("BootstrapModules(_logger);", main);
        Assert.DoesNotContain("new ModuleManager(", main);
        Assert.DoesNotContain("new ProjectModule(", main);
        Assert.DoesNotContain("new RenderModule(", main);
    }

    [Fact]
    public void KeyboardHandler_IsASinglePartial_NotInXamlOrDuplicated()
    {
        var xaml = Read("MainWindow.xaml.cs");
        var keyboard = Read("MainWindow.Keyboard.cs");
        Assert.Contains("PreviewKeyDown += MainWindow_PreviewKeyDown;", xaml);
        Assert.DoesNotContain("private void MainWindow_PreviewKeyDown", xaml);
        Assert.Contains("private void MainWindow_PreviewKeyDown(", keyboard);
        Assert.Contains("Key.F11", keyboard);
        // Parcial (mesma classe) por design: os atalhos leem campos privados de
        // todos os outros parciais, e um KeyboardHandler separado exigiria
        // expor dezenas de membros internos.
        Assert.Contains("partial class MainWindow", keyboard);
        Assert.Contains("partial class MainWindow", xaml);
    }

    [Fact]
    public void FloatWindow_Shell_MovedToXaml()
    {
        var xaml = Read("FloatWindow.xaml");
        Assert.Contains("x:Class=\"Vj_S0le_0.FloatWindow\"", xaml);
        Assert.Contains("<ScrollViewer", xaml);
        Assert.Contains("x:Name=\"PanelHost\"", xaml);

        var code = Read("FloatWindow.xaml.cs");
        Assert.Contains("public partial class FloatWindow : Window", code);
        Assert.Contains("public StackPanel Host => PanelHost;", code);
        Assert.Contains("InitializeComponent();", code);

        var floatCs = Read("MainWindow.Float.cs");
        Assert.Contains("new FloatWindow(", floatCs);
        Assert.DoesNotContain("new Window", floatCs);
    }

    [Fact]
    public void UiSyncFlags_ReplacedByUiSyncState()
    {
        var state = Read("UiSyncState.cs");
        Assert.Contains("public enum UiSyncArea", state);
        Assert.Contains("public Scope Begin(UiSyncArea area)", state);
        Assert.Contains("public bool IsActive(UiSyncArea area)", state);

        var partials = new[]
        {
            "MainWindow.xaml.cs", "MainWindow.ConsoleUi.cs", "MainWindow.AudioOut.cs",
            "MainWindow.Lighting.cs", "MainWindow.Osc.cs", "MainWindow.ProgramOut.cs",
            "MainWindow.Scheduler.cs", "MainWindow.Inspector.cs"
        };
        foreach (var file in partials)
        {
            var src = Read(file);
            Assert.DoesNotContain("private bool _syncingAudioUi", src);
            Assert.DoesNotContain("private bool _syncingLightingUi", src);
            Assert.DoesNotContain("private bool _syncingOscUi", src);
            Assert.DoesNotContain("private bool _syncingProgramOut", src);
            Assert.DoesNotContain("private bool _syncingSchedulerUi", src);
            Assert.DoesNotContain("private bool _refreshingConsoleUi", src);
        }
        Assert.Contains("private readonly UiSyncState _uiSyncGuards = new();", Read("MainWindow.xaml.cs"));
        Assert.Contains("_uiSyncGuards.Begin(UiSyncArea.Audio)", Read("MainWindow.AudioOut.cs"));
        Assert.Contains("_uiSyncGuards.Begin(UiSyncArea.Lighting)", Read("MainWindow.Lighting.cs"));
        Assert.Contains("_uiSyncGuards.Begin(UiSyncArea.Osc)", Read("MainWindow.Osc.cs"));
        Assert.Contains("_uiSyncGuards.Begin(UiSyncArea.ProgramOut)", Read("MainWindow.ProgramOut.cs"));
        Assert.Contains("_uiSyncGuards.Begin(UiSyncArea.Scheduler)", Read("MainWindow.Scheduler.cs"));
        Assert.Contains("_uiSyncGuards.Begin(UiSyncArea.Console)", Read("MainWindow.ConsoleUi.cs"));
    }
}
