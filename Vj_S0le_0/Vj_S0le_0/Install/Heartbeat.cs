using System;
using System.IO;
using System.Text;

namespace Vj_S0le_0.Install;

/// <summary>
/// Heartbeat do app para o watchdog externo (Fase 15): grava
/// &lt;dataDir&gt;/heartbeat.json ~1x/segundo com pid, timestamp, frame
/// counter, fps e saude. O watchdog detecta dois modos de falha:
/// processo morto (arquivo esfria) e processo vivo mas congelado
/// (frames param de avancar). Arquivo &gt; socket: zero firewall,
/// inspecionavel e sobrevive a restart do watchdog.
/// </summary>
public static class Heartbeat
{
    public const string FileName = "heartbeat.json";
    public const string StopFileName = "watchdog.stop";

    private static string? _path;
    private static DateTimeOffset _lastWrite = DateTimeOffset.MinValue;

    /// <summary>Caminho padrao: mesmo DataDir do app (exe dir ou --data-dir).</summary>
    public static string DefaultPath(string dataDir)
        => Path.Combine(dataDir, FileName);

    /// <summary>
    /// Chamar todo frame e barato: so' grava no maximo 1x/segundo.
    /// Falhas de IO sao ignoradas (heartbeat nunca pode derrubar o show).
    /// </summary>
    public static void Tick(string dataDir, long frames, double fps, string health, int scene)
    {
        var now = DateTimeOffset.UtcNow;
        if ((now - _lastWrite).TotalSeconds < 0.9) return;
        _lastWrite = now;
        try
        {
            _path ??= DefaultPath(dataDir);
            var tmp = _path + ".tmp";
            var json = "{\"pid\":" + Environment.ProcessId
                + ",\"ts\":" + now.ToUnixTimeMilliseconds()
                + ",\"frames\":" + frames
                + ",\"fps\":" + fps.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
                + ",\"health\":\"" + (health ?? "") + "\""
                + ",\"scene\":" + scene
                + ",\"v\":\"" + (typeof(Heartbeat).Assembly.GetName().Version?.ToString() ?? "") + "\"}";
            File.WriteAllText(tmp, json, Encoding.UTF8);
            File.Move(tmp, _path, true);
        }
        catch { }
    }

    public static bool StopRequested(string dataDir)
    {
        try { return File.Exists(Path.Combine(dataDir, StopFileName)); }
        catch { return false; }
    }
}
