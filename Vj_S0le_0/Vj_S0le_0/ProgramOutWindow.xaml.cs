using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Vj_S0le_0;

/// <summary>
/// Dedicated program-out window (Resolume/MadMapper-style clean feed): a
/// borderless, topmost, fullscreen window on the chosen display that shows
/// ONLY the final composition — no chrome, no cursor, no taskbar entry.
///
/// Present path (2026-12-28): frames arrive as bottom-up BGRA read back
/// from the composition FBO by <see cref="Render.RenderModule"/>. O present
/// NÃO usa WPF imaging: WriteableBitmap.WritePixels faz VerifyAccess e
/// custa ~10-15ms por frame 1080p NA UI THREAD — em cena pesada isso
/// derrubava o app inteiro (medido: tick_ms 68-141, ~15fps). Aqui um HWND
/// filho "STATIC" cobre a janela e uma thread dedicada faz
/// memcpy→DIB→BitBlt via GDI — zero custo na UI thread, zero flip (DIB
/// bottom-up casa com o readback GL), latest-wins igual ao slot pending.
/// O BitBlt espera o vblank da saida fisica (Core/DisplayVBlank): o frame
/// entra no surface logo apos o vblank e tem a janela inteira (~16,7ms)
/// ate o proximo — sem correr contra o deadline do DWM em fase aleatoria
/// e sem bater de fase com o refresh da TV (bug "tela cheia ainda traba",
/// 2026-12-28).
/// </summary>
public partial class ProgramOutWindow : Window
{
    // ---- slot pending (render thread → apresentador GDI, latest-wins) ----
    // O buffer vem do pool rotativo do RenderModule (3 slots): guardamos a
    // REFERENCIA sem copiar — o slot so e reescrito apos ~3 capturas, muito
    // alem do consumo do presenter. Elimina um BlockCopy de 8MB por frame.
    private readonly object _frameGate = new();
    private byte[]? _pendingFrame;
    private int _pendingW;
    private int _pendingH;
    private readonly ManualResetEventSlim _frameReady = new(false);
    private Thread? _presenterThread;
    private volatile bool _presenterStop;
    private int _framesSeen;
    private int _framesWritten;
    private int _writeFailCount;
    private bool _closedByOwner;

    // ---- HWND filho + GDI (só a thread apresentadora toca) ----
    private IntPtr _childHwnd;
    private IntPtr _hdcScreen = IntPtr.Zero;
    private IntPtr _hdcMem = IntPtr.Zero;
    private IntPtr _hbmDib = IntPtr.Zero;
    private IntPtr _dibBits = IntPtr.Zero;
    private int _dibW;
    private int _dibH;

    // ---- vblank da saida fisica (cada thread dona sua instancia) ----
    private readonly Vj_S0le_0.Core.DisplayVBlank _vblank = new();
    // Alvo publicado pela UI thread em ShowFullscreenOn (bounds do monitor em px).
    private volatile int _targetX;
    private volatile int _targetY;
    private volatile int _targetW;
    private volatile int _targetH;

    /// <summary>Raised when the window is closed by the OS/user — the owner
    /// uses it to disable program output cleanly.</summary>
    public event Action? ClosedExternally;
    public event Action? WallToggleRequested;

    /// <summary>Opcional: sink de diagnóstico (SetFrame/presenter) — o owner
    /// liga no ILogger para que falhas de present não sejam silenciosas.</summary>
    public Action<string>? Diagnostics;

