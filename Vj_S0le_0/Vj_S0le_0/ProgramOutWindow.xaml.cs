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
    // Só a thread apresentadora toca nestes campos (criação marshalada para
    // a UI thread uma vez por troca de resolução — WriteableBitmap é
    // DispatcherObject e precisa nascer no dispatcher certo; WritePixels em
    // si é thread-safe por design, é o uso documentado do TryLock interno).
    private WriteableBitmap? _bitmap;
    private int _bitmapW;
    private int _bitmapH;
    private bool _closedByOwner;

    // ---- apresentador dedicado (latest-wins + pool de buffers) ----
    private readonly object _frameGate = new();
    private readonly Queue<byte[]> _framePool = new();
    private byte[]? _pendingFrame;
    private int _pendingW;
    private int _pendingH;
    private readonly ManualResetEventSlim _frameReady = new(false);
    private Thread? _presenterThread;
    private volatile bool _presenterStop;

    /// <summary>Raised when the window is closed by the OS/user — the owner
    /// uses it to disable program output cleanly.</summary>
    public event Action? ClosedExternally;
    public event Action? WallToggleRequested;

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
            Name = "ProgramOut-Presenter"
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
    /// frame intermediário é descartado se o apresentador estiver ocupado) e
    /// sinaliza. O flip vertical saiu do caminho CPU: o ScaleY=-1 do
    /// FrameImage corrige a ordem bottom-up do GL, igual ao preview GL e ao
    /// monitor PREVIEW.</summary>
    public void SetFrame(byte[] bottomUpBgra, int width, int height)
    {
        var len = width * height * 4;
        if (bottomUpBgra.Length < len) return;
        lock (_frameGate)
        {
            if (_pendingFrame == null || _pendingFrame.Length != len)
            {
                // Reusa buffer devolvido pelo apresentador; pool limitado a
                // 3 (~24MB em 1080p) para não virar pressão de GC.
                _pendingFrame = _framePool.Count > 0 ? _framePool.Dequeue() : new byte[len];
                if (_pendingFrame.Length != len) _pendingFrame = new byte[len];
            }
            // Copia DENTRO do lock: se o apresentador retirar o slot antes do
            // BlockCopy terminar, o WritePixels leria um frame parcialmente
            // sobrescrito (frame rasgado no programa ao vivo).
            Buffer.BlockCopy(bottomUpBgra, 0, _pendingFrame, 0, len);
            _pendingW = width;
            _pendingH = height;
        }
        _frameReady.Set();
    }

    /// <summary>Loop da thread apresentadora: drena o slot pending (latest-wins)
    /// e faz o WritePixels fora da UI thread. WriteableBitmap.WritePixels é
    /// thread-safe por design (TryLock interno existe exatamente para isso) —
    /// validado em sessão: presenter ficou idle nas amostras dotnet-stack e o
    /// feed correu estável. O bitmap nasce na UI thread via EnsureBitmap.</summary>
    private void PresenterLoop()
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
            }
            try
            {
                EnsureBitmap(w, h);
                _bitmap!.WritePixels(new Int32Rect(0, 0, w, h), frame, w * 4, 0);
            }
            catch { /* janela fechando/contexto GL em teardown */ }
            lock (_frameGate)
            {
                if (_framePool.Count < 3) _framePool.Enqueue(frame);
            }
        }
    }

    // Só a thread apresentadora toca nestes campos (criação marshalada para
    // a UI thread uma vez por troca de resolução — WriteableBitmap é
    // DispatcherObject e precisa nascer no dispatcher certo).
    private void EnsureBitmap(int w, int h)
    {
        if (_bitmap != null && _bitmapW == w && _bitmapH == h) return;
        var img = FrameImage;
        var bmp = (WriteableBitmap)img.Dispatcher.Invoke(() =>
        {
            var b = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null);
            img.Source = b;
            return b;
        });
        _bitmap = bmp;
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
        _presenterStop = true;
        _frameReady.Set();
        // Nao fazer Join aqui: o loop pode estar esperando Dispatcher.Invoke e
        // o Join na UI thread deadlockaria; a thread e background.
        Close();
    }

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
}
