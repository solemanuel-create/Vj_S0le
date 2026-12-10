using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace Vj_S0le_0.Install;

/// <summary>
/// Watchdog de instalacao (Fase 15): segunda instancia headless do mesmo
/// exe (`--watchdog`). Lanca o target, vigia o heartbeat.json e reinicia
/// com backoff exponencial quando o show trava ou morre — padrao dos
/// referentes (Dougu Watchdog / Stalker / Exaplay Auto-Heal).
///
/// Dois sinais de falha: heartbeat velho demais (processo congelado ou
/// morto) e frame counter parado com processo vivo (UI thread travada —
/// o freeze do soak de 2026-12-10 seria pego aqui em ~15s).
///
/// Args:
///   --watchdog                    ativa o modo watchdog (headless)
///   --target-exe &lt;path&gt;          exe a monitorar/reiniciar
///   --target-args &lt;args&gt;         argumentos do target (string unica)
///   --data-dir &lt;dir&gt;             dir do heartbeat/stop/log (default: exe dir)
///   --stall &lt;sec&gt;                timeout sem progresso (default 15)
///   --backoff-max &lt;sec&gt;          teto do backoff (default 300)
/// Parada: criar &lt;data-dir&gt;/watchdog.stop — mata o target e sai.
/// </summary>
public static class WatchdogRunner
{
    public static int Run(string[] args)
    {
        var exe = GetArg(args, "--target-exe");
        var targetArgs = GetArg(args, "--target-args") ?? "";
        var dataDir = GetArg(args, "--data-dir");
        if (string.IsNullOrWhiteSpace(dataDir))
        {
            var di = Array.FindIndex(args, a => a.Equals("--data-dir", StringComparison.OrdinalIgnoreCase));
            dataDir = AppContext.BaseDirectory;
        }
        if (string.IsNullOrWhiteSpace(exe))
        {
            Log(dataDir, "watchdog: --target-exe ausente, nada a monitorar");
            return 2;
        }
        if (!File.Exists(exe))
        {
            Log(dataDir, $"watchdog: target nao existe: {exe}");
            return 2;
        }

        var stallSec = Math.Max(5, GetInt(args, "--stall", 15));
        var backoffMax = Math.Max(30, GetInt(args, "--backoff-max", 300));
        var hbPath = Heartbeat.DefaultPath(dataDir);
        var logPath = Path.Combine(dataDir, "logs", "watchdog.log");

        Log(dataDir, $"watchdog start: target='{exe}' args='{targetArgs}' hb={hbPath} stall={stallSec}s");

        var backoff = 30.0;
        var failures = 0;
        while (true)
        {
            if (Heartbeat.StopRequested(dataDir))
            {
                Log(dataDir, "watchdog.stop encontrado — saida");
                return 0;
            }

            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = targetArgs,
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(exe) ?? dataDir
            };
            Process? proc;
            try { proc = Process.Start(psi); }
            catch (Exception ex)
            {
                Log(dataDir, $"watchdog: launch falhou: {ex.Message} — retry em {backoff:F0}s");
                if (!SleepOrStop(dataDir, backoff)) return 0;
                backoff = Math.Min(backoff * 2, backoffMax);
                continue;
            }
            Log(dataDir, $"watchdog: target pid={proc?.Id} iniciado");

            var runStart = DateTimeOffset.UtcNow;
            var lastFrames = -1L;
            var lastProgress = DateTimeOffset.UtcNow;
            var killed = false;

            while (proc != null && !proc.HasExited)
            {
                Thread.Sleep(2000);
                if (Heartbeat.StopRequested(dataDir))
                {
                    try { proc.Kill(true); } catch { }
                    Log(dataDir, "watchdog.stop — target morto, watchdog sai");
                    return 0;
                }

                var (hbTs, frames, hbPid) = ReadHeartbeat(hbPath);
                var now = DateTimeOffset.UtcNow;
                var stalled = false;
                // So' vale heartbeat do processo atual: apos um restart o
                // arquivo ainda tem pid/ts do target anterior — sem esse
                // filtro o watchdog matava a instancia nova no boot
                // (falso stall com hb_age alto e frames velhos).
                var hbCurrent = hbPid == proc.Id;
                if (hbCurrent && hbTs > 0)
                {
                    var age = (now.ToUnixTimeMilliseconds() - hbTs) / 1000.0;
                    if (age > stallSec) stalled = true;
                }
                // Heartbeat pode nem ter comecado (boot lento) — so' frames
                // parados contam depois que o arquivo existe uma vez.
                if (!stalled && hbCurrent && frames >= 0)
                {
                    if (frames != lastFrames) { lastFrames = frames; lastProgress = now; }
                    else if ((now - lastProgress).TotalSeconds > stallSec) stalled = true;
                }
                if (stalled)
                {
                    Log(dataDir, $"watchdog: STALL detectado (hb_age={(hbTs > 0 ? (now.ToUnixTimeMilliseconds() - hbTs) / 1000.0 : -1):F0}s frames={frames} pid={hbPid}) — matando pid={proc.Id}");
                    try { proc.Kill(true); } catch { }
                    killed = true;
                    break;
                }
            }

            int? code = null;
            try { code = proc?.ExitCode; } catch { }
            var uptime = (DateTimeOffset.UtcNow - runStart).TotalSeconds;
            if (!killed)
                Log(dataDir, $"watchdog: target saiu code={code} uptime={uptime:F0}s");

            if (uptime > 300) { backoff = 30; failures = 0; }
            else failures++;

            if (!SleepOrStop(dataDir, backoff)) return 0;
            backoff = Math.Min(backoff * 2, backoffMax);
        }
    }

    private static (long ts, long frames, int pid) ReadHeartbeat(string path)
    {
        try
        {
            if (!File.Exists(path)) return (0, -1, 0);
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            var ts = root.TryGetProperty("ts", out var t) ? t.GetInt64() : 0;
            var frames = root.TryGetProperty("frames", out var f) ? f.GetInt64() : -1;
            var pid = root.TryGetProperty("pid", out var p) ? p.GetInt32() : 0;
            return (ts, frames, pid);
        }
        catch { return (0, -1, 0); }
    }

    private static bool SleepOrStop(string dataDir, double seconds)
    {
        var until = DateTimeOffset.UtcNow.AddSeconds(seconds);
        while (DateTimeOffset.UtcNow < until)
        {
            if (Heartbeat.StopRequested(dataDir)) return false;
            Thread.Sleep(500);
        }
        return true;
    }

    private static void Log(string dataDir, string msg)
    {
        try
        {
            var dir = Path.Combine(dataDir, "logs");
            Directory.CreateDirectory(dir);
            var line = $"{DateTimeOffset.Now:yyyy-MM-ddTHH:mm:ss.fffzzz} [WATCHDOG] {msg}";
            File.AppendAllText(Path.Combine(dir, "watchdog.log"), line + Environment.NewLine, Encoding.UTF8);
        }
        catch { }
    }

    private static string? GetArg(string[] args, string name)
    {
        for (var i = 0; i < args.Length - 1; i++)
            if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        return null;
    }

    private static int GetInt(string[] args, string name, int fallback)
    {
        var v = GetArg(args, name);
        return int.TryParse(v, out var n) ? n : fallback;
    }
}