    protected override void OnPreviewKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.W && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.None)
        {
            e.Handled = true;
            if (!e.IsRepeat) WallToggleRequested?.Invoke();
            return;
        }
        if (e.Key == System.Windows.Input.Key.F11 && e.IsRepeat) { e.Handled = true; return; }
        if (e.Key is System.Windows.Input.Key.Escape or System.Windows.Input.Key.F11)
        {
            e.Handled = true;
            ClosedExternally?.Invoke();
            return;
        }
        base.OnPreviewKeyDown(e);
    }

    public ProgramOutWindow()
    {
        InitializeComponent();
        _presenterThread = new Thread(PresenterLoop)
        {
            IsBackground = true,
            Name = "ProgramOut-Gdi",
            // Acorda logo na liberacao do WaitForVBlank/BitBlt — o orcamento
            // e' um refresh (16,7ms) e o BitBlt ainda custa ~2ms.
            Priority = ThreadPriority.AboveNormal
        };
        _presenterThread.Start();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var src = (HwndSource?)PresentationSource.FromVisual(this);
        src?.AddHook(WndProcHook);
    }

    /// <summary>Real cable hot-unplug freezes WPF when a window stays on the
    /// dying display (observed 2026-12-10: full process deadlock before any
    /// managed display-change handler runs). On WM_DISPLAYCHANGE, move the
    /// HWND to the primary screen immediately via plain Win32 — before WPF's
    /// media/composition layer processes the dead monitor. The managed
    /// retarget/suspend path (MainWindow.OnDisplayTopologyChanged) still runs
    /// afterwards and puts the window on the correct display.</summary>
    private IntPtr WndProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_DISPLAYCHANGE)
        {
            try
            {
                var p = System.Windows.Forms.Screen.PrimaryScreen;
                if (p != null)
                {
                    var b = p.Bounds;
                    SetWindowPos(hwnd, IntPtr.Zero, b.Left, b.Top, b.Width, b.Height,
                        SWP_NOZORDER | SWP_NOACTIVATE);
                }
            }
            catch { }
        }
        return IntPtr.Zero; // let WPF continue its own processing
    }

    private const int WM_DISPLAYCHANGE = 0x007E;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
        int X, int Y, int cx, int cy, uint uFlags);

    /// <summary>Cover the whole screen (physical pixels). WPF window
    /// coordinates are DIPs, so divide by the DPI scale of the target
    /// monitor — same approach as OutputModule.</summary>
    public void ShowFullscreenOn(System.Windows.Forms.Screen screen)
    {
        var b = screen.Bounds;
        _targetX = b.Left;
        _targetY = b.Top;
        _targetW = b.Width;
        _targetH = b.Height;
        var scale = Output.OutputModule.DpiScaleAt(b.Left + b.Width / 2, b.Top + b.Height / 2);
        Left = b.Left / scale;
        Top = b.Top / scale;
        Width = b.Width / scale;
        Height = b.Height / scale;
        Show();
        // WS_EX_TOOLWINDOW keeps the clean feed out of Alt-Tab/Taskbar.
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            var ex = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW);
            EnsureChildHwnd(hwnd);
        }
    }

    /// <summary>Pixel size of the child client area (what the DIB/BitBlt
    /// covers); 0x0 until the child HWND exists.</summary>
    public (int W, int H) ClientPixelSize
    {
        get
        {
            if (_childHwnd == IntPtr.Zero) return (0, 0);
            var rc = new RECT();
            GetClientRect(_childHwnd, ref rc);
            return (rc.Right - rc.Left, rc.Bottom - rc.Top);
        }
    }

    /// <summary>Filho "STATIC" cobrindo todo o client area: o GDI desenha
    /// nele via BitBlt sem brigar com a composição DComp do WPF (airspace).
    /// Criado na UI thread; desenhado pela thread apresentadora via
    /// GetDC/ReleaseDC (legal cross-thread — GetDC trava a janela).</summary>
    private void EnsureChildHwnd(IntPtr parentHwnd)
    {
        var rc = new RECT();
        GetClientRect(parentHwnd, ref rc);
        var cw = Math.Max(1, rc.Right - rc.Left);
        var ch = Math.Max(1, rc.Bottom - rc.Top);
        if (_childHwnd != IntPtr.Zero)
        {
            // Retarget/resolucao mudou: acompanha o novo client area.
            SetWindowPos(_childHwnd, IntPtr.Zero, 0, 0, cw, ch, SWP_NOZORDER | SWP_NOACTIVATE);
            return;
        }
        _childHwnd = CreateWindowEx(0, "STATIC", "",
            WS_CHILD | WS_VISIBLE | WS_CLIPSIBLINGS | WS_CLIPCHILDREN,
            0, 0, cw, ch,
            parentHwnd, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        Diagnostics?.Invoke($"[ProgramOut] child hwnd=0x{_childHwnd.ToInt64():X} {cw}x{ch}");
    }

    /// <summary>Bounds do monitor de saida em pixels (alvo do vblank),
    /// usado pelo RenderPacer para o lockstep; W=0 antes de ShowFullscreenOn.</summary>
    public (int X, int Y, int W, int H) OutputVBlankTarget
        => (_targetX, _targetY, _targetW, _targetH);

    /// <summary>Feed one composition frame (bottom-up BGRA, reused buffer).
    /// Chamado na render thread: só copia para o slot pending (latest-wins —
    /// frame intermediário é descartado se o apresentador estiver ocupado).</summary>
    public void SetFrame(byte[] bottomUpBgra, int width, int height)
    {
        var len = width * height * 4;
        if (bottomUpBgra.Length < len) return;
        if (Interlocked.Exchange(ref _framesSeen, _framesSeen + 1) == 0)
            Diagnostics?.Invoke($"[ProgramOut] first SetFrame {width}x{height}");
        lock (_frameGate)
        {
            // Sem copia: o caller (RenderModule) garante o buffer imutavel
            // ate o proximo ciclo do pool (~3 capturas). Latest-wins:
            // sobrescrever _pendingFrame descarta o frame anterior.
            _pendingFrame = bottomUpBgra;
            _pendingW = width;
            _pendingH = height;
            // Set dentro do lock: evita lost-wakeup entre Wait e Reset
            // (podia pular um vblank inteiro e somar gap de 33-99ms).
            _frameReady.Set();
        }
    }

    /// <summary>Loop do apresentador GDI: drena o slot pending (latest-wins)
    /// e faz memcpy→DIB→BitBlt numa thread dedicada — fora da UI thread,
    /// sem WriteableBitmap (VerifyAccess) e sem custo WPF imaging. O BitBlt
    /// e' ancorado no vblank da saida fisica (DisplayVBlank): sem isso o
    /// present livre de ~59,4/s batia de fase contra o refresh da TV 60Hz
    /// (repeticao/atraso visivel a cada ~1-2s).</summary>
    private void PresenterLoop()
    {
        var statsClock = System.Diagnostics.Stopwatch.StartNew();
        double msSum = 0, msMax = 0;
        int winFrames = 0;
        long lastPresentTs = 0;
        double gapMax = 0;
        var vblankOk = false;
        try
        {
            while (!_presenterStop)
            {
                _frameReady.Wait();
                if (_presenterStop) break;
                byte[] frame;
                int w, h;
                lock (_frameGate)
                {
                    if (_pendingFrame == null) { _frameReady.Reset(); continue; }
                    frame = _pendingFrame;
                    w = _pendingW;
                    h = _pendingH;
                    _pendingFrame = null;
                    _frameReady.Reset();
                }
                try
                {
                    vblankOk = _vblank.Ensure(_targetX, _targetY, _targetW, _targetH)
                        && _vblank.WaitNext();
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    PresentGdi(frame, w, h);
                    sw.Stop();
                    var ts = System.Diagnostics.Stopwatch.GetTimestamp();
                    if (lastPresentTs != 0)
                    {
                        var gap = (ts - lastPresentTs) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                        if (gap > gapMax) gapMax = gap;
                    }
                    lastPresentTs = ts;
                    msSum += sw.Elapsed.TotalMilliseconds;
                    if (sw.Elapsed.TotalMilliseconds > msMax) msMax = sw.Elapsed.TotalMilliseconds;
                    winFrames++;
                    _framesWritten++;
                    if (_framesWritten == 1)
                        Diagnostics?.Invoke($"[ProgramOut] first frame presented {w}x{h}");
                }
                catch (Exception ex)
                {
                    // Falha aqui = tela preta: loga a primeira e a cada 300.
                    _writeFailCount++;
                    if (_writeFailCount == 1 || _writeFailCount % 300 == 0)
                        Diagnostics?.Invoke($"[ProgramOut] GDI present failed x{_writeFailCount}: {ex.GetType().Name}: {ex.Message}");
                }
                if (statsClock.ElapsedMilliseconds >= 10000)
                {
                    var secs = statsClock.Elapsed.TotalSeconds;
                    if (winFrames > 0)
                        Diagnostics?.Invoke($"[ProgramOut] gdi_present avg={msSum / winFrames:F1}ms max={msMax:F0}ms frames={winFrames} in {secs:F1}s vblank={(vblankOk ? "on" : "off")} gap_max={gapMax:F0}ms");
                    msSum = 0; msMax = 0; winFrames = 0; gapMax = 0; lastPresentTs = 0;
                    statsClock.Restart();
                }
                // Sem pool local: o buffer pertence ao RenderModule (rotativo).
            }
        }
        finally
        {
            _vblank.Dispose();
        }
    }

    /// <summary>Copiadas para o DIB e BitBlt no HWND filho. O DIB é
    /// bottom-up (biHeight positivo) — casa com o readback GL bottom-up,
    /// sem flip CPU nem transform. BI_RGB 32bpp ignora o byte alfa (X).
    /// Com a captura no tamanho do cliente (RenderModule.SetProgramCaptureTarget)
    /// o caminho e' BitBlt 1:1 (~1-2ms); StretchBlt so quando a captura foi
    /// limitada (ex.: saida 4K). COLORONCOLOR (~1ms) e' usado no lugar de
    /// HALFTONE (~25ms medido a 720p->1080p — filtro por software que nao
    /// cabe em 16,7ms): o redimensionamento qualificado ja' acontece na GPU
    /// ao desenhar o FBO de captura.</summary>
    private void PresentGdi(byte[] frame, int w, int h)
    {
        if (_childHwnd == IntPtr.Zero) return;
        EnsureDib(w, h);
        var len = w * h * 4;
        Marshal.Copy(frame, 0, _dibBits, len);
        var hdcWin = GetDC(_childHwnd);
        if (hdcWin == IntPtr.Zero) return;
        try
        {
            var rc = new RECT();
            GetClientRect(_childHwnd, ref rc);
            var cw = rc.Right - rc.Left;
            var ch = rc.Bottom - rc.Top;
            if (w == cw && h == ch)
            {
                BitBlt(hdcWin, 0, 0, cw, ch, _hdcMem, 0, 0, SRCCOPY);
            }
            else
            {
                SetStretchBltMode(hdcWin, COLORONCOLOR);
                StretchBlt(hdcWin, 0, 0, cw, ch, _hdcMem, 0, 0, w, h, SRCCOPY);
            }
        }
        finally { ReleaseDC(_childHwnd, hdcWin); }
    }

    private void EnsureDib(int w, int h)
    {
        if (_dibW == w && _dibH == h && _hbmDib != IntPtr.Zero) return;
        DeleteDib();
        _hdcScreen = GetDC(IntPtr.Zero);
        _hdcMem = CreateCompatibleDC(_hdcScreen);
        var bmi = new BITMAPINFO
        {
            bmiHeader = new BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = w,
                biHeight = h,          // positivo = bottom-up (igual GL)
                biPlanes = 1,
                biBitCount = 32,
                biCompression = 0      // BI_RGB
            }
        };
        _hbmDib = CreateDIBSection(_hdcMem, ref bmi, 0, out _dibBits, IntPtr.Zero, 0);
        SelectObject(_hdcMem, _hbmDib);
        _dibW = w;
        _dibH = h;
    }

    private void DeleteDib()
    {
        if (_hbmDib != IntPtr.Zero) { DeleteObject(_hbmDib); _hbmDib = IntPtr.Zero; }
        if (_hdcMem != IntPtr.Zero) { DeleteDC(_hdcMem); _hdcMem = IntPtr.Zero; }
        if (_hdcScreen != IntPtr.Zero) { ReleaseDC(IntPtr.Zero, _hdcScreen); _hdcScreen = IntPtr.Zero; }
        _dibBits = IntPtr.Zero;
        _dibW = _dibH = 0;
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_closedByOwner) return;
        e.Cancel = true; // owner decides when the feed really closes
        ClosedExternally?.Invoke();
    }

    public void CloseFromOwner()
    {
        _closedByOwner = true;
        _presenterStop = true;
        _frameReady.Set();
        // Sem Join: o loop pode estar em GetDC/BitBlt e o Close na UI
        // thread não pode esperar — a thread é background e morre junto.
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (_childHwnd != IntPtr.Zero) { DestroyWindow(_childHwnd); _childHwnd = IntPtr.Zero; }
    }

    // ---------- Win32 ----------
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const uint WS_CHILD = 0x40000000;
    private const uint WS_VISIBLE = 0x10000000;
    private const uint WS_CLIPSIBLINGS = 0x04000000;
    private const uint WS_CLIPCHILDREN = 0x02000000;
    private const int SRCCOPY = 0x00CC0020;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public uint biSize; public int biWidth, biHeight;
        public ushort biPlanes, biBitCount;
        public uint biCompression, biSizeImage;
        public int biXPelsPerMeter, biYPelsPerMeter;
        public uint biClrUsed, biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)]
        public uint[] bmiColors;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr CreateWindowEx(uint dwExStyle, string lpClassName,
        string lpWindowName, uint dwStyle, int x, int y, int w, int h,
        IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hWnd, ref RECT lpRect);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr hdc, int x, int y, int w, int h,
        IntPtr hdcSrc, int x1, int y1, int rop);
    [DllImport("gdi32.dll")] private static extern bool StretchBlt(IntPtr hdc, int x, int y, int w, int h,
        IntPtr hdcSrc, int x1, int y1, int w1, int h1, int rop);
    [DllImport("gdi32.dll")] private static extern int SetStretchBltMode(IntPtr hdc, int mode);
    private const int COLORONCOLOR = 3;
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi,
        uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);
}
