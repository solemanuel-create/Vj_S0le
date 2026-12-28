using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Vj_S0le_0;

/// <summary>
/// Dedicated program-out window (Resolume/MadMapper-style clean feed): a
/// borderless, topmost, fullscreen window on the chosen display that shows
/// ONLY the final composition — no chrome, no cursor, no taskbar entry.
/// Frames arrive as bottom-up BGRA read back from the composition FBO by
/// <see cref="Render.RenderModule"/>. O WritePixels do WriteableBitmap 1080p
/// custa ~15-30ms (TryLock + memcpy + re-upload da textura inteira) — na UI
/// thread isso derrubava o frame rate para ~8fps medido ([PERF] cap-prog
/// ~36-50ms/chamada). Por isso SetFrame só faz um Array.Copy para um slot
/// latest-wins e sinaliza a thread apresentadora dedicada, que faz o
/// WritePixels fora da render thread. WriteableBitmap suporta escrita
/// cross-thread por design (é o caso de uso do TryLock interno).
/// </summary>
public partial class ProgramOutWindow : Window
{
    // ---- drenagem na UI thread (latest-wins + pool de buffers) ----
    // WriteableBitmap.WritePixels faz VerifyAccess: NAO e' thread-safe —
    // lanca InvalidOperationException fora da thread dona (medido em
    // 2026-12-28: tela preta com "thread de chamada nao pode acessar").
    // Por isso o WritePixels roda num DispatcherTimer da propria UI thread;
    // SetFrame (render thread) so' copia para o slot pending e a UI drena
    // o frame mais recente — latest-wins em vez de fila.
    private readonly object _frameGate = new();
    private readonly Queue<byte[]> _framePool = new();
    private byte[]? _pendingFrame;
    private int _pendingW;
    private int _pendingH;
    private readonly System.Windows.Threading.DispatcherTimer _uiPump;
    private WriteableBitmap? _bitmap;
    private int _bitmapW;
    private int _bitmapH;
    private bool _closedByOwner;
    private int _framesWritten;
    private int _writeFailCount;
    private int _framesSeen;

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
        _uiPump = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(33) // ~30fps de feed
        };
        _uiPump.Tick += (_, _) => DrainPendingFrame();
        _uiPump.Start();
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
        }
    }

    /// <summary>Feed one composition frame (bottom-up BGRA, reused buffer).
    /// Chamado na render thread: só copia para o slot pending (latest-wins —
    /// frame intermediário é descartado se a UI estiver ocupada). O flip
    /// vertical saiu do caminho CPU: o ScaleY=-1 do FrameImage corrige a
    /// ordem bottom-up do GL, igual ao preview GL e ao monitor PREVIEW.</summary>
    public void SetFrame(byte[] bottomUpBgra, int width, int height)
    {
        var len = width * height * 4;
        if (bottomUpBgra.Length < len) return;
        if (Interlocked.Exchange(ref _framesSeen, _framesSeen + 1) == 0)
            Diagnostics?.Invoke($"[ProgramOut] first SetFrame {width}x{height}");
        lock (_frameGate)
        {
            if (_pendingFrame == null || _pendingFrame.Length != len)
            {
                // Reusa buffer devolvido pelo dreno; pool limitado a
                // 3 (~24MB em 1080p) para não virar pressão de GC.
                _pendingFrame = _framePool.Count > 0 ? _framePool.Dequeue() : new byte[len];
                if (_pendingFrame.Length != len) _pendingFrame = new byte[len];
            }
            // Copia DENTRO do lock: se o dreno retirar o slot antes do
            // BlockCopy terminar, o WritePixels leria um frame parcialmente
            // sobrescrito (frame rasgado no programa ao vivo).
            Buffer.BlockCopy(bottomUpBgra, 0, _pendingFrame, 0, len);
            _pendingW = width;
            _pendingH = height;
        }
        // Sem evento: o _uiPump drena no proprio ritmo (~30fps, latest-wins).
    }

    /// <summary>Dreno na UI thread: pega o slot pending mais recente
    /// (latest-wins — frames intermediários são descartados se a UI estiver
    /// ocupada) e faz o WritePixels aqui, única thread autorizada pelo
    /// VerifyAccess do WriteableBitmap. O flip vertical saiu do caminho CPU:
    /// o ScaleY=-1 do FrameImage corrige a ordem bottom-up do GL.</summary>
    private void DrainPendingFrame()
    {
        byte[] frame;
        int w, h;
        lock (_frameGate)
        {
            if (_pendingFrame == null) return;
            frame = _pendingFrame;
            w = _pendingW;
            h = _pendingH;
            _pendingFrame = null;
        }
        try
        {
            EnsureBitmap(w, h);
            _bitmap!.WritePixels(new Int32Rect(0, 0, w, h), frame, w * 4, 0);
            _framesWritten++;
            if (_framesWritten == 1)
                Diagnostics?.Invoke($"[ProgramOut] first frame presented {w}x{h}");
        }
        catch (Exception ex)
        {
            // Falha aqui = tela preta: loga a primeira e a cada 300 falhas.
            _writeFailCount++;
            if (_writeFailCount == 1 || _writeFailCount % 300 == 0)
                Diagnostics?.Invoke($"[ProgramOut] WritePixels failed x{_writeFailCount}: {ex.GetType().Name}: {ex.Message}");
        }
        lock (_frameGate)
        {
            if (_framePool.Count < 3) _framePool.Enqueue(frame);
        }
    }

    private void EnsureBitmap(int w, int h)
    {
        if (_bitmap != null && _bitmapW == w && _bitmapH == h) return;
        var b = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null);
        FrameImage.Source = b;
        _bitmap = b;
        _bitmapW = w;
        _bitmapH = h;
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
        _uiPump.Stop();
        Close();
    }

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
}
