using System;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Vj_S0le_0.Core;
using Forms = System.Windows.Forms;

namespace Vj_S0le_0.Output;

/// <summary>
/// Owns window placement: preview on the primary monitor, fullscreen output on
/// a projector/second screen. Watches Windows display-change events so an
/// unplugged projector or a resolution change falls back to the primary screen
/// instead of leaving the window off-screen.
/// </summary>
public sealed class OutputModule : IModule
{
    /// <summary>One video-wall cell: DIP rect inside the window + source screen index.</summary>
    public sealed record WallCellRect(double X, double Y, double Width, double Height, int ScreenIndex);

    private readonly Window _window;
    private readonly ILogger _logger;
    private readonly Action<bool>? _setChromeVisible;
    private readonly object _gate = new();
    private readonly List<int> _wallScreens = new();
    private bool _subscribed;
    private DispatcherTimer? _displaySettleTimer;

    // Retangulo fisico da saida direta (fullscreen da janela principal ou
    // primeiro monitor do wall). Referencia imutavel trocada atomicamente
    // para o Render-Pacer ler sem lock e sem tear entre x/y/w/h.
    private sealed class VBlankRect
    {
        public readonly int X, Y, W, H;
        public VBlankRect(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; }
    }
    private volatile VBlankRect? _vblankRect;

    public OutputModule(Window window, ILogger logger, Action<bool>? setChromeVisible = null)
    {
        _window = window;
        _logger = logger;
        _setChromeVisible = setChromeVisible;
    }

