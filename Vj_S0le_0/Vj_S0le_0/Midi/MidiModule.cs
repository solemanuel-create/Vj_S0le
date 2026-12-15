using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Vj_S0le_0.Core;
using Vj_S0le_0.Project;
using Vj_S0le_0.Scenes;

namespace Vj_S0le_0.Midi;

public readonly record struct MidiMessage(byte Status, byte Data1, byte Data2)
{
    public byte Command => (byte)(Status & 0xF0);
    public int Channel => Status & 0x0F;
    public bool IsNoteOn => Command == 0x90 && Data2 > 0;
    public bool IsNoteOff => Command == 0x80 || (Command == 0x90 && Data2 == 0);
    public bool IsControlChange => Command == 0xB0;
    public bool IsProgramChange => Command == 0xC0;
}

public enum MidiLearnTarget
{
    None,
    LayerOpacity,
    SceneSwitch,
    Parameter
}

/// <summary>
/// MIDI input/output through winmm short messages. Callbacks only enqueue; the
/// queue is drained on the UI thread (Update) where mappings touch scenes.
/// </summary>
public sealed class MidiModule : IModule
{
    private readonly ProjectModule _project;
    private readonly SceneModule _scenes;
    private readonly ILogger _logger;
    private readonly string? _inputMatch;
    private readonly string? _outputMatch;
    private readonly ConcurrentQueue<(MidiMessage Message, long Ticks)> _queue = new();
    private static readonly string[] PreferredInputTokens = { "APC40", "APC Key 25", "APC MINI" };
    private bool _inputMatchWarned;
    private bool _outputMatchWarned;

    private MidiInterop.MidiInProc? _inProc;
    private IntPtr _inHandle;
    private IntPtr _outHandle;
    private string[] _inputDevices = Array.Empty<string>();
    private string[] _outputDevices = Array.Empty<string>();
    private int _lastInCount = -1;
    private int _lastOutCount = -1;
    private DateTimeOffset _nextDevicePoll = DateTimeOffset.MinValue;
    private DateTimeOffset _lastDirtyAt = DateTimeOffset.MinValue;
    private double _latencySumMs;
    private int _latencyCount;

    public string Name => "MIDI";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }

    public IReadOnlyList<string> InputDevices => _inputDevices;
    public IReadOnlyList<string> OutputDevices => _outputDevices;
    public bool InputOpen => _inHandle != IntPtr.Zero;
    public bool OutputOpen => _outHandle != IntPtr.Zero;
    public string InputDeviceName { get; private set; } = "";
    public string OutputDeviceName { get; private set; } = "";

    public long ReceivedCount;
    public long DispatchedCount;
    public long MappingsApplied;

        /// <summary>Fires on every MIDI Clock pulse (status 0xF8) - external timecode for the cinema timeline.</summary>
    public event Action? ClockPulse;
    /// <summary>Fires when a full MTC frame is assembled (8 quarter frames). Value = position in seconds.</summary>
    public event Action<double>? MtcFrame;
    public double LastMtcSeconds { get; private set; }
    public string LastMtcText { get; private set; } = "";
    private readonly byte[] _mtcNibbles = new byte[8];
    private int _mtcNibbleMask;
    private int _mtcLastQuarter = -1;
    public string LastMessageText { get; private set; } = "";
    public double LastDispatchLatencyMs { get; private set; }
    public double AverageDispatchLatencyMs => _latencyCount > 0 ? _latencySumMs / _latencyCount : 0;
