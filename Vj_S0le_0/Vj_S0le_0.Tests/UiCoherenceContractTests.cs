using System;
using System.IO;
using System.Linq;
using Vj_S0le_0.Project;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato da reorganização de UI 2026-12-28: linguagem única por seção,
/// sem botões duplicados, refresh periódico só do que está visível (e nada
/// em tela cheia do console), fingerprint do projeto cacheado por revisão,
/// e janela do Video Wall com o mesmo tema escuro/ciano do console.
/// </summary>
public class UiCoherenceContractTests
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

    [Fact]
    public void Panic_Has_A_Single_Button()
    {
        var xaml = File.ReadAllText(RepoFile("MainWindow.xaml"));
        Assert.Contains("x:Name=\"PanicBtn\"", xaml);
        Assert.DoesNotContain("DeckPanicBtn", xaml);
        var code = File.ReadAllText(RepoFile("MainWindow.ProgramOut.cs"));
        Assert.DoesNotContain("DeckPanicBtn", code);
        Assert.Contains("PanicBtn_Click", xaml);
    }

    [Fact]
    public void Footer_Has_No_Duplicate_Project_Buttons()
    {
        var xaml = File.ReadAllText(RepoFile("MainWindow.xaml"));
        // Projeto vive só no menu Arquivo; o rodapé duplicava as 5 ações.
        foreach (var gone in new[] { "NewProjectBtn", "OpenProjectBtn", "SaveProjectBtn", "SaveProjectAsBtn", "ReopenProjectBtn" })
            Assert.DoesNotContain($"x:Name=\"{gone}\"", xaml);
        // Handlers seguem existindo (menu Arquivo + smokes chamam direto).
        var projectUi = File.ReadAllText(RepoFile("MainWindow.ProjectUi.cs"));
        foreach (var handler in new[] { "NewProjectBtn_Click", "OpenProjectBtn_Click", "SaveProjectBtn_Click", "SaveProjectAsBtn_Click", "ReopenProjectBtn_Click" })
            Assert.Contains(handler, projectUi);
        Assert.Contains("x:Name=\"RecordBtn\"", xaml);
        Assert.Contains("x:Name=\"ProjectFpText\"", xaml);
    }

    [Fact]
    public void Fullscreen_Console_Tick_Skips_Hidden_Chrome()
    {
        var ui = File.ReadAllText(RepoFile("MainWindow.ConsoleUi.cs"));
        Assert.Contains("private void OnUiTimerTick()", ui);
        Assert.Contains("if (_output?.IsFullscreen == true) return;", ui);
        Assert.Contains("RefreshConsoleUi(timerTick: true);", ui);
        Assert.Contains("private void RefreshConsoleUi(bool timerTick = false)", ui);
        Assert.Contains("if (_uiSyncGuards.IsActive(UiSyncArea.Console)) return;", ui);
        Assert.Contains("private void OnOutputChromeChanged()", ui);
        var loop = File.ReadAllText(RepoFile("MainWindow.Loop.cs"));
        Assert.Contains("_uiTimer.Tick += (_, _) => OnUiTimerTick();", loop);
        Assert.DoesNotContain("_uiTimer.Tick += (_, _) => RefreshConsoleUi();", loop);
        var main = File.ReadAllText(RepoFile("MainWindow.Bootstrap.cs"));
        Assert.Contains("OnOutputChromeChanged()", main);
    }

    [Fact]
    public void Timer_Refreshes_Only_Visible_Inspector_Tab_And_Strip_Pane()
    {
        var ui = File.ReadAllText(RepoFile("MainWindow.ConsoleUi.cs"));
        foreach (var token in new[]
        {
            "!timerTick || tab == \"fontes\"",
            "!timerTick || tab == \"mapa\"",
            "!timerTick || tab == \"saida\"",
            "!timerTick || tab == \"sistema\"",
            "!timerTick || tab == \"luz\"",
            "!timerTick || effectsVisible",
            "!timerTick || timelineVisible",
            "else RefreshCinemaGlyph();",
        })
            Assert.Contains(token, ui);

        // Trocar de aba/pane sincroniza na hora, sem esperar o próximo tick.
        var inspector = File.ReadAllText(RepoFile("MainWindow.Inspector.cs"));
        Assert.Contains("if (changed && !_uiSyncGuards.IsActive(UiSyncArea.Console))", inspector);
        var panels = File.ReadAllText(RepoFile("MainWindow.ControlPanels.cs"));
        Assert.Contains("if (timeline) RefreshCinemaPanel();", panels);
        Assert.Contains("else RefreshGenerativePanel();", panels);
        var playback = File.ReadAllText(RepoFile("MainWindow.PlaybackPanels.cs"));
        Assert.Contains("private void RefreshCinemaGlyph()", playback);
        Assert.Contains("RefreshCinemaGlyph();", playback);
    }

    [Fact]
    public void Mapping_Context_Rebuild_Is_Signature_Gated()
    {
        var mapping = File.ReadAllText(RepoFile("MainWindow.Mapping.cs"));
        Assert.Contains("private string _mappingContextSig", mapping);
        Assert.Contains("_mappingContextSig = sig;", mapping);
        Assert.Contains("if (sig == _mappingContextSig)", mapping);
    }

    [Fact]
    public void Project_Fingerprint_Is_Cached_By_Module_Revision()
    {
        var inspector = File.ReadAllText(RepoFile("MainWindow.Inspector.cs"));
        Assert.Contains("_project!.Revision", inspector);
        Assert.Contains("_fpHash = doc.Fingerprint();", inspector);
        var module = File.ReadAllText(RepoFile("Project", "ProjectModule.cs"));
        Assert.Contains("public long Revision", module);
        Assert.Contains("BumpRevision();", module);
    }

    [Fact]
    public void Revision_Bumps_On_MarkDirty_And_Replace()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vj-rev-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var module = new ProjectModule(new NullLogger(), Path.Combine(dir, "rev.vjs0le.json"), TimeSpan.FromHours(1), rememberRecent: false);
            module.Initialize();
            var r0 = module.Revision;
            module.Current.Name = "a";
            module.MarkDirty("test");
            Assert.True(module.Revision > r0);
            var r1 = module.Revision;
            module.Replace(new ProjectDocument { Name = "b" }, "test");
            Assert.True(module.Revision > r1);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best-effort */ }
        }
    }

    [Fact]
    public void Wall_Window_Uses_Console_Theme()
    {
        var wall = File.ReadAllText(RepoFile("MainWindow.WallShaders.cs")) + "\n"
            + File.ReadAllText(RepoFile("MainWindow.WallCalibration.cs"));
        Assert.Contains("ApplyWallWindowTheme(win)", wall);
        Assert.Contains("WallBrush(\"Bg\")", wall);
        Assert.Contains("WallBrush(\"Acc\")", wall);
        // Sem controles brancos de sistema nem cores hardcoded fora do tema.
        Assert.DoesNotContain("Color.FromRgb(24, 29, 35)", wall);
        Assert.DoesNotContain("Color.FromRgb(38, 45, 53)", wall);
        Assert.DoesNotContain("Color.FromRgb(49, 66, 82)", wall);
        Assert.DoesNotContain("Brushes.Gold", wall);
        Assert.DoesNotContain("Brushes.LightGray", wall);
        Assert.DoesNotContain("Foreground = Brushes.Black", wall);
        Assert.DoesNotContain("Background = Brushes.White", wall);
    }

    [Fact]
    public void Inspector_Headers_Use_One_Coherent_Language()
    {
        var xaml = File.ReadAllText(RepoFile("MainWindow.xaml"));
        foreach (var stale in new[]
        {
            "// SCHEDULE", "// MAPPING CONTEXT", "MONITOR OUT / DRIVER DE SAIDA",
            "SAIDA / PROJETOR (posicao e corte)", "Text=\"// WALL\"", "// PROGRAM OUT",
            "CAMERA / SENSORES (fonte)", "NDI FONTES", "VIDEO LOCAL", "MEDIA BANK",
            "GENERATIVE MODE · FX GLOBAL",
        })
            Assert.DoesNotContain(stale, xaml);
        foreach (var header in new[]
        {
            "Text=\"Inspetor\"",
            "// CÂMERA E SENSORES", "// NDI · FONTES DE REDE", "// VÍDEO LOCAL", "// BANCO DE MÍDIA",
            "// AGENDA", "// GERADOR · FX GLOBAL", "// CONTEXTO DE MAPEAMENTO",
            "// CAMADA E MAPEAMENTO · AJUSTES", "// MONITOR · SAÍDA DE ÁUDIO",
            "// SAÍDA · ENQUADRAMENTO (posição, escala e corte)", "// VIDEO WALL 2×2",
            "// SAÍDA DE PROGRAMA · PROGRAM OUT", "// PIANO POR CÂMERA · movimento → notas",
            "// COMO FUNCIONA · GUIA RÁPIDO",
        })
            Assert.Contains(header, xaml);
    }
}
