using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Vj_S0le_0;

/// <summary>
/// Dedicated program-out window (Resolume/MadMapper-style clean feed): a
/// borderless, topmost, fullscreen window on the chosen display that shows
/// ONLY the final composition — no chrome, no cursor, no taskbar entry.
///
/// Janela Win32 PURA (2026-12-29): antes era uma Window WPF hospedando um
/// HWND filho "STATIC" desenhado via GDI. Agora e' um top-level Win32 puro
/// (RegisterClassExW/CreateWindowExW, WS_POPUP, WS_EX_TOPMOST|
/// WS_EX_TOOLWINDOW) — presenter GDI sem airspace WPF×GDI nem WriteableBitmap.
/// O WndProc cuida de teclado (Esc/F11 fecha, W alterna Wall), WM_CLOSE,
/// WM_DISPLAYCHANGE e WM_SIZE.
///
/// ATENCAO (honestidade do diagnostico): as TRAVAS de 10-15s vistas na TV
/// em 2026-12-29 NAO eram deste caminho — o FrameArrived da webcam parava
/// por pool esgotado (SoftwareBitmap de VideoMediaFrame nunca descartado);
/// ver Media/WebcamMediaSource.cs (Dispose no finally) e DECISIONS.md.
/// O presenter em si cumpria 600 BitBlts/10s, avg ~2,5-2,9ms, gap_max
/// 16-44ms (log [ProgramOut] gdi_present).
///
/// Frames chegam bottom-up BGRA do FBO de composicao (RenderModule) e o
/// present NAO usa WPF imaging (nada de WriteableBitmap/VerifyAccess na UI
/// thread). A thread "ProgramOut-Gdi" acorda no vblank da saida fisica
/// (Core/DisplayVBlank → IDXGIOutput::WaitForVBlank), drena o ultimo frame
/// publicado (latest-wins), copia para o DIB (memcpy 8MB, solta o slot do
/// pool do RenderModule em ~1-2ms) e faz BitBlt 1:1 no HWND filho — o
/// conteudo entra no surface logo apos o vblank e tem o refresh inteiro
/// (~16,7ms) ate o proximo.
/// </summary>
public sealed class ProgramOutWindow
{
    // ---- slot pending (render thread → apresentador GDI, latest-wins) ----
    // O buffer vem do pool rotativo do RenderModule (4 slots): guardamos a
    // REFERENCIA sem copiar; o apresentador drena e copia para o DIB no
    // inicio do ciclo (~1-2ms), muito antes do reuso do slot (~67ms a 60fps).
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
    private volatile bool _closedByOwner;
    private int _closeRequested;

    // ---- top-level Win32 (criado/destruido na UI thread) ----
    private IntPtr _hwnd;
    private readonly int _uiThreadId;
    private bool _shownLogged;
    private double _targetScale = 1.0;

    // ---- HWND filho + GDI (só a thread apresentadora toca o DIB) ----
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

    public ProgramOutWindow()
    {
        _uiThreadId = GetCurrentThreadId();
        EnsureClassRegistered();
        _hwnd = CreateWindowExW(WS_EX_TOPMOST | WS_EX_TOOLWINDOW, WindowClassName, "Vj_S0le Program Out",
            WS_POPUP | WS_CLIPCHILDREN | WS_CLIPSIBLINGS, 0, 0, 1, 1,
            IntPtr.Zero, IntPtr.Zero, GetModuleHandleW(null), IntPtr.Zero);
        if (_hwnd != IntPtr.Zero)
            Instances[_hwnd] = this;
        _presenterThread = new Thread(PresenterLoop)
        {
            IsBackground = true,
            Name = "ProgramOut-Gdi",
            // Acorda logo na liberacao do WaitForVBlank/BitBlt — o orcamento
            // e' um refresh (16,7ms) e o BitBlt ainda custa ~1-2ms.
            Priority = ThreadPriority.AboveNormal
        };
        _presenterThread.Start();
    }

