using System;
using Vj_S0le_0.Core;
using Vj_S0le_0.Media;
using Vj_S0le_0.Midi;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Piano;

/// <summary>
/// Webcam Piano: frame differencing over a pad grid, notes sent through the
/// MIDI output. Port of the v1.5 reference (Memo Akten, GPL-3.0) adapted to
/// the project's own webcam/MIDI modules.
/// </summary>
public sealed class PianoModule : IModule
{
    public const int AnalysisWidth = 160;
    public const int AnalysisHeight = 120;
    private const double TickSeconds = 1.0 / 15.0;

    public static readonly (string Name, int[] Intervals)[] Scales =
    {
        ("chromatic", new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 }),
        ("diminished", new[] { 0, 3, 6, 9 }),
        ("pentatonic", new[] { 0, 3, 5, 7, 10 }),
        ("pentatonic_chromatic", new[] { 0, 3, 5, 6, 7, 10, 11 }),
        ("major", new[] { 0, 2, 4, 5, 7, 9, 11 }),
        ("minor", new[] { 0, 2, 3, 5, 7, 8, 10 }),
        ("hicaz", new[] { 0, 1, 4, 5, 7, 8, 11 })
    };

    private readonly ProjectModule _project;
    private readonly MediaModule _media;
    private readonly MidiModule _midi;
    private readonly ILogger _logger;
    private readonly string _defaultWebcamUri;
    private readonly bool _autoEnable;
    private readonly bool _forceEnable;

    private readonly byte[] _grey = new byte[AnalysisWidth * AnalysisHeight];
    private readonly byte[] _blurTmp = new byte[AnalysisWidth * AnalysisHeight];
    private readonly byte[] _blur = new byte[AnalysisWidth * AnalysisHeight];
    private readonly byte[] _prev = new byte[AnalysisWidth * AnalysisHeight];
    private readonly byte[] _diff = new byte[AnalysisWidth * AnalysisHeight];

    private IMediaSource? _source;
    private byte[]? _lastPixels;
    private byte[]? _injected;
    private int _injectW, _injectH;
    private bool _smokeSource;
    private bool _hasPrev;
    private double _tickAccum;

    private int _gridX = 8, _gridY = 6;
    private int[] _notes = Array.Empty<int>();
    private int[] _counts = Array.Empty<int>();
    private float[] _raw = Array.Empty<float>();
    private float[] _movement = Array.Empty<float>();
    private bool[] _on = Array.Empty<bool>();
    private float[] _draw = Array.Empty<float>();

    private int _builtGridX = -1, _builtGridY = -1, _builtRoot = int.MinValue;
    private string _builtScale = "";

    public string Name => "Piano";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }

    public bool Enabled { get; private set; }
    public string SourceState => _smokeSource ? "synthetic" : _source?.State.ToString() ?? "none";
    public int GridX => _gridX;
    public int GridY => _gridY;
    public float[] PadValues => _draw;
    public int[] PadNotes => _notes;
    public bool[] PadOn => _on;
    public string ScaleName => _builtScale;
    public string LastEvent { get; private set; } = "";
    public long NoteOnCount { get; private set; }
    public long NoteOffCount { get; private set; }
    public long SendAttempts { get; private set; }
    public long SendFailures { get; private set; }
    public int ActiveNoteCount
    {
        get
        {
            var count = 0;
            for (var i = 0; i < _on.Length; i++)
                if (_on[i] && _notes[i] >= 0) count++;
            return count;
        }
    }

    public PianoSettings Settings => _project.Current.Piano;

    public PianoModule(
        ProjectModule project,
        MediaModule media,
        MidiModule midi,
        ILogger logger,
        string defaultWebcamUri,
        bool autoEnable = true,
        bool forceEnable = false)
    {
        _project = project;
        _media = media;
        _midi = midi;
        _logger = logger;
        _defaultWebcamUri = defaultWebcamUri;
        _autoEnable = autoEnable;
        _forceEnable = forceEnable;
    }

    public void Initialize()
    {
        try
        {
            if (_forceEnable)
            {
                Settings.Enabled = true;
                _project.MarkDirty("piano-arg");
            }

            RebuildPads();
            Health = ModuleHealth.Healthy;

            if (_autoEnable && Settings.Enabled)
                EnableInternal(true, persist: false, needsSource: true);
            else
                _logger.Info($"[Piano] Ready (disabled) grid={_gridX}x{_gridY} scale={_builtScale} root={Settings.RootNote}");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[Piano] Initialize failed", ex);
        }
    }

    public void Update(double deltaTime)
    {
        if (!Enabled || Health == ModuleHealth.Faulted) return;
        if (Health == ModuleHealth.Degraded) Health = ModuleHealth.Healthy;

        EnsurePadsCurrent();

        _tickAccum += Math.Max(0, deltaTime);
        if (_tickAccum < TickSeconds) return;
        _tickAccum = 0;

        byte[]? frame = null;
        var fw = 0;
        var fh = 0;

        if (_injected != null)
        {
            frame = _injected;
            fw = _injectW;
            fh = _injectH;
            _injected = null;
        }
        else if (!_smokeSource && _source is { State: MediaSourceState.Ready } src)
        {
            var pixels = src.PixelsBgra;
            if (pixels != null && !ReferenceEquals(pixels, _lastPixels))
            {
                frame = pixels;
                fw = src.Width;
                fh = src.Height;
                _lastPixels = pixels;
            }
        }

        if (frame != null && fw > 0 && fh > 0)
            Analyze(frame, fw, fh);
        else
            Array.Clear(_raw, 0, _raw.Length);

        UpdatePads();
    }

    public void Render() { }

    public void Shutdown()
    {
        if (Enabled) AllNotesOff("shutdown");
        _source = null;
        _logger.Info($"[Piano] Shutdown (notes on={NoteOnCount} off={NoteOffCount} send_fail={SendFailures})");
    }

    public bool Toggle()
    {
        SetEnabled(!Enabled);
        return Enabled;
    }

    public void SetEnabled(bool enabled) => EnableInternal(enabled, persist: true, needsSource: true);

    /// <summary>Smoke path: no camera, frames arrive through InjectFrameForSmoke.</summary>
    public void EnableForSmoke() => EnableInternal(true, persist: false, needsSource: false);

    public void DisableForSmoke() => EnableInternal(false, persist: false, needsSource: false);

    private void EnableInternal(bool enabled, bool persist, bool needsSource)
    {
        if (enabled == Enabled) return;

        if (enabled)
        {
            RebuildPads();
            if (needsSource)
            {
                var uri = string.IsNullOrWhiteSpace(Settings.Webcam) ? _defaultWebcamUri : Settings.Webcam;
                try { _source = _media.Resolve(uri); }
                catch (Exception ex)
                {
                    _source = null;
                    Health = ModuleHealth.Degraded;
                    LastError = ex.Message;
                    _logger.Error($"[Piano] webcam resolve failed: {uri}", ex);
                }
                _smokeSource = false;
                _logger.Info($"[Piano] enabled source='{uri}' state={_source?.State} grid={_gridX}x{_gridY} scale={_builtScale}");
            }
            else
            {
                _smokeSource = true;
                _logger.Info($"[Piano] enabled (synthetic frames) grid={_gridX}x{_gridY} scale={_builtScale}");
            }

            Enabled = true;
            _tickAccum = 0;
            _hasPrev = false;
            _lastPixels = null;
            _injected = null;
            ResetPadState();
            Settings.Enabled = true;
            if (persist) _project.MarkDirty("piano-enable");
        }
        else
        {
            AllNotesOff("disable");
            Enabled = false;
            _source = null;
            _smokeSource = false;
            _injected = null;
            _lastPixels = null;
            _hasPrev = false;
            ResetPadState();
            Settings.Enabled = false;
            if (persist) _project.MarkDirty("piano-disable");
            _logger.Info("[Piano] disabled");
        }
    }

    public bool CycleScale(int delta)
    {
        var index = Array.FindIndex(Scales, s => string.Equals(s.Name, Settings.Scale, StringComparison.OrdinalIgnoreCase));
        if (index < 0) index = 2;
        index = (index + delta) % Scales.Length;
        if (index < 0) index += Scales.Length;
        Settings.Scale = Scales[index].Name;
        RebuildPads();
        _project.MarkDirty("piano-scale");
        _logger.Info($"[Piano] scale={Settings.Scale} notes={NoteRangeText()}");
        return true;
    }

    public bool ShiftRootOctave(int delta)
    {
        Settings.RootNote = Math.Clamp(Settings.RootNote + delta * 12, 0, 96);
        RebuildPads();
        _project.MarkDirty("piano-root");
        _logger.Info($"[Piano] root={Settings.RootNote} notes={NoteRangeText()}");
        return true;
    }

    public void AllNotesOff(string reason)
    {
        var channel = Math.Clamp(Settings.Channel, 0, 15);
        var sent = 0;
        for (var i = 0; i < _on.Length; i++)
        {
            if (!_on[i]) continue;
            _on[i] = false;
            if (_notes[i] < 0) continue;
            if (_midi.SendNoteOff(channel, _notes[i]))
            {
                NoteOffCount++;
                sent++;
            }
            else if (_midi.OutputOpen)
            {
                SendFailures++;
            }
        }
        if (sent > 0) _logger.Info($"[Piano] all notes off ({reason}) notes={sent}");
    }

    /// <summary>Test hook: next tick analyzes this BGRA frame instead of the camera.</summary>
    public void InjectFrameForSmoke(byte[] bgra, int width, int height)
    {
        _injected = bgra;
        _injectW = width;
        _injectH = height;
    }

    private void EnsurePadsCurrent()
    {
        var settings = Settings;
        if (settings.GridX != _builtGridX || settings.GridY != _builtGridY
            || settings.RootNote != _builtRoot
            || !string.Equals(settings.Scale, _builtScale, StringComparison.OrdinalIgnoreCase))
        {
            RebuildPads();
        }
    }

    private void RebuildPads()
    {
        var settings = Settings;
        var gx = Math.Clamp(settings.GridX, 1, 16);
        var gy = Math.Clamp(settings.GridY, 1, 16);
        var root = Math.Clamp(settings.RootNote, 0, 127);
        var scale = FindScale(settings.Scale);
        var count = gx * gy;
        var countChanged = count != _notes.Length;

        _gridX = gx;
        _gridY = gy;
        _builtGridX = settings.GridX;
        _builtGridY = settings.GridY;
        _builtRoot = settings.RootNote;
        _builtScale = scale.Name;

        if (countChanged)
        {
            _notes = new int[count];
            _counts = new int[count];
            _raw = new float[count];
            _movement = new float[count];
            _on = new bool[count];
            _draw = new float[count];
        }

        Array.Clear(_counts, 0, _counts.Length);
        for (var ay = 0; ay < AnalysisHeight; ay++)
        {
            var cellY = ay * gy / AnalysisHeight;
            var row = gy - 1 - cellY;
            for (var ax = 0; ax < AnalysisWidth; ax++)
            {
                var cellX = ax * gx / AnalysisWidth;
                _counts[row * gx + cellX]++;
            }
        }

        var silent = 0;
        for (var i = 0; i < count; i++)
        {
            var octave = i / scale.Intervals.Length;
            var note = root + octave * 12 + scale.Intervals[i % scale.Intervals.Length];
            if (note < 0 || note > 127)
            {
                note = -1;
                silent++;
            }
            _notes[i] = note;
        }

        _logger.Info($"[Piano] grid={gx}x{gy} scale={scale.Name} root={root} notes={NoteRangeText()} out_of_range={silent}");
    }

    private void ResetPadState()
    {
        Array.Clear(_raw, 0, _raw.Length);
        Array.Clear(_movement, 0, _movement.Length);
        Array.Clear(_on, 0, _on.Length);
        Array.Clear(_draw, 0, _draw.Length);
    }

    private static (string Name, int[] Intervals) FindScale(string? name)
    {
        foreach (var scale in Scales)
            if (string.Equals(scale.Name, name, StringComparison.OrdinalIgnoreCase)) return scale;
        return Scales[2];
    }

    private void Analyze(byte[] pixels, int width, int height)
    {
        var flip = Settings.FlipHorizontal;
        for (var ay = 0; ay < AnalysisHeight; ay++)
        {
            var sy = ay * (height - 1) / (AnalysisHeight - 1);
            var rowOffset = sy * width * 4;
            var dstRow = ay * AnalysisWidth;
            for (var ax = 0; ax < AnalysisWidth; ax++)
            {
                var sx = ax * (width - 1) / (AnalysisWidth - 1);
                if (flip) sx = width - 1 - sx;
                var index = rowOffset + sx * 4;
                _grey[dstRow + ax] = (byte)((pixels[index] + pixels[index + 1] + pixels[index + 2]) / 3);
            }
        }

        // Separable 3x3 box blur, the cheap stand-in for SuperFastBlur.
        for (var y = 0; y < AnalysisHeight; y++)
        {
            var row = y * AnalysisWidth;
            for (var x = 0; x < AnalysisWidth; x++)
            {
                var x0 = x > 0 ? x - 1 : 0;
                var x2 = x < AnalysisWidth - 1 ? x + 1 : AnalysisWidth - 1;
                _blurTmp[row + x] = (byte)((_grey[row + x0] + _grey[row + x] + _grey[row + x2]) / 3);
            }
        }
        for (var y = 0; y < AnalysisHeight; y++)
        {
            var y0 = y > 0 ? y - 1 : 0;
            var y2 = y < AnalysisHeight - 1 ? y + 1 : AnalysisHeight - 1;
            var row = y * AnalysisWidth;
            for (var x = 0; x < AnalysisWidth; x++)
                _blur[row + x] = (byte)((_blurTmp[y0 * AnalysisWidth + x] + _blurTmp[row + x] + _blurTmp[y2 * AnalysisWidth + x]) / 3);
        }

        if (!_hasPrev)
        {
            Buffer.BlockCopy(_blur, 0, _prev, 0, _blur.Length);
            _hasPrev = true;
            Array.Clear(_diff, 0, _diff.Length);
        }
        else
        {
            for (var i = 0; i < _diff.Length; i++)
            {
                var d = _blur[i] - _prev[i];
                _diff[i] = (byte)(d < 0 ? -d : d);
            }
            Buffer.BlockCopy(_blur, 0, _prev, 0, _blur.Length);
        }

        Array.Clear(_raw, 0, _raw.Length);
        for (var ay = 0; ay < AnalysisHeight; ay++)
        {
            var cellY = ay * _gridY / AnalysisHeight;
            var row = _gridY - 1 - cellY;
            var srcRow = ay * AnalysisWidth;
            for (var ax = 0; ax < AnalysisWidth; ax++)
            {
                var cellX = ax * _gridX / AnalysisWidth;
                _raw[row * _gridX + cellX] += _diff[srcRow + ax];
            }
        }
        for (var i = 0; i < _raw.Length; i++)
            _raw[i] /= _counts[i] * 255f;
    }

    private void UpdatePads()
    {
        var settings = Settings;
        var decay = (float)Math.Clamp(settings.Decay, 0.0, 1.0);
        var threshold = settings.Threshold;
        var velocityMult = settings.VelocityMult;
        var channel = Math.Clamp(settings.Channel, 0, 15);

        for (var i = 0; i < _movement.Length; i++)
        {
            var movement = Math.Max(_raw[i], _movement[i] * decay);
            _movement[i] = movement;
            var nowOn = movement > threshold;

            if (nowOn != _on[i])
            {
                _on[i] = nowOn;
                var note = _notes[i];
                if (note >= 0)
                {
                    if (nowOn)
                    {
                        var velocity = (int)Math.Round(movement * velocityMult * 127.0);
                        velocity = Math.Clamp(velocity, 1, 127);
                        var sent = _midi.SendNoteOn(channel, note, velocity);
                        NoteOnCount++;
                        if (_midi.OutputOpen)
                        {
                            SendAttempts++;
                            if (!sent) SendFailures++;
                        }
                        LastEvent = $"on pad {i} note {note} vel {velocity}{(sent ? "" : " (no output)")}";
                    }
                    else
                    {
                        var sent = _midi.SendNoteOff(channel, note);
                        NoteOffCount++;
                        if (_midi.OutputOpen)
                        {
                            SendAttempts++;
                            if (!sent) SendFailures++;
                        }
                        LastEvent = $"off pad {i} note {note}{(sent ? "" : " (no output)")}";
                    }
                    _logger.Debug($"[Piano] {LastEvent} ch={channel + 1} movement={movement:F3}");
                }
            }

            var target = nowOn ? 1f : 0f;
            _draw[i] += (target - _draw[i]) * (nowOn ? 0.5f : 0.2f);
        }
    }

    private string NoteRangeText()
    {
        var low = int.MaxValue;
        var high = int.MinValue;
        var playable = 0;
        for (var i = 0; i < _notes.Length; i++)
        {
            if (_notes[i] < 0) continue;
            playable++;
            if (_notes[i] < low) low = _notes[i];
            if (_notes[i] > high) high = _notes[i];
        }
        return playable == 0 ? "none" : $"{low}..{high} ({playable}/{_notes.Length})";
    }
}
