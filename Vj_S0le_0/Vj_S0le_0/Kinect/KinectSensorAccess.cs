using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Vj_S0le_0.Core;

namespace Vj_S0le_0.Kinect;

/// <summary>
/// Driver for the native KinectBridge process.
///
/// Microsoft.Kinect.dll (SDK v1.8) cannot be driven from .NET 9: it throws
/// TypeLoadException for System.Diagnostics.Eventing.EventDescriptor. The same
/// NuiApi works inside a native process (proved by Circle-000 on this sensor),
/// so the SDK lives in KinectBridge.exe and talks to us through stdout.
///
/// A child process also isolates the app from an SDK that can abort() on its own
/// (measured: 0xC0000409). Kinect dies, the show does not.
/// </summary>
internal sealed class KinectSensorAccess : IDisposable
{
    private readonly ILogger _logger;
    private Process? _process;
    private Thread? _reader;
    private volatile bool _stop;
    private DateTimeOffset _lastLineAt = DateTimeOffset.MinValue;

    public KinectSensorAccess(ILogger logger) => _logger = logger;

    public bool Ready { get; private set; }
    public string? Error { get; private set; }
    public long Frames { get; private set; }
    public int Bodies { get; private set; }
    public int Joints { get; private set; }
    public double SecondsSinceLine => _lastLineAt == DateTimeOffset.MinValue
        ? -1 : (DateTimeOffset.UtcNow - _lastLineAt).TotalSeconds;

    /// <summary>Locates KinectBridge.exe next to the app binary.</summary>
    private static string? BridgePath()
    {
        var dir = AppContext.BaseDirectory;
        foreach (var candidate in new[] { "KinectBridge.exe", Path.Combine("KinectBridge", "KinectBridge.exe") })
        {
            var full = Path.Combine(dir, candidate);
            if (File.Exists(full)) return full;
        }
        return null;
    }

    /// <summary>Starts the bridge. Returns null on success, or why it could not start.</summary>
    public string? Start()
    {
        if (_process != null) return null;
        var exe = BridgePath();
        if (exe == null) return "no-bridge: KinectBridge.exe ao lado do app";

        try
        {
            var psi = new ProcessStartInfo(exe)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            _process = Process.Start(psi);
            if (_process == null) return "bridge: Process.Start devolveu null";

            _stop = false;
            _reader = new Thread(ReadLoop) { IsBackground = true, Name = "KinectBridgeReader" };
            _reader.Start();
            _logger.Info("[Kinect] bridge started (native, SDK v1.8)");
            return null;
        }
        catch (Exception ex)
        {
            _process = null;
            return ex.GetType().Name + ": " + ex.Message;
        }
    }

    /// <summary>
    /// Reads one JSON line per skeleton frame. Runs on its own thread: a blocking
    /// read on the UI thread would freeze the render.
    /// </summary>
    private void ReadLoop()
    {
        var p = _process;
        if (p == null) return;

        // If this app dies without Shutdown (killed from Task Manager, a debugger
        // stop, a crash), the child is orphaned and stays parked forever inside
        // NuiSkeletonGetNextFrame holding the sensor, so the next launch cannot
        // open it. Measured: four orphans survived their parent on this host.
        // A watchdog thread is the only thing that still runs in that case.
        var watchdog = new Thread(() =>
        {
            try { _appProcess.WaitForExit(); } catch { }
            try { if (p is { HasExited: false }) p.Kill(entireProcessTree: true); } catch { }
        })
        { IsBackground = true, Name = "KinectBridgeWatchdog" };
        watchdog.Start();

        try
        {
            string? line;
            while (!_stop && (line = p.StandardOutput.ReadLine()) != null)
            {
                if (line.Length == 0) continue;
                _lastLineAt = DateTimeOffset.UtcNow;
                Parse(line);
            }
        }
        catch (Exception ex)
        {
            Error = ex.GetType().Name + ": " + ex.Message;
        }
    }

    private static readonly Process _appProcess = Process.GetCurrentProcess();

    private void Parse(string line)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;

            if (root.TryGetProperty("error", out var err))
            {
                Error = err.GetString();
                Ready = false;
                _logger.Warn("[Kinect] bridge: " + Error);
                return;
            }
            if (root.TryGetProperty("ready", out _))
            {
                Ready = true;
                Error = null;
                _logger.Info("[Kinect] sensor online");
                return;
            }
            if (root.TryGetProperty("joints", out var joints))
            {
                Frames++;
                Bodies = 1;
                Joints = joints.GetArrayLength();
            }
        }
        catch (JsonException)
        {
            // Partial or non-JSON output is not worth crashing a show over.
        }
    }

    public void Stop()
    {
        _stop = true;
        try { if (_process is { HasExited: false }) _process.Kill(entireProcessTree: true); } catch { }
        _process?.Dispose();
        _process = null;
        Ready = false;
    }

    public void Dispose() => Stop();
}