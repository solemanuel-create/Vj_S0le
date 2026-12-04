using System;
using System.Windows;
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
    private readonly Window _window;
    private readonly ILogger _logger;
    private readonly Action<bool>? _setChromeVisible;
    private readonly object _gate = new();
    private bool _subscribed;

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
        RequestedScreen = screenIndex;
        IsFullscreen = fullscreen;

        var screens = SafeScreens();
        if (screens.Length == 0)
        {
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
            _window.WindowStartupLocation = WindowStartupLocation.Manual;
            _window.WindowState = WindowState.Normal;

            if (fullscreen)
            {
                _window.WindowStyle = WindowStyle.None;
                _window.ResizeMode = ResizeMode.NoResize;
                _window.Left = area.Left;
                _window.Top = area.Top;
                _window.Width = area.Width;
                _window.Height = area.Height;
            }
            else
            {
                _window.WindowStyle = WindowStyle.SingleBorderWindow;
                _window.ResizeMode = ResizeMode.CanResize;
                _window.Left = area.Left;
                _window.Top = area.Top;
                _window.Width = Math.Max(_window.MinWidth, area.Width * 0.9);
                _window.Height = Math.Max(_window.MinHeight, area.Height * 0.9);
                _window.WindowState = WindowState.Normal;
            }

            CurrentScreen = screen.DeviceName;
            CurrentBounds = area.ToString();
            _setChromeVisible?.Invoke(!fullscreen);
            _logger.Info($"[Output] {(fullscreen ? "fullscreen" : "preview")} screen={index} device={screen.DeviceName} bounds={area}");
            Health = ModuleHealth.Healthy;
            LastError = null;
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[Output] Apply screen failed", ex);
        }
    }

    public void SetFullscreen(bool fullscreen)
    {
        Apply(RequestedScreen < 0 ? 0 : RequestedScreen, fullscreen);
    }

    public void ToggleFullscreen() => SetFullscreen(!IsFullscreen);

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        try
        {
            _window.Dispatcher.BeginInvoke(new Action(() =>
            {
                var screens = SafeScreens();
                _logger.Info($"[Output] Display settings changed: screens={screens.Length}, requested={RequestedScreen}");
                // Re-apply the requested target. If it vanished, Apply() falls
                // back to the primary screen and logs the change.
                Apply(RequestedScreen < 0 ? 0 : RequestedScreen, IsFullscreen);
            }));
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Output] Display change handling failed: {ex.Message}");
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
        if (_subscribed)
        {
            try { SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged; } catch { }
            _subscribed = false;
        }
        _logger.Info("[Output] Shutdown");
    }
}