    // ---------- class registration / WndProc ----------
    private const string WindowClassName = "VjS0leProgramOutWindow";
    private const uint CS_VREDRAW = 0x0001;
    private const uint CS_HREDRAW = 0x0002;
    private const int BLACK_BRUSH = 4;
    private const int ERROR_CLASS_ALREADY_EXISTS = 1410;
    private static readonly ConcurrentDictionary<IntPtr, ProgramOutWindow> Instances = new();
    private static readonly object ClassGate = new();
    private static bool _classRegistered;
    // Mantem o delegate vivo: o ponteiro nativo aponta para ele.
    private static WndProcDelegate? _classProc;

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private static void EnsureClassRegistered()
    {
        if (_classRegistered) return;
        lock (ClassGate)
        {
            if (_classRegistered) return;
            _classProc = ClassWndProc;
            var wc = new WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                style = CS_HREDRAW | CS_VREDRAW,
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_classProc),
                hInstance = GetModuleHandleW(null),
                hbrBackground = GetStockObject(BLACK_BRUSH),
                lpszClassName = WindowClassName,
            };
            if (RegisterClassExW(ref wc) == 0)
            {
                var err = Marshal.GetLastWin32Error();
                if (err != ERROR_CLASS_ALREADY_EXISTS)
                    throw new InvalidOperationException($"RegisterClassExW('{WindowClassName}') failed: {err}");
            }
            _classRegistered = true;
        }
    }

    private static IntPtr ClassWndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (Instances.TryGetValue(hwnd, out var win))
            return win.WndProc(hwnd, msg, wParam, lParam);
        return DefWindowProc(hwnd, msg, wParam, lParam);
    }

    private IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case WM_KEYDOWN:
                if (HandleKeyDown(wParam, lParam)) return IntPtr.Zero;
                break;
            case WM_CLOSE:
                if (!_closedByOwner)
                {
                    // Owner decide quando o feed fecha de verdade.
                    ClosedExternally?.Invoke();
                    return IntPtr.Zero;
                }
                break;
            case WM_DISPLAYCHANGE:
                // Cabo puxado fisicamente: sai do monitor moribundo antes de
                // qualquer processamento de composicao; o owner depois
                // reescolhe a tela certa (MainWindow.OnDisplayTopologyChanged).
                try
                {
                    var p = System.Windows.Forms.Screen.PrimaryScreen;
                    if (p != null && _hwnd != IntPtr.Zero)
                    {
                        var b = p.Bounds;
                        SetWindowPos(_hwnd, IntPtr.Zero, b.Left, b.Top, b.Width, b.Height,
                            SWP_NOZORDER | SWP_NOACTIVATE);
                    }
                }
                catch { }
                break;
            case WM_SIZE:
                if (wParam.ToInt64() != SIZE_MINIMIZED) ResizeChildToClient();
                break;
            case WM_SETCURSOR:
                if ((lParam.ToInt64() & 0xFFFF) == HTCLIENT)
                {
                    SetCursor(IntPtr.Zero);
                    return new IntPtr(1);
                }
                break;
            case WM_NCDESTROY:
                Instances.TryRemove(hwnd, out _);
                if (_hwnd == hwnd) _hwnd = IntPtr.Zero;
                _childHwnd = IntPtr.Zero;
                break;
        }
        return DefWindowProc(hwnd, msg, wParam, lParam);
    }

    private bool HandleKeyDown(IntPtr wParam, IntPtr lParam)
    {
        var vk = (int)wParam.ToInt64();
        var repeat = (lParam.ToInt64() & (1L << 30)) != 0;
        switch (vk)
        {
            case VK_W:
                if ((GetKeyState(VK_CONTROL) & 0x8000) == 0
                    && (GetKeyState(VK_MENU) & 0x8000) == 0
                    && (GetKeyState(VK_SHIFT) & 0x8000) == 0)
                {
                    if (!repeat) WallToggleRequested?.Invoke();
                    return true;
                }
                return false;
            case VK_F11:
                if (!repeat) ClosedExternally?.Invoke();
                return true;
            case VK_ESCAPE:
                ClosedExternally?.Invoke();
                return true;
        }
        return false;
    }

    /// <summary>Cover the whole screen (physical pixels). O processo e'
    /// PerMonitorV2, entao bounds do monitor e SetWindowPos usam o mesmo
    /// espaco fisico — sem conversao DIP.</summary>
    public void ShowFullscreenOn(System.Windows.Forms.Screen screen)
    {
        var b = screen.Bounds;
        _targetX = b.Left;
        _targetY = b.Top;
        _targetW = b.Width;
        _targetH = b.Height;
        _targetScale = Output.OutputModule.DpiScaleAt(b.Left + b.Width / 2, b.Top + b.Height / 2);
        if (_hwnd == IntPtr.Zero) return;
        // Topmost + show sem ativar (o foco de teclado so vem por clique ou Activate()).
        SetWindowPos(_hwnd, HWND_TOPMOST, b.Left, b.Top, b.Width, b.Height,
            SWP_SHOWWINDOW | SWP_NOACTIVATE);
        EnsureChildHwnd(_hwnd);
        if (!_shownLogged)
        {
            _shownLogged = true;
            Diagnostics?.Invoke($"[ProgramOut] native window hwnd=0x{_hwnd.ToInt64():X} on {screen.DeviceName} {b.Width}x{b.Height}");
        }
    }

    /// <summary>Bounds em DIP do alvo atual (compatibilidade com o calculo
    /// do owner em OnDisplayTopologyChanged, que compara Left/Top/Width/Height).</summary>
    public double Left => _targetX / _targetScale;
    public double Top => _targetY / _targetScale;
    public double Width => _targetW / _targetScale;
    public double Height => _targetH / _targetScale;

    /// <summary>Trazer ao foco de teclado (single-display: F11 alterna a tela cheia).</summary>
    public void Activate()
    {
        var hwnd = _hwnd;
        if (hwnd == IntPtr.Zero) return;
        SetForegroundWindow(hwnd);
        SetFocus(hwnd);
    }

    /// <summary>Pixel size of the child client area (what the DIB/BitBlt
    /// covers); 0x0 until the child HWND exists.</summary>
    public (int W, int H) ClientPixelSize
    {
        get
        {
            var child = _childHwnd;
            if (child == IntPtr.Zero) return (0, 0);
            var rc = new RECT();
            GetClientRect(child, ref rc);
            return (rc.Right - rc.Left, rc.Bottom - rc.Top);
        }
    }

    /// <summary>Filho "STATIC" cobrindo todo o client area: o GDI desenha
    /// nele via BitBlt (padrao que a sonda final mediu a 60,1Hz na TV).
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
        _childHwnd = CreateWindowExW(0, "STATIC", "",
            WS_CHILD | WS_VISIBLE | WS_CLIPSIBLINGS | WS_CLIPCHILDREN,
            0, 0, cw, ch,
            parentHwnd, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        Diagnostics?.Invoke($"[ProgramOut] child hwnd=0x{_childHwnd.ToInt64():X} {cw}x{ch}");
    }

    private void ResizeChildToClient()
    {
        if (_hwnd == IntPtr.Zero || _childHwnd == IntPtr.Zero) return;
        var rc = new RECT();
        GetClientRect(_hwnd, ref rc);
        SetWindowPos(_childHwnd, IntPtr.Zero, 0, 0,
            Math.Max(1, rc.Right - rc.Left), Math.Max(1, rc.Bottom - rc.Top),
            SWP_NOZORDER | SWP_NOACTIVATE);
    }

    /// <summary>Bounds do monitor de saida em pixels (alvo do vblank),
    /// usado pelo RenderPacer para o lockstep; W=0 antes de ShowFullscreenOn.</summary>
    public (int X, int Y, int W, int H) OutputVBlankTarget
        => (_targetX, _targetY, _targetW, _targetH);

    /// <summary>Feed one composition frame (bottom-up BGRA, reused buffer).
    /// Chamado na render thread: só aponta o slot pending (latest-wins —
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
            // ate o proximo ciclo do pool (4 slots). Latest-wins:
            // sobrescrever _pendingFrame descarta o frame anterior.
            _pendingFrame = bottomUpBgra;
            _pendingW = width;
            _pendingH = height;
            // Set dentro do lock: evita lost-wakeup entre Wait e Reset
            // (podia pular um vblank inteiro e somar gap de 33-99ms).
            _frameReady.Set();
        }
    }

    /// <summary>Loop do apresentador GDI (vblank-first, 2026-12-29): acorda
    /// no vblank da saida fisica, drena o ultimo frame publicado e JA copia
    /// para o DIB (StageFrame) — o slot do pool do RenderModule e' solto em
    /// ~1-2ms em vez de ficar preso durante a espera do vblank (com o ring
    /// de 3 slots a 60Hz, prender o buffer por mais que ~50ms deixava o
    /// RenderModule reescrever o slot no meio do memcpy e podia rasgar o
    /// frame). O BitBlt (PresentStaged) sai do DIB ja' estaged, logo apos o
    /// vblank. Sem vblank (RDP/headless/alvo ainda nao publicado) cai em
    /// _frameReady.Wait(16) (~60Hz) sem girar em falso.</summary>
    private void PresenterLoop()
    {
        var statsClock = Stopwatch.StartNew();
        double msSum = 0, msMax = 0;
        double stagedMs = 0;
        int winFrames = 0;
        long lastPresentTs = 0;
        double gapMax = 0;
        var vblankOk = false;
        var hasStaged = false;
        try
        {
            while (!_presenterStop)
            {
                // 1) Ancorar no vblank da saida fisica (DisplayVBlank):
                //    o BitBlt entra no surface com o refresh inteiro pela frente.
                vblankOk = _vblank.Ensure(_targetX, _targetY, _targetW, _targetH)
                    && _vblank.WaitNext();
                if (!vblankOk)
                {
                    _frameReady.Wait(16);
                    if (_presenterStop) break;
                }

                // 2) Drenar o ultimo frame publicado (latest-wins) e copiar
                //    para o DIB imediatamente: o buffer pertence ao
                //    RenderModule e sera reescrito no proximo ciclo do pool.
                byte[]? frame = null;
                int w = 0, h = 0;
                lock (_frameGate)
                {
                    if (_pendingFrame != null)
                    {
                        frame = _pendingFrame;
                        w = _pendingW;
                        h = _pendingH;
                        _pendingFrame = null;
                        _frameReady.Reset();
                    }
                }
                if (frame != null)
                {
                    try
                    {
                        var swStage = Stopwatch.StartNew();
                        StageFrame(frame, w, h);
                        swStage.Stop();
                        stagedMs += swStage.Elapsed.TotalMilliseconds;
                        hasStaged = true;
                    }
                    catch (Exception ex)
                    {
                        ReportPresentFailure(ex);
                    }
                    frame = null;
                }
                if (!hasStaged) continue;

                // 3) BitBlt do DIB ja' estaged (1:1 quando a captura == cliente).
                try
                {
                    var sw = Stopwatch.StartNew();
                    PresentStaged();
                    sw.Stop();
                    var totalMs = stagedMs + sw.Elapsed.TotalMilliseconds;
                    stagedMs = 0;
                    var ts = Stopwatch.GetTimestamp();
                    if (lastPresentTs != 0)
                    {
                        var gap = (ts - lastPresentTs) * 1000.0 / Stopwatch.Frequency;
                        if (gap > gapMax) gapMax = gap;
                    }
                    lastPresentTs = ts;
                    msSum += totalMs;
                    if (totalMs > msMax) msMax = totalMs;
                    winFrames++;
                    _framesWritten++;
                    if (_framesWritten == 1)
                        Diagnostics?.Invoke($"[ProgramOut] first frame presented {w}x{h}");
                }
                catch (Exception ex)
                {
                    stagedMs = 0;
                    ReportPresentFailure(ex);
                }
                if (statsClock.ElapsedMilliseconds >= 10000)
                {
                    var secs = statsClock.Elapsed.TotalSeconds;
                    if (winFrames > 0)
                        Diagnostics?.Invoke($"[ProgramOut] gdi_present avg={msSum / winFrames:F1}ms max={msMax:F0}ms frames={winFrames} in {secs:F1}s vblank={(vblankOk ? "on" : "off")} gap_max={gapMax:F0}ms");
                    msSum = 0; msMax = 0; winFrames = 0; gapMax = 0; lastPresentTs = 0;
                    statsClock.Restart();
                }
            }
        }
        finally
        {
            _vblank.Dispose();
            DeleteDib();
        }
    }

    private void ReportPresentFailure(Exception ex)
    {
        // Falha aqui = tela preta: loga a primeira e a cada 300.
        _writeFailCount++;
        if (_writeFailCount == 1 || _writeFailCount % 300 == 0)
            Diagnostics?.Invoke($"[ProgramOut] GDI present failed x{_writeFailCount}: {ex.GetType().Name}: {ex.Message}");
    }

    /// <summary>Memcpy do frame para o DIB bottom-up (biHeight positivo —
    /// casa com o readback GL bottom-up, sem flip CPU). BI_RGB 32bpp ignora
    /// o byte alfa (X). Roda na thread apresentadora, logo apos drenar o
    /// slot pending.</summary>
    private void StageFrame(byte[] frame, int w, int h)
    {
        EnsureDib(w, h);
        Marshal.Copy(frame, 0, _dibBits, w * h * 4);
    }

    /// <summary>BitBlt/StretchBlt do DIB estaged no HWND filho. Com a captura
    /// no tamanho do cliente (RenderModule.SetProgramCaptureTarget) o
    /// caminho e' BitBlt 1:1 (~1-2ms); StretchBlt so quando a captura foi
    /// limitada (ex.: saida 4K). COLORONCOLOR (~1ms) e' usado no lugar de
    /// HALFTONE (~25ms medido a 720p->1080p — filtro por software que nao
    /// cabe em 16,7ms): o redimensionamento qualificado ja' acontece na GPU
    /// ao desenhar o FBO de captura.</summary>
    private void PresentStaged()
    {
        var child = _childHwnd;
        if (child == IntPtr.Zero) return;
        var hdcWin = GetDC(child);
        if (hdcWin == IntPtr.Zero) return;
        try
        {
            var rc = new RECT();
            GetClientRect(child, ref rc);
            var cw = rc.Right - rc.Left;
            var ch = rc.Bottom - rc.Top;
            if (_dibW == cw && _dibH == ch)
            {
                BitBlt(hdcWin, 0, 0, cw, ch, _hdcMem, 0, 0, SRCCOPY);
            }
            else
            {
                SetStretchBltMode(hdcWin, COLORONCOLOR);
                StretchBlt(hdcWin, 0, 0, cw, ch, _hdcMem, 0, 0, _dibW, _dibH, SRCCOPY);
            }
        }
        finally { ReleaseDC(child, hdcWin); }
    }

    private void EnsureDib(int w, int h)
    {
        if (_dibW == w && _dibH == h && _hbmDib != IntPtr.Zero && _dibBits != IntPtr.Zero) return;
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
        if (_hbmDib == IntPtr.Zero || _dibBits == IntPtr.Zero)
        {
            // Sem guarda, Marshal.Copy para ponteiro nulo seria AV nativo
            // (ProcessFailFast) — melhor falhar como excecao gerenciada.
            DeleteDib();
            throw new InvalidOperationException($"CreateDIBSection failed for {w}x{h}");
        }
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

    /// <summary>Fecha o feed por decisao do owner (idempotente). DestroyWindow
    /// so pode rodar na thread que criou a janela; fora dela, posta WM_CLOSE
    /// (o WndProc ve _closedByOwner e deixa o DefWindowProc destruir). Sem
    /// Join: a thread apresentadora e' background e morre junto.</summary>
    public void CloseFromOwner()
    {
        if (Interlocked.Exchange(ref _closeRequested, 1) != 0) return;
        _closedByOwner = true;
        _presenterStop = true;
        _frameReady.Set();
        var hwnd = _hwnd;
        if (hwnd == IntPtr.Zero) return;
        if (GetCurrentThreadId() == _uiThreadId)
            DestroyWindow(hwnd);
        else
            PostMessageW(hwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
    }

    // ---------- Win32 ----------
    private const uint WM_SIZE = 0x0005;
    private const uint WM_CLOSE = 0x0010;
    private const uint WM_SETCURSOR = 0x0020;
    private const uint WM_KEYDOWN = 0x0100;
    private const uint WM_DISPLAYCHANGE = 0x007E;
    private const uint WM_NCDESTROY = 0x0082;
    private const int SIZE_MINIMIZED = 1;
    private const int HTCLIENT = 1;
    private const int VK_W = 0x57;
    private const int VK_F11 = 0x7A;
    private const int VK_ESCAPE = 0x1B;
    private const int VK_SHIFT = 0x10;
    private const int VK_CONTROL = 0x11;
    private const int VK_MENU = 0x12;

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const uint WS_POPUP = 0x80000000;
    private const uint WS_EX_TOPMOST = 0x00000008;
    private const uint WS_EX_TOOLWINDOW = 0x00000080;
    private const uint WS_CHILD = 0x40000000;
    private const uint WS_VISIBLE = 0x10000000;
    private const uint WS_CLIPSIBLINGS = 0x04000000;
    private const uint WS_CLIPCHILDREN = 0x02000000;
    private const int SRCCOPY = 0x00CC0020;
    private const int COLORONCOLOR = 3;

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

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEXW
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string? lpszClassName;
        public IntPtr hIconSm;
    }

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern ushort RegisterClassExW(ref WNDCLASSEXW lpwcx);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr CreateWindowExW(uint dwExStyle, string lpClassName,
        string lpWindowName, uint dwStyle, int x, int y, int w, int h,
        IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);
    [DllImport("user32.dll")] private static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
        int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hWnd, ref RECT lpRect);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("user32.dll")] private static extern IntPtr SetCursor(IntPtr hCursor);
    [DllImport("user32.dll")] private static extern short GetKeyState(int nVirtKey);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern IntPtr SetFocus(IntPtr hWnd);
    [DllImport("gdi32.dll")] private static extern IntPtr GetStockObject(int i);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr GetModuleHandleW(string? lpModuleName);
    [DllImport("kernel32.dll")] private static extern int GetCurrentThreadId();
    [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr hdc, int x, int y, int w, int h,
        IntPtr hdcSrc, int x1, int y1, int rop);
    [DllImport("gdi32.dll")] private static extern bool StretchBlt(IntPtr hdc, int x, int y, int w, int h,
        IntPtr hdcSrc, int x1, int y1, int w1, int h1, int rop);
    [DllImport("gdi32.dll")] private static extern int SetStretchBltMode(IntPtr hdc, int mode);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi,
        uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);
}