    public string Name => "Output";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }

    public int RequestedScreen { get; private set; } = -1;
    public bool IsFullscreen { get; private set; }
    public bool TargetMissing { get; private set; }
    public string CurrentScreen { get; private set; } = "unknown";
    public string CurrentBounds { get; private set; } = "unknown";
    public int ScreensCount => SafeScreens().Length;

    // Forms.Screen.Bounds reports physical pixels; WPF window coordinates are
    // DIPs. Resolve the real per-monitor DPI so HD/UHD/4K targets land
    // pixel-perfect instead of drifting under display scaling.
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(System.Drawing.Point pt, uint flags);
    [System.Runtime.InteropServices.DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    internal static double DpiScaleAt(int px, int py)
    {
        try
        {
            var h = MonitorFromPoint(new System.Drawing.Point(px, py), 2 /* MONITOR_DEFAULTTONEAREST */);
            if (h != IntPtr.Zero &&
                GetDpiForMonitor(h, 0 /* MDT_EFFECTIVE_DPI */, out var dx, out _) == 0 && dx > 0)
                return dx / 96.0;
        }
        catch { }
        return 1.0;
    }

    /// <summary>Wall mode: window spans the union of the requested screens.</summary>
    public bool WallActive => _wallScreens.Count > 0;
    public IReadOnlyList<int> WallScreens => _wallScreens;

    /// <summary>Cell rects in window coordinates, one per wall screen.</summary>
    public IReadOnlyList<WallCellRect> WallCells { get; private set; } = Array.Empty<WallCellRect>();

    /// <summary>Bounds fisicos (px) da saida direta para o lockstep de vblank:
    /// fullscreen da janela principal ou primeiro monitor valido do wall.
    /// Null quando a saida nao esta em modo direto (preview).</summary>
    public (int X, int Y, int W, int H)? FullscreenVBlankTarget
    {
        get
        {
            var r = _vblankRect;
            return r != null ? (r.X, r.Y, r.W, r.H) : null;
        }
    }

    public void Initialize()
    {
        try
        {
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            _subscribed = true;
            Health = ModuleHealth.Healthy;
        }
        catch (Exception ex)
        {
            // Non-interactive sessions may reject system event hooks; output
            // still works, only hot-plug detection is lost.
            Health = ModuleHealth.Degraded;
            LastError = ex.Message;
            _logger.Warn($"[Output] Display change hook unavailable: {ex.Message}");
        }

        if (RequestedScreen >= 0)
            LogCurrent("ready");
        else
            LogCurrent("preview");
    }

    public void Update(double deltaTime) { }
    public void Render() { }

    /// <summary>Move the output to a monitor index (0 = primary).</summary>
    public void Apply(int screenIndex, bool fullscreen)
    {
        if (WallActive)
        {
            _logger.Info("[Output] Apply ignored while wall mode is active");
            return;
        }
        RequestedScreen = screenIndex;
        IsFullscreen = fullscreen;

        var screens = SafeScreens();
        if (screens.Length == 0)
        {
            _vblankRect = null;
            Health = ModuleHealth.Degraded;
            LastError = "No screens reported";
            _logger.Warn("[Output] No screens reported; keeping current window placement");
            return;
        }

        var index = screenIndex;
        TargetMissing = false;
        if (index < 0 || index >= screens.Length)
        {
            TargetMissing = true;
            index = 0;
            _logger.Warn($"[Output] Screen {screenIndex} unavailable (screens={screens.Length}); falling back to primary");
        }

        try
        {
            var screen = screens[index];
            var area = fullscreen ? screen.Bounds : screen.WorkingArea;
            var s = DpiScaleAt(area.Left + area.Width / 2, area.Top + area.Height / 2);
            _window.WindowStartupLocation = WindowStartupLocation.Manual;
            _window.WindowState = WindowState.Normal;

            if (fullscreen)
            {
                _window.WindowStyle = WindowStyle.None;
                _window.ResizeMode = ResizeMode.NoResize;
                _window.Left = area.Left / s;
                _window.Top = area.Top / s;
                _window.Width = area.Width / s;
                _window.Height = area.Height / s;
            }
            else
            {
                _window.WindowStyle = WindowStyle.SingleBorderWindow;
                _window.ResizeMode = ResizeMode.CanResize;
                _window.Left = area.Left / s;
                _window.Top = area.Top / s;
                _window.Width = Math.Max(_window.MinWidth, area.Width / s * 0.9);
                _window.Height = Math.Max(_window.MinHeight, area.Height / s * 0.9);
                _window.WindowState = WindowState.Normal;
            }

            CurrentScreen = screen.DeviceName;
            CurrentBounds = area.ToString();
            _vblankRect = fullscreen ? new VBlankRect(area.Left, area.Top, area.Width, area.Height) : null;
            _setChromeVisible?.Invoke(!fullscreen);
            _logger.Info($"[Output] {(fullscreen ? "fullscreen" : "preview")} screen={index} device={screen.DeviceName} bounds={area}");
            Health = ModuleHealth.Healthy;
            LastError = null;
        }
        catch (Exception ex)
        {
            _vblankRect = null;
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[Output] Apply screen failed", ex);
        }
    }

    /// <summary>
    /// Video wall: stretch the window over the union of the given screen
    /// indexes and expose one cell rect per screen. An empty list disables
    /// wall mode and restores the previous single-screen placement.
    /// </summary>
    public void SetWall(IReadOnlyList<int> screenIndices)
    {
        var wanted = new List<int>();
        foreach (var i in screenIndices ?? Array.Empty<int>())
            if (!wanted.Contains(i)) wanted.Add(i);
        wanted.Sort();

        if (wanted.Count == 0)
        {
            if (_wallScreens.Count == 0) return;
            _wallScreens.Clear();
            WallCells = Array.Empty<WallCellRect>();
            Apply(RequestedScreen < 0 ? 0 : RequestedScreen, IsFullscreen);
            _logger.Info("[Output] wall off");
            return;
        }

        var screens = SafeScreens();
        var cells = new List<WallCellRect>();
        var union = Forms.Screen.PrimaryScreen?.Bounds ?? new System.Drawing.Rectangle(0, 0, 1920, 1080);
        var first = true;
        var missing = false;
        System.Drawing.Rectangle? wallVBlank = null;
        foreach (var idx in wanted)
        {
            if (idx < 0 || idx >= screens.Length) { missing = true; continue; }
            var b = screens[idx].Bounds;
            if (first) { union = b; wallVBlank = b; first = false; }
            else union = System.Drawing.Rectangle.Union(union, b);
        }
        if (first) // no valid screen resolved
        {
            _logger.Warn($"[Output] wall: no valid screens in [{string.Join(",", wanted)}]");
            return;
        }

        var wallScale = DpiScaleAt(union.Left, union.Top);
        var mixedDpi = wanted.Any(idx =>
            idx >= 0 && idx < screens.Length &&
            Math.Abs(DpiScaleAt(screens[idx].Bounds.Left + 1, screens[idx].Bounds.Top + 1) - wallScale) > 0.01);
        if (mixedDpi)
            _logger.Warn($"[Output] wall spans mixed-DPI screens — WPF renders the window at a single scale ({wallScale:F2}); cells on other-DPI screens may misalign");

        foreach (var idx in wanted)
        {
            if (idx < 0 || idx >= screens.Length) continue;
            var b = screens[idx].Bounds;
            cells.Add(new WallCellRect(
                (b.Left - union.Left) / wallScale, (b.Top - union.Top) / wallScale,
                b.Width / wallScale, b.Height / wallScale, idx));
        }
        if (cells.Count == 0)
        {
            _logger.Warn($"[Output] wall: no valid screens in [{string.Join(",", wanted)}]");
            return;
        }

        _wallScreens.Clear();
        _wallScreens.AddRange(wanted);
        WallCells = cells;
        TargetMissing = missing;

        try
        {
            _window.WindowStartupLocation = WindowStartupLocation.Manual;
            _window.WindowStyle = WindowStyle.None;
            _window.ResizeMode = ResizeMode.NoResize;
            _window.Left = union.Left / wallScale;
            _window.Top = union.Top / wallScale;
            _window.Width = union.Width / wallScale;
            _window.Height = union.Height / wallScale;
            CurrentScreen = $"wall:{string.Join("+", wanted)}";
            CurrentBounds = union.ToString();
            // O centro do union pode cair entre monitores; usa o retangulo
            // do primeiro monitor valido para o vblank do wall.
            _vblankRect = wallVBlank is { } wb ? new VBlankRect(wb.Left, wb.Top, wb.Width, wb.Height) : null;
            _setChromeVisible?.Invoke(false);
            Health = ModuleHealth.Healthy;
            LastError = null;
            _logger.Info($"[Output] wall on screens=[{string.Join(",", wanted)}] union={union} cells={cells.Count}");
        }
        catch (Exception ex)
        {
            _vblankRect = null;
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[Output] Apply wall failed", ex);
        }
    }

    public void SetFullscreen(bool fullscreen)
    {
        if (WallActive) return; // wall owns placement until disabled
        Apply(RequestedScreen < 0 ? 0 : RequestedScreen, fullscreen);
    }

    public void ToggleFullscreen() => SetFullscreen(!IsFullscreen);

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        try
        {
            _window.Dispatcher.BeginInvoke(new Action(() =>
            {
                // Coalesce bursts (a cable pull fires several WM_DISPLAYCHANGE
                // while the GPU/driver finishes teardown) and let the OS
                // settle before touching window geometry — re-applying
                // immediately can deadlock inside Win32/WPF while a display
                // is mid-removal (observed as a full UI freeze on real
                // HDMI hot-unplug, 2026-12-10).
                _displaySettleTimer?.Stop();
                _displaySettleTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(750)
                };
                _displaySettleTimer.Tick += (_, _) =>
                {
                    _displaySettleTimer?.Stop();
                    ReapplyAfterDisplayChange();
                };
                _displaySettleTimer.Start();
            }));
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Output] Display change handling failed: {ex.Message}");
        }
    }

    private void ReapplyAfterDisplayChange()
    {
        try
        {
            var screens = SafeScreens();
            _logger.Info($"[Output] Display settings changed: screens={screens.Length}, requested={RequestedScreen} wall={_wallScreens.Count}");
            // Re-apply the requested target. If it vanished, Apply() falls
            // back to the primary screen and logs the change.
            if (WallActive) SetWall(_wallScreens);
            else Apply(RequestedScreen < 0 ? 0 : RequestedScreen, IsFullscreen);
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Output] Display change re-apply failed: {ex.Message}");
        }
    }

    private Forms.Screen[] SafeScreens()
    {
        try { return Forms.Screen.AllScreens; }
        catch (Exception ex)
        {
            _logger.Warn($"[Output] Screen enumeration failed: {ex.Message}");
            return Array.Empty<Forms.Screen>();
        }
    }

    private void LogCurrent(string mode)
    {
        var screens = SafeScreens();
        _logger.Info($"[Output] {mode} screens={screens.Length} current={_window.Left},{_window.Top} {_window.Width}x{_window.Height} fullscreen={IsFullscreen}");
    }

    public void Shutdown()
    {
        _displaySettleTimer?.Stop();
        if (_subscribed)
        {
            try { SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged; } catch { }
            _subscribed = false;
        }
        _logger.Info("[Output] Shutdown");
    }
}
