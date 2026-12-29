using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato do pacing/render loop (2026-12-28). Regressão do bug medido: o
/// DispatcherTimer do WPF é SetTimer/WM_TIMER, que neste Windows só entrega
/// em múltiplos do tick de 15,625ms (pedido 33,3ms -> 46,9ms reais, ~21fps).
/// O loop agora é tocado por Core/RenderPacer (waitable timer de alta
/// resolução), o cap de target_fps usa timestamp QPC (TickCount64 também é
/// quantizado e derrubava metade dos frames a 60fps), a tela cheia da janela
/// principal apresenta todo frame renderizado, e o program-out captura no
/// tamanho do cliente para BitBlt 1:1 (HALFTONE StretchBlt custava ~25ms).
/// </summary>
public class RenderPacingContractTests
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

    private static string Src(params string[] parts) => File.ReadAllText(RepoFile(parts));

    [Fact]
    public void Render_Loop_Uses_HighRes_Pacer_Not_WmTimer()
    {
        var loop = Src("MainWindow.Loop.cs");
        Assert.Contains("new RenderPacer(Dispatcher, OnRenderTimerTick)", loop);
        Assert.Contains("_renderPacer?.Dispose()", loop);
        Assert.Contains("TimerResolution.Begin()", loop);
        Assert.Contains("TimerResolution.End()", loop);
        // O render loop não pode voltar a ser DispatcherTimer/WM_TIMER.
        Assert.DoesNotContain("DispatcherTimer", loop);
    }

    [Fact]
    public void Pacer_Uses_HighResolution_WaitableTimer()
    {
        var pacer = Src("Core", "RenderPacer.cs");
        Assert.Contains("CreateWaitableTimerExW", pacer);
        Assert.Contains("CreateWaitableTimerHighResolution = 0x00000002", pacer);
        Assert.Contains("CreateWaitableTimerW", pacer); // fallback clássico
        Assert.Contains("DispatcherPriority.Render", pacer);
        // Sem catch-up em rajada: atraso reancora o due no agora.
        Assert.Contains("if (due <= now) due = now", pacer);
        // TimerResolution pareia timeBeginPeriod/timeEndPeriod.
        var tr = Src("Core", "TimerResolution.cs");
        Assert.Contains("timeBeginPeriod", tr);
        Assert.Contains("timeEndPeriod", tr);
    }

    [Fact]
    public void Fps_Cap_Uses_HighResolution_Timestamp()
    {
        var draw = Src("MainWindow.GlDraw.cs");
        // TickCount64 é quantizado (~15,6ms) e descartava frames a 60fps.
        Assert.Contains("Stopwatch.GetTimestamp()", draw);
        Assert.DoesNotContain("Environment.TickCount64", draw);
        Assert.Contains("minInterval - 0.5", draw);
    }

    [Fact]
    public void Render_Interval_Honors_TargetFps_With_60fps_Ceiling()
    {
        var loop = Src("MainWindow.Loop.cs");
        Assert.Contains("Math.Max(1000.0 / fps, 1000.0 / 60.0)", loop);
    }

    [Fact]
    public void MainWindow_Fullscreen_Presents_Every_Rendered_Frame()
    {
        var present = Src("MainWindow.GlPresent.cs");
        // Tela cheia na janela principal (--fullscreen/Shift+F11) ou Video
        // Wall: o preview GL É a saída — sem decimar.
        Assert.Contains("_output?.IsFullscreen == true || _output?.WallActive == true", present);
        var idx = present.IndexOf("_output?.IsFullscreen == true || _output?.WallActive == true", StringComparison.Ordinal);
        var block = present.Substring(idx, Math.Min(160, present.Length - idx));
        Assert.Contains("interval = 0;", block);
        // A janela principal em saida direta tambem entra no lockstep de
        // vblank (antes so o ProgramOut entrava -> batia de fase com o painel).
        var loop = Src("MainWindow.Loop.cs");
        Assert.Contains("FullscreenVBlankTarget", loop);
    }

    [Fact]
    public void ProgramOut_Present_Is_1to1_BitBlt_Without_Halftone()
    {
        var presenter = Src("ProgramOutWindow.xaml.cs");
        // HALFTONE é filtro software (~25ms medido a 720p->1080p): banido.
        Assert.DoesNotContain("SetStretchBltMode(hdcWin, HALFTONE)", presenter);
        Assert.DoesNotContain("HALFTONE = 4", presenter);
        Assert.Contains("BitBlt(hdcWin, 0, 0, cw, ch, _hdcMem, 0, 0, SRCCOPY)", presenter);
        Assert.Contains("COLORONCOLOR", presenter);
        Assert.Contains("ClientPixelSize", presenter);
        var programOut = Src("MainWindow.ProgramOut.cs");
        Assert.Contains("SetProgramCaptureTarget(cw, ch)", programOut);
        var capture = Src("Render", "RenderModule.Capture.cs");
        Assert.Contains("ProgramCaptureTargetMaxDim = 1920", capture);
    }

    [Fact]
    public void ProgramOut_Capture_Follows_Render_Tick()
    {
        var render = Src("Render", "RenderModule.cs");
        Assert.Contains("ProgramCaptureIntervalMs = 12", render);
    }

    [Fact]
    public void ProgramOut_Present_Is_VBlank_Locked_On_Output()
    {
        var presenter = Src("ProgramOutWindow.xaml.cs");
        // Regressão "tela cheia ainda traba" (2026-12-28): BitBlt livre a
        // ~59,4/s corria contra o deadline do DWM em fase aleatória e batia
        // de fase contra o refresh da TV 60Hz. O present agora ancora no
        // vblank da saída física (IDXGIOutput::WaitForVBlank).
        Assert.Contains("_vblank.Ensure(", presenter);
        Assert.Contains("_vblank.WaitNext()", presenter);
        Assert.Contains("OutputVBlankTarget", presenter);
        // DwmFlush mediu pior no setup misto 144Hz+60Hz (52/s, p90 25-33ms).
        Assert.DoesNotContain("DwmFlush", presenter);
        var vblank = Src("Core", "DisplayVBlank.cs");
        Assert.Contains("CreateDXGIFactory1", vblank);
        Assert.Contains("VtblOutputWaitForVBlank = 10", vblank);
        Assert.Contains("WaitForVBlank", vblank);
    }

    [Fact]
    public void Render_Loop_Locksteps_To_Output_VBlank_When_ProgramOut_Is_Open()
    {
        var loop = Src("MainWindow.Loop.cs");
        Assert.Contains("VBlankTarget", loop);
        Assert.Contains("OutputVBlankTarget", loop);
        var pacer = Src("Core", "RenderPacer.cs");
        // Um frame por vblank (pulando vblanks se o refresh > alvo): sem
        // batimento entre o timer livre e o refresh do painel.
        Assert.Contains("WaitSyncedToVBlank", pacer);
        Assert.Contains("SyncedToVBlank", pacer);
        // O cap de target_fps não pode descartar o tick disparado pelo vblank.
        var draw = Src("MainWindow.GlDraw.cs");
        Assert.Contains("!(_renderPacer?.SyncedToVBlank ?? false)", draw);
    }
}
