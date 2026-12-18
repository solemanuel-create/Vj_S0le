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
/// <see cref="Render.RenderModule"/> and are presented through a
/// WriteableBitmap (the WPF-side equivalent of the GL present; true GPU
/// texture sharing across GL contexts is not available under SharpGL/WPF).
/// </summary>
public partial class ProgramOutWindow : Window
{
    private WriteableBitmap? _bitmap;
    private int _bitmapW;
    private int _bitmapH;
    private byte[] _flipBuffer = Array.Empty<byte>();
    private bool _closedByOwner;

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

    /// <summary>Feed one composition frame (bottom-up BGRA, reused buffer —
    /// copied synchronously here).</summary>
    public void SetFrame(byte[] bottomUpBgra, int width, int height)
    {
        if (bottomUpBgra.Length < width * height * 4) return;
        if (_bitmap == null || _bitmapW != width || _bitmapH != height)
        {
            _bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgra32, null);
            _bitmapW = width;
            _bitmapH = height;
            FrameImage.Source = _bitmap;
        }

        var stride = width * 4;
        var needed = stride * height;
        if (_flipBuffer.Length != needed) _flipBuffer = new byte[needed];
        for (var y = 0; y < height; y++)
            Buffer.BlockCopy(bottomUpBgra, (height - 1 - y) * stride, _flipBuffer, y * stride, stride);
        _bitmap!.WritePixels(new Int32Rect(0, 0, width, height), _flipBuffer, stride, 0);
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
        Close();
    }

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
}
