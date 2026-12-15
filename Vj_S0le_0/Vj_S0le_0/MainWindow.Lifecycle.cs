using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Vj_S0le_0.Project;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 18 — lifecycle/smoke tail: snapshot de projeto para smokes,
/// settle de display settings, Window_Closed. Zero mudanca de logica
/// (partial class). Ultimo bloco extraido do fim de MainWindow.xaml.cs.
/// </summary>
public partial class MainWindow
{
    private void CaptureSmokeProjectSnapshot()
    {
        if (_project == null || _smokeProjectRoundtrip || _smokeAutosave) return;
        var ephemeral = _smokeSeconds > 0 || _simulateFailureAt >= 0 || _freezeAtSeconds > 0 || _soakSwitchSeconds > 0 ||
            _smokeCinema || _smokeGenerative || _smokeVideoArt || _smokeShader || _smokeAudio ||
            _smokePiano || _smokeMidi || _smokeRecord || _smokeMedia || _smokeWebcam ||
            _smokeVideo || _smokeOutput || _smokeLatency || _smokeScenes || _smokeMapping ||
            _smokeWall || _smokeTracking || _smokeKinect || _smokeKinectSource ||
            _pianoArg || _audioArg || _shaderArg != null || _generativeArg || _cinemaArg ||
            _uvRemapArg || _wallRequested;
        if (!ephemeral) return;
        try
        {
            var path = _project.ProjectPath;
            _smokeProjectSnapshotPath = path;
            _smokeProjectSnapshot = File.Exists(path) ? File.ReadAllBytes(path) : null;
            _logger?.Info($"[SMOKE] project snapshot armed ({_smokeProjectSnapshot?.Length ?? 0} bytes)");
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[SMOKE] project snapshot failed: {ex.Message}");
        }
    }

    private void RestoreSmokeProjectSnapshot()
    {
        if (_smokeProjectSnapshotPath == null) return;
        try
        {
            if (_smokeProjectSnapshot == null)
            {
                if (File.Exists(_smokeProjectSnapshotPath)) File.Delete(_smokeProjectSnapshotPath);
            }
            else
            {
                File.WriteAllBytes(_smokeProjectSnapshotPath, _smokeProjectSnapshot);
            }
            _logger?.Info("[SMOKE] project file restored to pre-run snapshot");
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[SMOKE] project snapshot restore failed: {ex.Message}");
        }
    }

    private DispatcherTimer? _displaySettleTimer;

    private void OnSystemDisplaySettingsChanged(object? sender, EventArgs e)
    {
        // Coalesce bursts and let the OS settle before touching windows —
        // same rationale as OutputModule's settle timer (real HDMI
        // hot-unplug froze the UI when geometry was touched mid-teardown).
        _displaySettleTimer?.Stop();
        _displaySettleTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(750) };
        _displaySettleTimer.Tick += (_, _) =>
        {
            _displaySettleTimer?.Stop();
            OnDisplayTopologyChanged();
        };
        _displaySettleTimer.Start();
    }

    private void Window_Closed(object sender, EventArgs e)
    {
        try
        {
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnSystemDisplaySettingsChanged;
            _displaySettleTimer?.Stop();
            StopRenderLoop();
            // The program-out window cancels external closes by design —
            // close it through the owner path before the app tears down.
            _programOutWindow?.CloseFromOwner();
            _programOutWindow = null;
            _smokeTimer.Stop();
            _recorder?.Stop();
            _ndiSender?.Dispose();
            if (_fpsSamples > 0) LogSmokeSummary();
            _modules?.ShutdownAll();
            _logger?.Info("=== shutdown clean ===");
        }
        finally
        {
            RestoreSmokeProjectSnapshot();
            _logger?.Dispose();
            _logger = null;
        }
    }
}
