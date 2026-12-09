using System;
using System.Collections.Generic;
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
    private readonly Queue<double> _clockPulseTimes = new();
    private DateTimeOffset _lastClockPulse = DateTimeOffset.MinValue;
    private DateTimeOffset _lastMtcAt = DateTimeOffset.MinValue;
    private DateTimeOffset _lastLtcAt = DateTimeOffset.MinValue;
    public double LastMtcSeconds { get; private set; } = -1;
    public double LastLtcSeconds { get; private set; } = -1;
    public string LastLtcText { get; private set; } = "";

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
        // Clock sync owns the playhead while pulses arrive; if the sequencer
        // stops, fall back to the internal clock after a short grace period.
        if (Settings.ClockSync
            && (DateTimeOffset.UtcNow - _lastClockPulse).TotalMilliseconds < 500)
            return;
        // LTC owns it the same way while frames keep arriving (~24-30/s).
        if (Settings.LtcSync
            && (DateTimeOffset.UtcNow - _lastLtcAt).TotalMilliseconds < 500)
            return;
        Advance(deltaTime * Math.Clamp(Settings.Speed <= 0 ? 1.0 : Settings.Speed, 0.25, 4.0));
    }

    private void Advance(double dt)
    {
        var prev = Settings.Position;
        var next = prev + dt;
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
                // Auto-next (QLab Playlist / Resolume Autopilot semantics):
                // end of timeline with an active setlist loads the next song
                // and keeps the transport running instead of stopping.
                if (Settings.AutoNext
                    && !string.IsNullOrWhiteSpace(Settings.ActiveSetlist)
                    && Settings.Setlists.Count > 0
                    && StepSetlist(1) != null)
                {
                    _logger.Info($"[Cinema] auto-next -> '{Settings.ActiveSetlist}' pos=0s");
                    return;
                }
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

    public CinemaCueData? FindCue(string id)
        => Settings.Cues.Find(c => c.Id == id);

    /// <summary>Re-sort after a live drag mutated cue times; marks the project dirty once.</summary>
    public void ResortCues()
    {
        Settings.Cues = Settings.Cues.OrderBy(c => c.Time).ToList();
        _project.MarkDirty("cinema-cue-move");
    }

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

    /// <summary>
    /// External timecode: one MIDI Clock pulse (24 per quarter note). The
    /// playhead advances by the measured average pulse interval, so any tempo
    /// the DJ's sequencer runs is followed without a BPM setting.
    /// </summary>
    public void OnMidiClock()
    {
        var now = DateTimeOffset.UtcNow;
        _lastClockPulse = now;
        if (!Settings.ClockSync || !Playing) return;
        // MTC is absolute timecode; when active it owns the playhead.
        if (Settings.MtcSync && (now - _lastMtcAt).TotalSeconds < 2.0) return;

        _clockPulseTimes.Enqueue(now.TimeOfDay.TotalSeconds);
        while (_clockPulseTimes.Count > 48) _clockPulseTimes.Dequeue();
        if (_clockPulseTimes.Count < 4) return;

        var times = _clockPulseTimes.ToArray();
        var intervals = new List<double>(times.Length - 1);
        for (var i = 1; i < times.Length; i++)
        {
            var d = times[i] - times[i - 1];
            if (d > 0 && d < 1.0) intervals.Add(d); // ignore wrap/dupes
        }
        if (intervals.Count == 0) return;
        var avg = intervals.Average();
        // Sanity clamp: MIDI clock runs 30..300 BPM -> pulse 2.5..25ms.
        avg = Math.Clamp(avg, 0.002, 0.05);
        Advance(avg);
    }

    /// <summary>Absolute MTC position (seconds). When mtcSync is armed, snaps playhead.</summary>
    public void OnMtc(double seconds)
    {
        _lastMtcAt = DateTimeOffset.UtcNow;
        LastMtcSeconds = seconds;
        if (!Settings.MtcSync) return;
        Seek(Math.Clamp(seconds, 0, Duration));
    }

    public void ToggleMtcSync()
    {
        Settings.MtcSync = !Settings.MtcSync;
        _project.MarkDirty("cinema-mtcsync");
        _logger.Info($"[Cinema] MTC sync {(Settings.MtcSync ? "ON" : "OFF")}");
    }

    /// <summary>
    /// Decoded SMPTE LTC frame from the audio bus. Same absolute-timecode
    /// role as MTC: when ltc_sync is armed the playhead snaps to the LTC
    /// position; fps comes from the project override or the decoder hint.
    /// </summary>
    public void OnLtc(Audio.LtcSample frame)
    {
        _lastLtcAt = DateTimeOffset.UtcNow;
        var fps = Settings.LtcFps > 0 ? Settings.LtcFps : frame.FpsHint;
        var seconds = frame.Hours * 3600.0 + frame.Minutes * 60.0
            + frame.Seconds + frame.Frames / fps;
        LastLtcSeconds = seconds;
        LastLtcText = frame.ToString();
        if (!Settings.LtcSync) return;
        Seek(Math.Clamp(seconds, 0, Duration));
    }

    public void ToggleLtcSync()
    {
        Settings.LtcSync = !Settings.LtcSync;
        _project.MarkDirty("cinema-ltcsync");
        _logger.Info($"[Cinema] LTC sync {(Settings.LtcSync ? "ON" : "OFF")}");
    }

    /// <summary>Set the cinema tempo (tap tempo, manual entry). 20–300 BPM.</summary>
    public void SetBpm(double bpm)
    {
        Settings.Bpm = Math.Clamp(bpm, 20.0, 300.0);
        _project.MarkDirty("cinema-bpm");
    }

    public void SetSpeed(double speed)
    {
        Settings.Speed = Math.Clamp(speed, 0.25, 4.0);
        _project.MarkDirty("cinema-speed");
    }

    public void CycleSpeed(int direction)
    {
        var steps = new[] { 0.5, 0.75, 1.0, 1.5, 2.0, 4.0 };
        var current = Settings.Speed;
        var idx = 0;
        for (var i = 0; i < steps.Length; i++)
            if (Math.Abs(steps[i] - current) < 0.01) { idx = i; break; }
        idx = Math.Clamp(idx + direction, 0, steps.Length - 1);
        SetSpeed(steps[idx]);
    }

    /// <summary>Toggle auto-advance to the next setlist at end of timeline.</summary>
    public void ToggleAutoNext()
    {
        Settings.AutoNext = !Settings.AutoNext;
        _project.MarkDirty("cinema-autonext");
        _logger.Info($"[Cinema] auto-next {(Settings.AutoNext ? "ON" : "OFF")}");
    }

    public void ToggleClockSync()
    {
        Settings.ClockSync = !Settings.ClockSync;
        _clockPulseTimes.Clear();
        _project.MarkDirty("cinema-clocksync");
        _logger.Info($"[Cinema] clock sync {(Settings.ClockSync ? "ON" : "OFF")}");
    }

    /// <summary>Snapshot the live cue list into a named setlist (song).</summary>
    public CinemaSetlistData SaveSetlist(string name)
    {
        name = string.IsNullOrWhiteSpace(name) ? "setlist" : name.Trim();
        var entry = Settings.Setlists.Find(s =>
            string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
        if (entry == null)
        {
            entry = new CinemaSetlistData { Name = name };
            Settings.Setlists.Add(entry);
        }
        entry.Cues = Settings.Cues.Select(c => new CinemaCueData
        {
            Id = Guid.NewGuid().ToString("N"),
            Time = c.Time, Action = c.Action, Target = c.Target,
            Value = c.Value, Lead = c.Lead
        }).ToList();
        Settings.ActiveSetlist = name;
        _project.MarkDirty("cinema-setlist-save");
        _logger.Info($"[Cinema] setlist '{name}' saved cues={entry.Cues.Count}");
        return entry;
    }

    /// <summary>Load a setlist's cues into the live timeline and rewind.</summary>
    public bool LoadSetlist(string name)
    {
        var entry = Settings.Setlists.Find(s =>
            string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
        if (entry == null) return false;
        Settings.Cues = entry.Cues.Select(c => new CinemaCueData
        {
            Id = Guid.NewGuid().ToString("N"),
            Time = c.Time, Action = c.Action, Target = c.Target,
            Value = c.Value, Lead = c.Lead
        }).OrderBy(c => c.Time).ToList();
        if (entry.Bpm > 0) Settings.Bpm = entry.Bpm;
        Settings.Position = 0;
        Settings.ActiveSetlist = entry.Name;
        _project.MarkDirty("cinema-setlist-load");
        _logger.Info($"[Cinema] setlist '{entry.Name}' loaded cues={Settings.Cues.Count}");
        return true;
    }

    /// <summary>Next/previous setlist in list order; wraps around. Returns the loaded name.</summary>
    public string? StepSetlist(int direction)
    {
        if (Settings.Setlists.Count == 0) return null;
        var idx = Settings.Setlists.FindIndex(s =>
            string.Equals(s.Name, Settings.ActiveSetlist, StringComparison.OrdinalIgnoreCase));
        idx = (idx + direction + Settings.Setlists.Count) % Settings.Setlists.Count;
        var name = Settings.Setlists[idx].Name;
        return LoadSetlist(name) ? name : null;
    }

    /// <summary>Remove a named setlist. If it was active, clears active name (cues stay live).</summary>
    public bool DeleteSetlist(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        var removed = Settings.Setlists.RemoveAll(s =>
            string.Equals(s.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)) > 0;
        if (!removed) return false;
        if (string.Equals(Settings.ActiveSetlist, name.Trim(), StringComparison.OrdinalIgnoreCase))
            Settings.ActiveSetlist = "";
        _project.MarkDirty("cinema-setlist-delete");
        _logger.Info($"[Cinema] setlist '{name}' deleted");
        return true;
    }

    /// <summary>Rename a setlist. Also updates ActiveSetlist when renaming the active one.</summary>
    public bool RenameSetlist(string from, string to)
    {
        if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(to)) return false;
        from = from.Trim(); to = to.Trim();
        var entry = Settings.Setlists.Find(s => string.Equals(s.Name, from, StringComparison.OrdinalIgnoreCase));
        if (entry == null) return false;
        if (Settings.Setlists.Any(s => !ReferenceEquals(s, entry) && string.Equals(s.Name, to, StringComparison.OrdinalIgnoreCase)))
            return false;
        entry.Name = to;
        if (string.Equals(Settings.ActiveSetlist, from, StringComparison.OrdinalIgnoreCase))
            Settings.ActiveSetlist = to;
        _project.MarkDirty("cinema-setlist-rename");
        _logger.Info($"[Cinema] setlist '{from}' -> '{to}'");
        return true;
    }

    /// <summary>Duplicate a setlist's cues into a new named setlist (does not load it).</summary>
    public CinemaSetlistData? DuplicateSetlist(string source, string newName)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(newName)) return null;
        var src = Settings.Setlists.Find(s => string.Equals(s.Name, source.Trim(), StringComparison.OrdinalIgnoreCase));
        if (src == null) return null;
        newName = newName.Trim();
        if (Settings.Setlists.Any(s => string.Equals(s.Name, newName, StringComparison.OrdinalIgnoreCase)))
            return null;
        var copy = new CinemaSetlistData
        {
            Name = newName,
            Bpm = src.Bpm,
            Cues = src.Cues.Select(c => new CinemaCueData
            {
                Id = Guid.NewGuid().ToString("N"),
                Time = c.Time, Action = c.Action, Target = c.Target,
                Value = c.Value, Lead = c.Lead
            }).ToList()
        };
        Settings.Setlists.Add(copy);
        _project.MarkDirty("cinema-setlist-dup");
        _logger.Info($"[Cinema] setlist '{source}' duplicated -> '{newName}' cues={copy.Cues.Count}");
        return copy;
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
