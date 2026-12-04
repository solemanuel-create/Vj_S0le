using System;
using System.Linq;
using Vj_S0le_0.Core;
using Vj_S0le_0.Generative;
using Vj_S0le_0.Project;
using Vj_S0le_0.Scenes;

namespace Vj_S0le_0.Cinema;

/// <summary>
/// Live cinema transport: a playhead over a persisted cue list. Each cue fires
/// once when the playhead crosses its time — scene switches, layer opacity and
/// generative mode changes ride the same clock, so image and sound stay on the
/// same beat (the Circle-000 "one envelope" idea, applied to cues).
/// </summary>
public sealed class CinemaModule : IModule
{
    private readonly ProjectModule _project;
    private readonly SceneModule? _scenes;
    private readonly GenerativeModule? _generative;
    private readonly ILogger _logger;

    public CinemaModule(ProjectModule project, SceneModule? scenes,
        GenerativeModule? generative, ILogger logger)
    {
        _project = project;
        _scenes = scenes;
        _generative = generative;
        _logger = logger;
    }

    public CinemaSettings Settings => _project.Current.Cinema;
    public double Position => Settings.Position;
    public bool Playing => Settings.Enabled && Settings.Playing;
    public double Duration => Settings.Cues.Count == 0 ? 0.0 : Settings.Cues.Max(c => c.Time) + 0.5;
    public int FiredCount { get; private set; }
    public string? LastFired { get; private set; }

    /// <summary>Effective fire time: cue.Time minus its lookahead lead.</summary>
    public static double FireTime(CinemaCueData cue) => Math.Max(0, cue.Time - cue.Lead);

    /// <summary>Seconds per beat when the timeline runs on BPM, else null.</summary>
    public double? BeatSeconds => Settings.Bpm > 0 ? 60.0 / Settings.Bpm : null;

    public void Initialize()
    {
        try
        {
            Settings.Cues = Settings.Cues
                .Where(c => !string.IsNullOrWhiteSpace(c.Action))
                .OrderBy(c => c.Time)
                .ToList();
            if (Settings.Position < 0) Settings.Position = 0;
            _logger.Info($"[Cinema] ready cues={Settings.Cues.Count} pos={Settings.Position:F1}s enabled={Settings.Enabled} playing={Settings.Playing}");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[Cinema] initialize failed", ex);
        }
    }

    public void Update(double deltaTime)
    {
        if (!Playing || deltaTime <= 0) return;
        var prev = Settings.Position;
        var next = prev + deltaTime;
        var duration = Duration;

        if (duration > 0 && next >= duration)
        {
            if (Settings.Loop)
            {
                FireCuesIn(prev, duration);
                FireCuesIn(0, next - duration);
                Settings.Position = next - duration;
            }
            else
            {
                FireCuesIn(prev, duration);
                Settings.Position = duration;
                Settings.Playing = false;
                _project.MarkDirty("cinema-end");
                _logger.Info("[Cinema] end of timeline");
            }
        }
        else
        {
            FireCuesIn(prev, next);
            Settings.Position = next;
        }
    }

    public void Render() { }

    public void Shutdown()
    {
        _project.MarkDirty("cinema-shutdown");
        _logger.Info($"[Cinema] shutdown pos={Settings.Position:F1}s fired={FiredCount}");
    }

    public void Play()
    {
        Settings.Enabled = true;
        Settings.Playing = true;
        _project.MarkDirty("cinema-play");
        _logger.Info($"[Cinema] play pos={Settings.Position:F1}s");
    }

    public void Pause()
    {
        if (!Settings.Playing) return;
        Settings.Playing = false;
        _project.MarkDirty("cinema-pause");
        _logger.Info($"[Cinema] pause pos={Settings.Position:F1}s");
    }

    public void Stop()
    {
        Settings.Playing = false;
        Settings.Position = 0;
        _project.MarkDirty("cinema-stop");
        _logger.Info("[Cinema] stop");
    }

    public void TogglePlay()
    {
        if (Playing) Pause();
        else Play();
    }

    public void Seek(double seconds)
    {
        Settings.Position = Math.Max(0, seconds);
        _project.MarkDirty("cinema-seek");
    }

    public CinemaCueData AddCue(double time, string action, string target, double? value = null)
    {
        var cue = new CinemaCueData
        {
            Time = Math.Max(0, time),
            Action = action?.Trim().ToLowerInvariant() ?? "scene.switch",
            Target = target ?? "0",
            Value = value
        };
        Settings.Cues.Add(cue);
        Settings.Cues = Settings.Cues.OrderBy(c => c.Time).ToList();
        _project.MarkDirty("cinema-cue-add");
        return cue;
    }

    public bool RemoveCue(string id)
    {
        var removed = Settings.Cues.RemoveAll(c => c.Id == id) > 0;
        if (removed) _project.MarkDirty("cinema-cue-remove");
        return removed;
    }

    public CinemaCueData? NextCue()
        => Settings.Cues.FirstOrDefault(c => FireTime(c) > Settings.Position);

    /// <summary>
    /// Manual GO (VJ-Link/CueSync style): fires the next pending cue right now,
    /// whatever the playhead says. Returns the fired cue or null.
    /// </summary>
    public CinemaCueData? FireNextCue()
    {
        var cue = NextCue();
        if (cue == null) return null;
        FireCue(cue);
        return cue;
    }

    /// <summary>Schedule a cue by beat number when the timeline runs on BPM.</summary>
    public CinemaCueData AddCueAtBeat(double beat, string action, string target, double? value = null)
    {
        var beatSec = BeatSeconds ?? 0.5;
        return AddCue(beat * beatSec, action, target, value);
    }

    private void FireCuesIn(double from, double to)
    {
        if (to <= from) return;
        foreach (var cue in Settings.Cues)
        {
            var fire = FireTime(cue);
            if (fire <= from || fire > to) continue;
            FireCue(cue);
        }
    }

    private void FireCue(CinemaCueData cue)
    {
        var ok = cue.Action switch
        {
            "scene.switch" => int.TryParse(cue.Target, out var idx) && (_scenes?.SwitchTo(idx) ?? false),
            "layer.opacity" => int.TryParse(cue.Target, out var layer)
                && cue.Value.HasValue
                && (_scenes?.SetLayerOpacity(layer, Math.Clamp(cue.Value.Value, 0, 1)) ?? false),
            "generative.mode" => cue.Target.Equals("off", StringComparison.OrdinalIgnoreCase)
                ? GenerativeOff()
                : (_generative?.SelectMode(cue.Target) ?? false),
            _ => false
        };

        FiredCount++;
        LastFired = $"{cue.Action}:{cue.Target}@{cue.Time:F1}s={(ok ? "ok" : "skip")}";
        _logger.Info($"[Cinema] cue {LastFired}");
    }

    private bool GenerativeOff()
    {
        if (_generative == null) return false;
        _generative.SetEnabled(false);
        return true;
    }

    public string Name => "Cinema";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }
}
