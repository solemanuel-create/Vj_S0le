using System;
using System.Collections.Generic;
using Vj_S0le_0.Core;
using Vj_S0le_0.Project;
using Vj_S0le_0.Scenes;

namespace Vj_S0le_0.Scheduler;

/// <summary>
/// Agendador de cenas por relogio de parede (Fase 15 — instalacoes).
/// Itens do projeto disparam 1x por minuto casado: "scene:N" troca de
/// cena (com crossfade normal), "next"/"prev" ciclam. O relogio e' o do
/// sistema, nao o de frames — licao do vj-show: schedule por show-time
/// sobrevive a janela oculta/throttled. Sem hardware novo: a "sensor" da
/// instalacao continua sendo camera/Kinect/tracking.
/// </summary>
public sealed class SchedulerModule : IModule
{
    private readonly ProjectModule _project;
    private readonly SceneModule _scenes;
    private readonly Cinema.CinemaModule? _cinema;
    private readonly ILogger _logger;
    private readonly HashSet<string> _fired = new(StringComparer.Ordinal);
    private DateTimeOffset _lastCheck = DateTimeOffset.MinValue;

    public SchedulerModule(ProjectModule project, SceneModule scenes, ILogger logger,
        Cinema.CinemaModule? cinema = null)
    {
        _project = project;
        _scenes = scenes;
        _cinema = cinema;
        _logger = logger;
    }

    public SchedulerSettings Settings => _project.Current.Scheduler;
    public int FiredCount { get; private set; }
    public string? LastFired { get; private set; }

    public string Name => "Scheduler";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }

    public void Initialize()
    {
        try
        {
            Settings.Items ??= new List<SchedulerItem>();
            Settings.Items.RemoveAll(i => i is null);
            _logger.Info($"[Scheduler] ready enabled={Settings.Enabled} items={Settings.Items.Count}");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[Scheduler] initialize failed", ex);
        }
    }

    public void Update(double deltaTime)
    {
        if (Health == ModuleHealth.Faulted) return;
        var now = DateTimeOffset.Now;
        if ((now - _lastCheck).TotalSeconds < 1.0) return;
        _lastCheck = now;
        if (!Settings.Enabled || Settings.Items.Count == 0) return;

        var minuteKey = now.ToString("yyyyMMddHHmm");
        for (var i = 0; i < Settings.Items.Count; i++)
        {
            var item = Settings.Items[i];
            if (item is null || !IsDue(item, now)) continue;
            var key = $"{i}:{minuteKey}";
            if (!_fired.Add(key)) continue;
            Fire(i, item, now);
        }
        // Housekeeping: forget keys older than today so the set doesn't grow.
        if (_fired.Count > 256)
            _fired.RemoveWhere(k => !k.EndsWith(minuteKey[^8..], StringComparison.Ordinal));
    }

    /// <summary>
    /// Item esta' devendo disparo AGORA: horario bate ao minuto, dia da
    /// semana dentro do bitmask e ainda nao disparou nesta janela.
    /// Funcao pura — testavel sem modulo.
    /// </summary>
    public static bool IsDue(SchedulerItem item, DateTimeOffset now)
    {
        var parts = (item.Time ?? "").Split(':');
        if (parts.Length != 2
            || !int.TryParse(parts[0], out var hh) || !int.TryParse(parts[1], out var mm)
            || hh != now.Hour || mm != now.Minute) return false;
        var bit = 1 << ((int)now.DayOfWeek + 6) % 7; // seg=1..dom=64
        return (item.Days & bit) != 0;
    }

    /// <summary>Proximo disparo do item (para UI futura); null se nunca
    /// (days=0 ja' sanitizado p/ >=1, entao sempre ha' proximo).</summary>
    public static DateTimeOffset? NextFire(SchedulerItem item, DateTimeOffset after)
    {
        var parts = (item.Time ?? "").Split(':');
        if (parts.Length != 2
            || !int.TryParse(parts[0], out var hh) || !int.TryParse(parts[1], out var mm)
            || hh is < 0 or > 23 || mm is < 0 or > 59) return null;
        for (var d = 0; d < 8; d++)
        {
            var day = after.Date.AddDays(d);
            var bit = 1 << (((int)day.DayOfWeek + 6) % 7);
            if ((item.Days & bit) == 0) continue;
            var t = new DateTimeOffset(day.Year, day.Month, day.Day, hh, mm, 0, after.Offset);
            if (t > after) return t;
        }
        return null;
    }

    private void Fire(int index, SchedulerItem item, DateTimeOffset now)
    {
        var label = string.IsNullOrWhiteSpace(item.Label) ? $"#{index}" : item.Label;
        var action = (item.Action ?? "scene").Trim().ToLowerInvariant();

        // Acoes de transporte do cinema (ADR F15): play/pause/stop.
        if (action is "play" or "pause" or "stop")
        {
            if (_cinema == null)
            {
                _logger.Warn($"[Scheduler] '{label}' {now:HH:mm} acao '{action}' sem CinemaModule");
                return;
            }
            switch (action)
            {
                case "play": _cinema.Play(); break;
                case "pause": _cinema.Pause(); break;
                case "stop": _cinema.Stop(); break;
            }
            FiredCount++;
            LastFired = $"{label} {now:HH:mm} -> cinema.{action}";
            _logger.Info($"[Scheduler] FIRE '{label}' {now:yyyy-MM-dd HH:mm} action={action} -> cinema ok");
            return;
        }

        var count = _scenes.SceneCount;
        int? target = action switch
        {
            "next" when count > 0 => (_scenes.ActiveSceneIndex + 1) % count,
            "prev" when count > 0 => (_scenes.ActiveSceneIndex - 1 + count) % count,
            "scene" when item.Scene >= 0 && item.Scene < count => item.Scene,
            "scene" when count > 0 => (_scenes.ActiveSceneIndex + 1) % count,
            _ => null
        };
        if (target is null)
        {
            _logger.Warn($"[Scheduler] '{label}' {now:HH:mm} acao '{action}' sem alvo valido (scenes={count})");
            return;
        }
        var ok = _scenes.SwitchTo(target.Value);
        FiredCount++;
        LastFired = $"{label} {now:HH:mm} -> scene {target.Value} ({(ok ? "ok" : "fail")})";
        _logger.Info($"[Scheduler] FIRE '{label}' {now:yyyy-MM-dd HH:mm} action={action} -> scene {target.Value} {(ok ? "ok" : "FAILED")}");
    }

    public void Render() { }
    public void Shutdown() { }
}