public MidiLearnTarget Learn { get; private set; } = MidiLearnTarget.None;
    public string LearnAction => _learnAction;
    public int LearnTarget => _learnTarget;
    public string LearnHint => Learn switch
    {
        MidiLearnTarget.LayerOpacity => "MIDI learn: toque um controle para opacidade da camada",
        MidiLearnTarget.SceneSwitch => "MIDI learn: toque um controle para troca de cena",
        MidiLearnTarget.Parameter => string.IsNullOrEmpty(_learnLabel)
            ? "MIDI learn: toque um controle"
            : $"MIDI learn: toque um controle para {_learnLabel}",
        _ => ""
    };

    /// <summary>Raised after a mapping is captured or removed ("MIDI MAP" rows refresh).</summary>
    public event Action<string>? MappingsChanged;

    /// <summary>
    /// Raised by the "layer.select" action with the RAW layer index in the
    /// editing scene. Selection lives in the UI (_selectedLayerIndex over the
    /// resolved EditingLayers), so the module only announces — MainWindow
    /// converts raw→resolved and refreshes.
    /// </summary>
    public event Action<int>? SelectLayerRequested;

    public MidiSettings Settings => _project.Current.Midi;

    public MidiModule(
        ProjectModule project,
        SceneModule scenes,
        ILogger logger,
        string? inputMatch = null,
        string? outputMatch = null)
    {
        _project = project;
        _scenes = scenes;
        _logger = logger;
        _inputMatch = inputMatch;
        _outputMatch = outputMatch;
    }

    public void Initialize()
    {
        try
        {
            _inProc = OnMidiIn;
            RefreshDevices();
            TryOpenInput();
            TryOpenOutput();
            _nextDevicePoll = DateTimeOffset.UtcNow.AddSeconds(2);
            Health = ModuleHealth.Healthy;
            if (_inputDevices.Length > 0) _logger.Info($"[MIDI] inputs: {string.Join(" | ", _inputDevices)}");
            if (_outputDevices.Length > 0) _logger.Info($"[MIDI] outputs: {string.Join(" | ", _outputDevices)}");
            _logger.Info($"[MIDI] Ready: inputs={_inputDevices.Length} outputs={_outputDevices.Length} in='{InputDeviceName}' out='{OutputDeviceName}' mappings={Settings.Mappings.Count}");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[MIDI] Initialize failed", ex);
        }
    }

    public void Update(double deltaTime)
    {
        if (Health == ModuleHealth.Faulted) return;

        while (_queue.TryDequeue(out var item))
        {
            var ms = (Stopwatch.GetTimestamp() - item.Ticks) * 1000.0 / Stopwatch.Frequency;
            LastDispatchLatencyMs = ms;
            _latencySumMs += ms;
            _latencyCount++;
            DispatchedCount++;
            LastMessageText = Describe(item.Message);
            Dispatch(item.Message);
        }

        PollDevices();
        MaybeRefreshApcFeedback();
    }

    public void Render() { }

    public void Shutdown()
    {
        CloseInput();
        CloseOutput();
        _logger.Info($"[MIDI] Shutdown (received={ReceivedCount} dispatched={DispatchedCount} applied={MappingsApplied} avg_ms={AverageDispatchLatencyMs:F3})");
    }

    public void ArmLearnLayerOpacity(int layerIndex = 0)
    {
        if (Learn == MidiLearnTarget.LayerOpacity && _learnLayer == layerIndex) return;
        Learn = MidiLearnTarget.LayerOpacity;
        _learnLayer = layerIndex;
        _learnScene = -1;
        _logger.Info($"[MIDI] learn armed: layer.opacity layer={layerIndex}");
    }

    public void ArmLearnSceneSwitch(int sceneIndex)
    {
        _scenes.EnsureScenes(sceneIndex + 1);
        if (Learn == MidiLearnTarget.SceneSwitch && _learnScene == sceneIndex) return;
        Learn = MidiLearnTarget.SceneSwitch;
        _learnScene = sceneIndex;
        _learnLayer = -1;
        _logger.Info($"[MIDI] learn armed: scene.switch scene={sceneIndex}");
    }

    /// <summary>Arms learn for any supported parameter (MIDI MAP overlay).</summary>
    public void ArmLearnParameter(string action, int target, string label)
    {
        if (Learn == MidiLearnTarget.Parameter && _learnAction == action && _learnTarget == target) return;
        Learn = MidiLearnTarget.Parameter;
        _learnAction = action;
        _learnTarget = target;
        _learnLabel = label;
        _learnScene = -1;
        _learnLayer = -1;
        _logger.Info($"[MIDI] learn armed: {action} target={target} ({label})");
    }

    private string Describe(MidiMessage message)
    {
        var ch = message.Channel + 1;
        if (message.IsControlChange)
            return $"cc ch{ch} {message.Data1}={message.Data2} ({ControlName(message.Data1, ch)})";
        if (message.IsNoteOn) return $"noteon ch{ch} {message.Data1} v{message.Data2}{NoteSuffix(message.Data1, ch)}";
        if (message.IsNoteOff) return $"noteoff ch{ch} {message.Data1}{NoteSuffix(message.Data1, ch)}";
        if (message.IsProgramChange) return $"pc ch{ch} {message.Data1}";
        return $"raw {message.Status:X2} {message.Data1} {message.Data2}";
    }

    private string NoteSuffix(int note, int channel1Based)
    {
        var name = NoteNameForDevice(InputDeviceName, note, channel1Based);
        return name == null ? "" : $" ({name})";
    }

    /// <summary>
    /// Pad/button names from the Akai protocol docs and the QLC+ profile:
    /// APC40 clip notes 53-57 per track channel, scenes 82-86; APC Key 25
    /// 0-39 row-major grid, 64-71 side buttons, 82-86 scenes.
    /// </summary>
    public static string? NoteNameForDevice(string? deviceName, int note, int channel1Based)
    {
        if (string.IsNullOrEmpty(deviceName)) return null;

        if (deviceName.Contains("APC40", StringComparison.OrdinalIgnoreCase))
        {
            if (note >= 53 && note <= 57) return $"clip {note - 52} track {channel1Based}";
            if (note >= 82 && note <= 86) return $"scene {note - 81}";
            return note switch
            {
                48 => $"arm track {channel1Based}",
                49 => $"solo track {channel1Based}",
                50 => $"activator track {channel1Based}",
                51 => $"select track {channel1Based}",
                52 => $"stop clip track {channel1Based}",
                80 => "master select",
                81 => "stop all clips",
                _ => null
            };
        }

        if (deviceName.Contains("APC Key 25", StringComparison.OrdinalIgnoreCase))
        {
            if (note >= 0 && note <= 39) return $"pad r{note / 8 + 1}c{note % 8 + 1}";
            if (note >= 64 && note <= 71) return $"side {note - 63}";
            if (note >= 82 && note <= 86) return $"scene {note - 81}";
        }

        return null;
    }

    /// <summary>Physical name for the APC40 controls we know; generic otherwise.</summary>
    private static string ControlName(int cc, int channel1Based) => cc switch
    {
        7 => $"fader {channel1Based}",
        14 => "master fader",
        15 => "crossfader",
        >= 16 and <= 23 => $"knob dispositivo {cc - 15}",
        >= 48 and <= 55 => $"knob track {cc - 47}",
        _ => $"cc {cc}"
    };

    public void CancelLearn()
    {
        Learn = MidiLearnTarget.None;
        _logger.Info("[MIDI] learn cancelled");
    }

    public List<MidiMappingData> MappingsFor(string action, int target)
    {
        var result = new List<MidiMappingData>();
        foreach (var mapping in Settings.Mappings)
        {
            if (mapping.Action != action) continue;
            if (int.TryParse(mapping.Target, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value == target)
                result.Add(mapping);
        }
        return result;
    }

    public int RemoveMappingsFor(string action, int target)
    {
        var removed = Settings.Mappings.RemoveAll(m =>
            m.Action == action
            && int.TryParse(m.Target, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            && value == target);
        if (removed == 0) return 0;
        _project.MarkDirty("midi-unmap");
        _logger.Info($"[MIDI] removed {removed} mapping(s) for {action} target={target}");
        MappingsChanged?.Invoke($"mapeamento removido: {action} {target}");
        return removed;
    }

    public static string DescribeControl(MidiMappingData mapping)
    {
        var ch = mapping.Channel + 1;
        return mapping.Control switch
        {
            "cc" => $"{(mapping.Number is 7 or 14 or 15 or >= 16 and <= 23 or >= 48 and <= 55 ? ControlName(mapping.Number, ch) : $"CC{mapping.Number}")} (CC{mapping.Number} ch{ch})",
            "note" => $"Note {mapping.Number} ch{ch}",
            "pc" => $"PC{mapping.Number} ch{ch}",
            _ => $"{mapping.Control}{mapping.Number} ch{ch}"
        };
    }

    /// <summary>Mapping label with the current device's pad names when known.</summary>
    public string DescribeMapping(MidiMappingData mapping)
    {
        if (mapping.Control == "note")
        {
            var name = NoteNameForDevice(InputDeviceName, mapping.Number, mapping.Channel + 1);
            if (name != null) return $"{name} (Note {mapping.Number} ch{mapping.Channel + 1})";
        }
        return DescribeControl(mapping);
    }

    private int _learnLayer = -1;
    private int _learnScene = -1;
    private string _learnAction = "";
    private int _learnTarget;
    private string _learnLabel = "";

    public bool SendControlChange(int channel, int control, int value) =>
        SendShort((byte)(0xB0 | (channel & 0x0F)), (byte)control, (byte)value);

    public bool SendNoteOn(int channel, int note, int velocity) =>
        SendShort((byte)(0x90 | (channel & 0x0F)), (byte)note, (byte)velocity);

    public bool SendNoteOff(int channel, int note) =>
        SendShort((byte)(0x80 | (channel & 0x0F)), (byte)note, 0);

    public bool SendProgramChange(int channel, int program) =>
        SendShort((byte)(0xC0 | (channel & 0x0F)), (byte)program, 0);

    private bool SendShort(byte status, byte data1, byte data2)
    {
        if (_outHandle == IntPtr.Zero) return false;
        var message = (uint)(status | (data1 << 8) | (data2 << 16));
        var result = MidiInterop.midiOutShortMsg(_outHandle, message);
        if (result != MidiInterop.MmsyserrNoError)
        {
            _logger.Warn($"[MIDI] midiOutShortMsg failed: {result}");
            return false;
        }
        return true;
    }

    /// <summary>Test hook: feeds the same queue the winmm callback uses.</summary>
    public void InjectForSmoke(byte status, byte data1, byte data2) =>
        _queue.Enqueue((new MidiMessage(status, data1, data2), Stopwatch.GetTimestamp()));

    private void OnMidiIn(IntPtr handle, uint message, IntPtr instance, IntPtr param1, IntPtr param2)
    {
        if (message != MidiInterop.MimData) return;
        var value = (uint)(long)param1;
        var msg = new MidiMessage((byte)(value & 0xFF), (byte)((value >> 8) & 0xFF), (byte)((value >> 16) & 0xFF));
        _queue.Enqueue((msg, Stopwatch.GetTimestamp()));
        System.Threading.Interlocked.Increment(ref ReceivedCount);
    }

    private void Dispatch(MidiMessage message)
    {
        try
        {
            // MIDI Clock is system real-time: never a mappable control, and it
            // must reach the cinema timeline even while learn mode is armed.
            if (message.Status == 0xF8)
            {
                ClockPulse?.Invoke();
                return;
            }
            // MTC Quarter Frame (0xF1, 0nnndddd) - 8 messages assemble one SMPTE frame.
            if (message.Status == 0xF1)
            {
                HandleMtcQuarterFrame(message.Data1);
                return;
            }
            if (Learn != MidiLearnTarget.None)
            {
                CaptureLearn(message);
                return;
            }

            foreach (var mapping in Settings.Mappings)
            {
                if (!Matches(mapping, message)) continue;
                Apply(mapping, message);
            }
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Degraded;
            LastError = ex.Message;
            _logger.Error("[MIDI] Dispatch failed", ex);
        }
    }

    private void HandleMtcQuarterFrame(byte data)
    {
        var piece = (data >> 4) & 0x07;
        var nibble = (byte)(data & 0x0F);
        // A full frame is 8 pieces in order 0..7. Reset on out-of-order start.
        if (piece == 0 && _mtcLastQuarter != 7 && _mtcLastQuarter != -1)
            _mtcNibbleMask = 0;
        _mtcNibbles[piece] = nibble;
        _mtcNibbleMask |= 1 << piece;
        _mtcLastQuarter = piece;
        if (_mtcNibbleMask != 0xFF || piece != 7) return;
        _mtcNibbleMask = 0;

        var frame = _mtcNibbles[0] | ((_mtcNibbles[1] & 0x01) << 4);
        var second = _mtcNibbles[2] | ((_mtcNibbles[3] & 0x03) << 4);
        var minute = _mtcNibbles[4] | ((_mtcNibbles[5] & 0x03) << 4);
        var hour = _mtcNibbles[6] | ((_mtcNibbles[7] & 0x01) << 4);
        var rateCode = (_mtcNibbles[7] >> 1) & 0x03;
        var fps = rateCode switch { 0 => 24.0, 1 => 25.0, 2 => 29.97, _ => 30.0 };
        LastMtcSeconds = hour * 3600.0 + minute * 60.0 + second + frame / fps;
        LastMtcText = $"{hour:00}:{minute:00}:{second:00}:{frame:00}@{fps:0.##}";
        MtcFrame?.Invoke(LastMtcSeconds);
    }

    private static bool Matches(MidiMappingData mapping, MidiMessage message)
    {
        if (mapping.Channel >= 0 && mapping.Channel != message.Channel) return false;
        return mapping.Control switch
        {
            "cc" => message.IsControlChange && message.Data1 == mapping.Number,
            "note" => (message.IsNoteOn || message.IsNoteOff) && message.Data1 == mapping.Number,
            "pc" => message.IsProgramChange && message.Data1 == mapping.Number,
            _ => false
        };
    }

    private void Apply(MidiMappingData mapping, MidiMessage message)
    {
        switch (mapping.Action)
        {
            case "scene.switch":
                if (message.IsNoteOff) return;
                if (message.IsControlChange && message.Data2 < 64) return;
                if (!int.TryParse(mapping.Target, NumberStyles.Integer, CultureInfo.InvariantCulture, out var scene)) return;
                if (_scenes.SwitchTo(scene))
                {
                    MappingsApplied++;
                    _logger.Info($"[MIDI] apply scene.switch -> {scene}");
                }
                return;

            case "layer.opacity":
                if (!message.IsControlChange) return;
                if (!int.TryParse(mapping.Target, NumberStyles.Integer, CultureInfo.InvariantCulture, out var layer)) return;
                if (_scenes.SetLayerOpacity(layer, message.Data2 / 127.0))
                {
                    MappingsApplied++;
                    var now = DateTimeOffset.UtcNow;
                    if (now - _lastDirtyAt > TimeSpan.FromMilliseconds(500))
                    {
                        _lastDirtyAt = now;
                        _project.MarkDirty("midi-fader");
                    }
                }
                return;

            // Pad-style actions (APC clip launch semantics): edge-triggered —
            // note-on, or CC rising through the >=64 gate like scene.switch.
            // Mapping a continuous fader to these retriggers per message;
            // pads/buttons are the intended control.
            case "layer.visible":
            {
                if (message.IsNoteOff) return;
                if (message.IsControlChange && message.Data2 < 64) return;
                if (!int.TryParse(mapping.Target, NumberStyles.Integer, CultureInfo.InvariantCulture, out var lv)) return;
                if (_scenes.ToggleLayerVisible(lv, out var visible))
                {
                    MappingsApplied++;
                    _project.MarkDirty("midi-layer-visible");
                    _logger.Info($"[MIDI] apply layer.visible -> layer {lv} visible={visible}");
                }
                return;
            }

            case "layer.genmode.cycle":
            {
                if (message.IsNoteOff) return;
                if (message.IsControlChange && message.Data2 < 64) return;
                if (!int.TryParse(mapping.Target, NumberStyles.Integer, CultureInfo.InvariantCulture, out var gm)) return;
                var mode = _scenes.CycleLayerGenMode(gm);
                if (mode != null)
                {
                    MappingsApplied++;
                    _project.MarkDirty("midi-genmode");
                    _logger.Info($"[MIDI] apply layer.genmode.cycle -> layer {gm} mode={mode}");
                }
                return;
            }

            case "layer.select":
            {
                if (message.IsNoteOff) return;
                if (message.IsControlChange && message.Data2 < 64) return;
                if (!int.TryParse(mapping.Target, NumberStyles.Integer, CultureInfo.InvariantCulture, out var sel)) return;
                SelectLayerRequested?.Invoke(sel);
                MappingsApplied++;
                return;
            }
        }
    }

    private void CaptureLearn(MidiMessage message)
    {
        if (!message.IsControlChange && !message.IsNoteOn && !message.IsProgramChange) return;

        var control = message.IsControlChange ? "cc" : message.IsProgramChange ? "pc" : "note";
        var action = Learn switch
        {
            MidiLearnTarget.SceneSwitch => "scene.switch",
            MidiLearnTarget.Parameter => _learnAction,
            _ => "layer.opacity"
        };
        var target = Learn switch
        {
            MidiLearnTarget.SceneSwitch => _learnScene,
            MidiLearnTarget.Parameter => _learnTarget,
            _ => _learnLayer
        };
        var mapping = new MidiMappingData
        {
            Control = control,
            Number = message.Data1,
            Channel = message.Channel,
            Action = action,
            Target = target.ToString(CultureInfo.InvariantCulture)
        };

        Settings.Mappings.RemoveAll(m => m.Control == control && m.Number == message.Data1 && m.Channel == message.Channel);
        Settings.Mappings.Add(mapping);
        _project.MarkDirty("midi-learn");
        var label = control switch
        {
            "cc" => ControlName(message.Data1, message.Channel + 1),
            "note" => NoteNameForDevice(InputDeviceName, message.Data1, message.Channel + 1),
            _ => null
        };
        _logger.Info($"[MIDI] learned {control}:{message.Data1} ch={message.Channel}{(label == null ? "" : $" ({label})")} -> {mapping.Action} target={mapping.Target}");
        Learn = MidiLearnTarget.None;
        MappingsChanged?.Invoke($"mapeado {DescribeMapping(mapping)} -> {mapping.Action} {mapping.Target}");
    }

    /// <summary>Runtime device switch (menu/painel): empty name returns to auto-select.</summary>
    public void SetInputDevice(string? name)
    {
        Settings.InputDevice = name?.Trim() ?? "";
        _project.MarkDirty("midi-input-device");
        CloseInput();
        TryOpenInput();
        _logger.Info($"[MIDI] input set to '{Settings.InputDevice}' (open={InputOpen})");
    }

    /// <summary>Runtime device switch (menu/painel): empty name returns to auto-select.</summary>
    public void SetOutputDevice(string? name)
    {
        Settings.OutputDevice = name?.Trim() ?? "";
        _project.MarkDirty("midi-output-device");
        CloseOutput();
        TryOpenOutput();
        _logger.Info($"[MIDI] output set to '{Settings.OutputDevice}' (open={OutputOpen})");
    }

    private void PollDevices()
    {
        var now = DateTimeOffset.UtcNow;
        if (now < _nextDevicePoll) return;
        _nextDevicePoll = now.AddSeconds(2);

        try
        {
            var inCount = (int)MidiInterop.midiInGetNumDevs();
            var outCount = (int)MidiInterop.midiOutGetNumDevs();
            if (inCount == _lastInCount && outCount == _lastOutCount)
            {
                if (inCount > 0 && !InputOpen) TryOpenInput();
                if (outCount > 0 && !OutputOpen) TryOpenOutput();
                return;
            }

            _lastInCount = inCount;
            _lastOutCount = outCount;
            RefreshDevices();
            _logger.Info($"[MIDI] device change: inputs={inCount} outputs={outCount}");
            CloseInput();
            TryOpenInput();
            CloseOutput();
            TryOpenOutput();
        }
        catch (Exception ex)
        {
            _logger.Warn($"[MIDI] device poll failed: {ex.Message}");
        }
    }

    private void RefreshDevices()
    {
        _inputDevices = MidiInterop.ListInputDevices();
        _outputDevices = MidiInterop.ListOutputDevices();
        _lastInCount = _inputDevices.Length;
        _lastOutCount = _outputDevices.Length;
        _inputMatchWarned = false;
        _outputMatchWarned = false;
    }

    /// <summary>
    /// With no configured device, prefer a hardware controller over virtual
    /// cables such as LoopBe that winmm lists first.
    /// </summary>
    private static int FindPreferredInputIndex(string[] devices)
    {
        if (devices.Length == 0) return -1;
        foreach (var token in PreferredInputTokens)
            for (var i = 0; i < devices.Length; i++)
                if (devices[i].Contains(token, StringComparison.OrdinalIgnoreCase)) return i;
        return 0;
    }

    private void TryOpenInput()
    {
        if (_inHandle != IntPtr.Zero) return;
        var explicitMatch = !string.IsNullOrWhiteSpace(_inputMatch);
        var match = explicitMatch ? _inputMatch! : Settings.InputDevice;
        var autoSelect = !explicitMatch && string.IsNullOrWhiteSpace(match);
        var index = autoSelect
            ? FindPreferredInputIndex(_inputDevices)
            : MidiInterop.FindDeviceIndex(_inputDevices, match, explicitMatch);
        if (index < 0)
        {
            if (explicitMatch && !_inputMatchWarned)
            {
                _inputMatchWarned = true;
                _logger.Warn($"[MIDI] input '{match}' not found; inputs: {string.Join(" | ", _inputDevices)}");
            }
            else if (!explicitMatch)
            {
                _logger.Info("[MIDI] no input device available");
            }
            return;
        }
        _inputMatchWarned = false;
        if (autoSelect)
            _logger.Info($"[MIDI] auto-selected input: {_inputDevices[index]}");

        var result = MidiInterop.midiInOpen(out var handle, (UIntPtr)(uint)index, _inProc!, IntPtr.Zero, MidiInterop.CallbackFunction);
        if (result != MidiInterop.MmsyserrNoError)
        {
            _logger.Warn($"[MIDI] midiInOpen failed: {result} device={index}");
            return;
        }

        result = MidiInterop.midiInStart(handle);
        if (result != MidiInterop.MmsyserrNoError)
        {
            _logger.Warn($"[MIDI] midiInStart failed: {result} device={index}");
            MidiInterop.midiInClose(handle);
            return;
        }

        _inHandle = handle;
        InputDeviceName = _inputDevices[index];
        _logger.Info($"[MIDI] input opened: {InputDeviceName}");
        MaybeSeedApcPreset();
    }

    /// <summary>
    /// Fase C — preset default para controladores APC (ADR-006): quando um
    /// APC40/APC Key 25/APC Mini abre e o projeto ainda não foi semeado
    /// (<see cref="MidiSettings.ApcPreset"/> vazio), cria os mappings
    /// convencionais sem sobrescrever learns existentes. Roda uma vez por
    /// projeto por tipo de device — deleções manuais persistem.
    /// </summary>
    private void MaybeSeedApcPreset()
    {
        if (!string.IsNullOrEmpty(Settings.ApcPreset)) return;
        var preset = InputDeviceName.Contains("APC40", StringComparison.OrdinalIgnoreCase) ? "apc40"
            : InputDeviceName.Contains("APC Key 25", StringComparison.OrdinalIgnoreCase) ? "apc25"
            : InputDeviceName.Contains("APC MINI", StringComparison.OrdinalIgnoreCase) ? "apcmini"
            : null;
        if (preset == null) return;

        var added = SeedApcMappings(preset);
        Settings.ApcPreset = preset;
        _project.MarkDirty("midi-apc-preset");
        _logger.Info($"[MIDI] APC preset '{preset}' semeado: {added} mappings novos");
        if (added > 0) MappingsChanged?.Invoke($"preset APC {preset}: {added} controles mapeados");
    }

    /// <summary>
    /// Convenção APC → ações do app (ver REFERENCES.md 2026-12-15-midi-pads):
    /// pads = layer.visible (índice raw), faders = layer.opacity,
    /// botões de cena = scene.switch, botões laterais APC25 = layer.select.
    /// Pulos: não sobrescreve (control,number,channel) já mapeado — learns
    /// manuais vencem o preset. Retorna quantos mappings foram adicionados.
    /// Público para smoke/testes (mesmo padrão de InjectForSmoke).
    /// </summary>
    public int SeedApcMappings(string preset)
    {
        var layers = EditingLayerCount();
        var scenes = _project.Current.Scenes.Count;
        var added = 0;

        void Add(string control, int number, int channel, string action, int target)
        {
            var exists = Settings.Mappings.Any(m =>
                m.Control == control && m.Number == number && m.Channel == channel);
            if (exists) return;
            Settings.Mappings.Add(new MidiMappingData
            {
                Control = control,
                Number = number,
                Channel = channel,
                Action = action,
                Target = target.ToString(CultureInfo.InvariantCulture)
            });
            added++;
        }

        switch (preset)
        {
            case "apc40":
                // mkII (protocol v1.2): grade 8×5 = notes 0-39 num canal só,
                // origem bottom-left. mkI clássico: notes 53-57 por canal de
                // track. Detecta pelo nome do device — semear os dois criaria
                // mappings mortos que acenderiam LEDs errados (Fase D).
                var apc40mk2 = InputDeviceName.Contains("mk2", StringComparison.OrdinalIgnoreCase) ||
                               InputDeviceName.Contains("mkII", StringComparison.OrdinalIgnoreCase) ||
                               InputDeviceName.Contains("mk ii", StringComparison.OrdinalIgnoreCase);
                if (apc40mk2)
                {
                    for (var i = 0; i < layers && i < 40; i++)
                        Add("note", i, 0, "layer.visible", i);
                }
                else
                {
                    for (var i = 0; i < layers && i < 40; i++)
                        Add("note", 53 + i % 5, i / 5, "layer.visible", i);
                }
                for (var i = 0; i < layers && i < 8; i++)
                    Add("cc", 7, i, "layer.opacity", i);
                for (var s = 0; s < scenes && s < 5; s++)
                    Add("note", 82 + s, -1, "scene.switch", s);
                break;

            case "apc25":
                // Grade 5×8 row-major: pad i = note i (0-39).
                for (var i = 0; i < layers && i < 40; i++)
                    Add("note", i, -1, "layer.visible", i);
                for (var i = 0; i < layers && i < 8; i++)
                    Add("cc", 7, i, "layer.opacity", i);
                for (var i = 0; i < layers && i < 8; i++)
                    Add("note", 64 + i, -1, "layer.select", i);
                for (var s = 0; s < scenes && s < 5; s++)
                    Add("note", 82 + s, -1, "scene.switch", s);
                break;

            case "apcmini":
                // 64 pads row-major notes 0-63; scene launch = notes 112-119
                // (8 botões no protocolo mk2 — antes só 5 eram semeados).
                for (var i = 0; i < layers && i < 64; i++)
                    Add("note", i, -1, "layer.visible", i);
                for (var i = 0; i < layers && i < 8; i++)
                    Add("cc", 7, i, "layer.opacity", i);
                for (var s = 0; s < scenes && s < 8; s++)
                    Add("note", 112 + s, -1, "scene.switch", s);
                break;
        }
        return added;
    }

    private int EditingLayerCount()
    {
        var index = _scenes.EditingSceneIndex;
        var scenes = _project.Current.Scenes;
        return index >= 0 && index < scenes.Count ? scenes[index].Layers.Count : 0;
    }

    // ---- Fase D — feedback de LED nos pads APC --------------------------------
    //
    // Best-effort: os protocolos de LED diferem por modelo/versão (APC40 mkI
    // usa note-on com o id do LED; APC mini mk2/APC Key 25 usam note-on no
    // canal que define o comportamento — canal 6 = sólido 100%). Enviamos
    // note-on vel=127 / note-off no MESMO note+channel do mapping, canal de
    // comportamento 6 quando o mapping é "any channel". Sem hardware para
    // validar: falhas são silenciosas (SendShort só loga warn) e o estado
    // visual dos pads na UI continua sendo a fonte de verdade.

    private DateTimeOffset _nextApcFeedback = DateTimeOffset.MinValue;
    private readonly Dictionary<string, int> _apcLedSent = new();

    private void MaybeRefreshApcFeedback()
    {
        if (_outHandle == IntPtr.Zero || string.IsNullOrEmpty(OutputDeviceName)) return;
        var isApc = OutputDeviceName.Contains("APC40", StringComparison.OrdinalIgnoreCase)
            || OutputDeviceName.Contains("APC Key 25", StringComparison.OrdinalIgnoreCase)
            || OutputDeviceName.Contains("APC MINI", StringComparison.OrdinalIgnoreCase);
        if (!isApc) return;

        var now = DateTimeOffset.UtcNow;
        if (now < _nextApcFeedback) return;
        _nextApcFeedback = now.AddMilliseconds(250);

        var editIndex = _scenes.EditingSceneIndex;
        var scenes = _project.Current.Scenes;
        var rawLayers = editIndex >= 0 && editIndex < scenes.Count ? scenes[editIndex].Layers : null;
        var activeScene = _scenes.ActiveSceneIndex;

        foreach (var mapping in Settings.Mappings)
        {
            if (mapping.Control != "note") continue;
            int ledNote, ledChannel;
            int want; // 127 = aceso, 0 = apagado
            switch (mapping.Action)
            {
                case "layer.visible":
                {
                    if (!int.TryParse(mapping.Target, NumberStyles.Integer, CultureInfo.InvariantCulture, out var li)) continue;
                    if (rawLayers == null || li < 0 || li >= rawLayers.Count) continue;
                    ledNote = mapping.Number;
                    ledChannel = mapping.Channel >= 0 ? mapping.Channel : 6;
                    want = rawLayers[li].Visible ? 127 : 0;
                    break;
                }
                case "scene.switch":
                {
                    if (!int.TryParse(mapping.Target, NumberStyles.Integer, CultureInfo.InvariantCulture, out var si)) continue;
                    ledNote = mapping.Number;
                    ledChannel = mapping.Channel >= 0 ? mapping.Channel : 6;
                    want = si == activeScene ? 127 : 0;
                    break;
                }
                default:
                    continue;
            }

            var key = $"{ledChannel}:{ledNote}";
            if (_apcLedSent.TryGetValue(key, out var sent) && sent == want) continue;
            _apcLedSent[key] = want;
            if (want > 0) SendNoteOn(ledChannel, ledNote, want);
            else SendNoteOff(ledChannel, ledNote);
        }
    }

    private void TryOpenOutput()
    {
        if (_outHandle != IntPtr.Zero) return;
        var explicitMatch = !string.IsNullOrWhiteSpace(_outputMatch);
        var match = explicitMatch ? _outputMatch! : Settings.OutputDevice;
        var index = MidiInterop.FindDeviceIndex(_outputDevices, match, explicitMatch);
        if (index < 0)
        {
            if (explicitMatch && !_outputMatchWarned)
            {
                _outputMatchWarned = true;
                _logger.Warn($"[MIDI] output '{match}' not found; outputs: {string.Join(" | ", _outputDevices)}");
            }
            else if (!explicitMatch)
            {
                _logger.Info("[MIDI] no output device available");
            }
            return;
        }
        _outputMatchWarned = false;

        // Fallback chain: preferred device first, then the rest. A LoopBe port
        // that cannot be opened must not leave the piano silent forever — the
        // next device (typically Microsoft GS Wavetable) still makes sound,
        // and the log/HUD say exactly which one is driving.
        var candidates = new List<int> { index };
        for (var i = 0; i < _outputDevices.Length; i++)
            if (i != index) candidates.Add(i);
        foreach (var candidate in candidates)
        {
            var result = MidiInterop.midiOutOpen(out var handle, (UIntPtr)(uint)candidate, IntPtr.Zero, IntPtr.Zero, 0);
            if (result != MidiInterop.MmsyserrNoError)
            {
                _logger.Warn($"[MIDI] midiOutOpen failed: {result} device={candidate} '{_outputDevices[candidate]}'");
                continue;
            }
            _outHandle = handle;
            OutputDeviceName = _outputDevices[candidate];
            if (candidate != index)
                _logger.Warn($"[MIDI] preferred output '{_outputDevices[index]}' unavailable; using fallback '{OutputDeviceName}'");
            _logger.Info($"[MIDI] output opened: {OutputDeviceName}");
            return;
        }
    }

    private void CloseInput()
    {
        if (_inHandle == IntPtr.Zero) return;
        try
        {
            MidiInterop.midiInStop(_inHandle);
            MidiInterop.midiInReset(_inHandle);
            MidiInterop.midiInClose(_inHandle);
        }
        catch { /* best-effort */ }
        _inHandle = IntPtr.Zero;
        InputDeviceName = "";
    }

    private void CloseOutput()
    {
        if (_outHandle == IntPtr.Zero) return;
        try
        {
            MidiInterop.midiOutReset(_outHandle);
            MidiInterop.midiOutClose(_outHandle);
        }
        catch { /* best-effort */ }
        _outHandle = IntPtr.Zero;
        OutputDeviceName = "";
    }
}
