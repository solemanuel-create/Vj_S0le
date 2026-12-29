using System;
using System.IO;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato do program-out após o diagnóstico cirúrgico de 2026-12-29
/// ("tela cheia ainda com travas e com bug na imagem").
/// CAUSA RAIZ das travas de 10-15s em rajadas: NÃO era o presenter nem o
/// DWM — o FrameArrived da webcam parava por pool esgotado (o SoftwareBitmap
/// de VideoMediaFrame nunca era descartado; ver o teste
/// Webcam_FrameArrived_Disposes_SoftwareBitmap_And_Surface em
/// FullscreenStutterContractTests e Media/WebcamMediaSource.cs).
/// Este arquivo congela as mudanças de presenter/captura feitas na mesma
/// investigação: janela Win32 pura (presenter GDI independente da composição
/// WPF, sem airspace), presenter vblank-first com staging imediato no DIB
/// (não segura slot do pool durante o wait do vblank — com o ring de 3
/// slots a 60fps isso podia rasgar o frame), ring de captura de 4 slots,
/// blackout que descarta o PBO pendente e log de fechamento.
/// </summary>
public class ProgramOutNativeWindowContractTests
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

    private static string Presenter() => File.ReadAllText(RepoFile("ProgramOutWindow.xaml.cs"));

    private static string SliceBetween(string text, string start, string end)
    {
        var i = text.IndexOf(start, StringComparison.Ordinal);
        Assert.True(i >= 0, $"inicio nao encontrado: {start}");
        var j = text.IndexOf(end, i + start.Length, StringComparison.Ordinal);
        Assert.True(j > i, $"fim nao encontrado: {end}");
        return text.Substring(i, j - i);
    }

    [Fact]
    public void ProgramOut_Window_Is_Pure_Win32_Not_Wpf()
    {
        var src = Presenter();
        // Uma Window WPF hospedava o HWND filho GDI; a janela Win32 pura tira
        // a composicao WPF do caminho de present (nao era a causa raiz das
        // travas — ver docstring). Nada de WPF no arquivo.
        Assert.DoesNotContain(": Window", src);
        Assert.DoesNotContain("InitializeComponent", src);
        Assert.DoesNotContain("HwndSource", src);
        Assert.DoesNotContain("PresentationSource", src);
        Assert.DoesNotContain("OnSourceInitialized", src);
        Assert.DoesNotContain("OnPreviewKeyDown", src);
        Assert.DoesNotContain("using System.Windows;", src);
        // Top-level Win32 puro, topmost, fora do Alt-Tab, borda zero.
        Assert.Contains("RegisterClassExW(ref wc)", src);
        Assert.Contains("CreateWindowExW(WS_EX_TOPMOST | WS_EX_TOOLWINDOW, WindowClassName", src);
        Assert.Contains("WS_POPUP | WS_CLIPCHILDREN | WS_CLIPSIBLINGS", src);
        Assert.Contains("DefWindowProc(", src);
        Assert.Contains("WM_KEYDOWN", src);
        Assert.Contains("VK_F11", src);
        Assert.Contains("VK_ESCAPE", src);
        Assert.Contains("WM_CLOSE", src);
        Assert.Contains("WM_NCDESTROY", src);
        Assert.Contains("SetWindowPos(_hwnd, HWND_TOPMOST, b.Left, b.Top, b.Width, b.Height", src);
        // Física: o .xaml foi removido de vez (sem partial/g.cs).
        Assert.False(File.Exists(RepoFile("ProgramOutWindow.xaml")));
    }

    [Fact]
    public void CloseFromOwner_Destroys_On_Ui_Thread_And_Posts_WmClose_Elsewhere()
    {
        var src = Presenter();
        Assert.Contains("Interlocked.Exchange(ref _closeRequested, 1)", src);
        var close = SliceBetween(src, "public void CloseFromOwner()", "// ---------- Win32 ----------");
        // DestroyWindow so na thread que criou a janela; fora dela, WM_CLOSE
        // (o WndProc ve _closedByOwner e deixa o DefWindowProc destruir).
        Assert.Contains("GetCurrentThreadId() == _uiThreadId", close);
        Assert.Contains("DestroyWindow(hwnd)", close);
        Assert.Contains("PostMessageW(hwnd, WM_CLOSE", close);
        Assert.Contains("_presenterStop = true;", close);
    }

    [Fact]
    public void Presenter_Is_VBlank_First_And_Stages_To_Dib_Before_BitBlt()
    {
        var src = Presenter();
        var loop = SliceBetween(src, "private void PresenterLoop()", "private void ReportPresentFailure(");
        // Ordem do ciclo: acorda no vblank → drena o slot (libera o pool) →
        // copia para o DIB → BitBlt do DIB estaged. O slot do RenderModule
        // não fica preso durante a espera do vblank (era a janela do
        // frame rasgado com o ring de 3 slots a 60fps).
        var iVblank = loop.IndexOf("_vblank.WaitNext()", StringComparison.Ordinal);
        var iTake = loop.IndexOf("_pendingFrame = null;", StringComparison.Ordinal);
        var iStage = loop.IndexOf("StageFrame(frame, w, h);", StringComparison.Ordinal);
        var iPresent = loop.IndexOf("PresentStaged();", StringComparison.Ordinal);
        Assert.True(iVblank >= 0, "_vblank.WaitNext() fora do loop");
        Assert.True(iTake > iVblank, "drenar o slot depois do vblank");
        Assert.True(iStage > iTake, "StageFrame depois de drenar");
        Assert.True(iPresent > iStage, "PresentStaged depois do staging");
        // Sem vblank (RDP/headless) cai em espera de ~60Hz, não em spin.
        Assert.Contains("_frameReady.Wait(16);", loop);

        var stage = SliceBetween(src, "private void StageFrame(", "private void PresentStaged(");
        Assert.Contains("EnsureDib(w, h);", stage);
        Assert.Contains("Marshal.Copy(frame, 0, _dibBits, w * h * 4);", stage);
        Assert.DoesNotContain("BitBlt(", stage);

        var present = SliceBetween(src, "private void PresentStaged()", "private void EnsureDib(");
        Assert.DoesNotContain("Marshal.Copy", present);
        Assert.Contains("BitBlt(hdcWin, 0, 0, cw, ch, _hdcMem, 0, 0, SRCCOPY)", present);
    }

    [Fact]
    public void Capture_Ring_Has_Four_Slots_And_Blackout_Drops_Pending_Pbo()
    {
        var capture = File.ReadAllText(RepoFile("Render", "RenderModule.Capture.cs"));
        // 4 slots = ~67ms de margem a 60fps (a captura segue o tick do
        // render desde o lockstep de vblank; 3 slots davam ~50ms).
        Assert.Contains("_programBuffers = new byte[4][];", capture);
        Assert.Contains("(_programBufIdx + 1) % 4", capture);
        // Blackout não pode publicar o readback PBO antigo ao levantar o PANIC.
        var blackout = SliceBetween(capture, "if (Blackout ||", "return;");
        var iPending = blackout.IndexOf("_programPboPending = false;", StringComparison.Ordinal);
        var iClear = blackout.IndexOf("Array.Clear(frameBuf, 0, size);", StringComparison.Ordinal);
        Assert.True(iPending >= 0, "_programPboPending = false no branch de blackout");
        Assert.True(iClear > iPending, "descartar o PBO antes de publicar o frame preto");
    }

    [Fact]
    public void CloseProgramOut_Is_Logged()
    {
        var owner = File.ReadAllText(RepoFile("MainWindow.ProgramOut.cs"));
        Assert.Contains("[Output] program-out closed", owner);
    }
}
