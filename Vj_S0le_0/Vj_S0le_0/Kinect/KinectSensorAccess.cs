using System.Collections.Generic;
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
    internal readonly struct Joint
    {
        public readonly int Id;
        public readonly float X;
        public readonly float Y;
        public readonly float Z;
        public Joint(int id, float x, float y, float z) { Id = id; X = x; Y = y; Z = z; }
    }

    private readonly ILogger _logger;
    private Process? _process;
    private Thread? _reader;
    private volatile bool _stop;
    private DateTimeOffset _lastLineAt = DateTimeOffset.MinValue;
    private readonly object _gate = new();
    private Joint[] _jointsSnapshot = Array.Empty<Joint>();
    private long _trackedFrame;

    public KinectSensorAccess(ILogger logger) => _logger = logger;

    public bool Ready { get; private set; }
    public string? Error { get; private set; }
    public long Frames { get; private set; }
    public int Bodies { get; private set; }
    public int Joints { get; private set; }
    public double SecondsSinceLine => _lastLineAt == DateTimeOffset.MinValue
        ? -1 : (DateTimeOffset.UtcNow - _lastLineAt).TotalSeconds;

    /// <summary>Latest tracked skeleton joints (SDK v1 ids). Empty when no body is tracked.</summary>
    internal (Joint[] joints, long frame) GetJointsSnapshot()
    {
        lock (_gate)
        {
            if (_jointsSnapshot.Length == 0) return (Array.Empty<Joint>(), _trackedFrame);
            var copy = new Joint[_jointsSnapshot.Length];
            Array.Copy(_jointsSnapshot, copy, copy.Length);
            return (copy, _trackedFrame);
        }
    }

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

    /// <summary>Bridge parou de emitir linhas (heartbeat é a cada ~3s).
    /// >10s sem linha = processo zumbi (vivo mas surdo) — tratado como morto
    /// para o retry do KinectModule conseguir respawnar após replug.</summary>
    public bool IsStale => SecondsSinceLine > 10;

    /// <summary>Processo do bridge vivo (usado pelo backoff do KinectModule:
    /// spawn que morre em <3s sem ficar Ready = hardware ausente).</summary>
    public bool ProcessRunning => _process is { HasExited: false };

    /// <summary>Starts the bridge. Returns null on success, or why it could not start.</summary>
    public string? Start()
    {
        // Replug/unplug mata o bridge por fora: _process fica pendurado e o
        // return impedia qualquer respawn (o retry do KinectModule chamava
        // Start() a cada 5s e ela saía no primeiro if). Processo morto OU
        // zumbi (sem saída >10s) é derrubado e respawnado aqui.
        var wasStale = IsStale;
        if (_process is { HasExited: false } && !wasStale) return null;
        if (_process != null)
        {
            try { if (!_process.HasExited) _process.Kill(entireProcessTree: true); } catch { }
            try { _process.Dispose(); } catch { }
            _process = null;
            if (wasStale) _logger.Warn("[Kinect] bridge zumbi (sem saída >10s) — reiniciando");
        }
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
            // Respawn zera o estado: sem isto, joints/frames do processo
            // morto continuavam alimentando o snapshot até a 1ª linha nova.
            Ready = false;
            _lastLineAt = DateTimeOffset.MinValue;
            lock (_gate) { _jointsSnapshot = Array.Empty<Joint>(); _trackedFrame = 0; }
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
        // Poll instead of WaitForExit: the watchdog only matters while THIS
        // generation is current — on respawn/Stop _process changes and the
        // thread exits, so bridge retries cannot pile up permanent threads
        // (measured: ~24 leaked watchdogs after a few hours of kinect:* retry).
        var watchdog = new Thread(() =>
        {
            try
            {
                while (!_appProcess.HasExited && ReferenceEquals(_process, p))
                    Thread.Sleep(250);
                if (_appProcess.HasExited && p is { HasExited: false })
                    p.Kill(entireProcessTree: true);
            }
            catch { }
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
            if (root.TryGetProperty("ready", out var ready) &&
                ready.ValueKind == JsonValueKind.True)
            {
                Ready = true;
                Error = null;
                // O bridge emite {"ready":true,"heartbeat":true,...} a cada 3s —
                // não é uma reconexão. Logar como "sensor online" enchia a
                // sessão de falsos positivos; heartbeat vai para DEBUG com
                // os contadores de frames que ele carrega.
                if (root.TryGetProperty("heartbeat", out var hb) &&
                    hb.ValueKind == JsonValueKind.True)
                {
                    var fr = root.TryGetProperty("frames", out var f) && f.ValueKind == JsonValueKind.Number
                        ? f.GetInt64() : Frames;
                    var sn = root.TryGetProperty("seen", out var s) && s.ValueKind == JsonValueKind.Number
                        ? s.GetInt64() : 0;
                    _logger.Debug($"[Kinect] heartbeat frames={fr} seen={sn}");
                }
                else
                {
                    _logger.Info("[Kinect] sensor online");
                }
                return;
            }
            if (root.TryGetProperty("joints", out var joints) && joints.ValueKind == JsonValueKind.Array)
            {
                var arr = joints;
                var list = new List<Joint>(arr.GetArrayLength());
                foreach (var item in arr.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Array) continue;
                    // [id, x, y, z]
                    int id = 0; float x = 0, y = 0, z = 0; int idx = 0;
                    foreach (var v in item.EnumerateArray())
                    {
                        if (idx == 0) id = v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
                        else if (idx == 1) x = v.ValueKind == JsonValueKind.Number ? (float)v.GetDouble() : 0;
                        else if (idx == 2) y = v.ValueKind == JsonValueKind.Number ? (float)v.GetDouble() : 0;
                        else if (idx == 3) z = v.ValueKind == JsonValueKind.Number ? (float)v.GetDouble() : 0;
                        idx++;
                    }
                    if (idx >= 4) list.Add(new Joint(id, x, y, z));
                }
                var frame = root.TryGetProperty("frame", out var fr) && fr.ValueKind == JsonValueKind.Number
                    ? fr.GetInt64() : Frames + 1;
                lock (_gate)
                {
                    _jointsSnapshot = list.ToArray();
                    _trackedFrame = frame;
                }
                Frames++;
                Bodies = 1;
                Joints = list.Count;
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
        // Joints velhos não podem sobreviver ao Stop: com o bridge suspenso
        // (stream visual kinect:* ou câmera disputando USB) o TrackingModule
        // via o mesmo _trackedFrame e congelava presença/centro na última
        // pose — o correto é voltar a neutro até o skeleton voltar.
        lock (_gate) { _jointsSnapshot = Array.Empty<Joint>(); _trackedFrame = 0; }
    }

    public void Dispose() => Stop();
}