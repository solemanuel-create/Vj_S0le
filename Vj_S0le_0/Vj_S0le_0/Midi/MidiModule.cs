using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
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
    SceneSwitch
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
    private readonly ConcurrentQueue<(MidiMessage Message, long Ticks)> _queue = new();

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
    public double LastDispatchLatencyMs { get; private set; }
    public double AverageDispatchLatencyMs => _latencyCount > 0 ? _latencySumMs / _latencyCount : 0;

    public MidiLearnTarget Learn { get; private set; } = MidiLearnTarget.None;
    public string LearnHint => Learn switch
    {
        MidiLearnTarget.LayerOpacity => "MIDI learn: toque um controle para opacidade da camada",
        MidiLearnTarget.SceneSwitch => "MIDI learn: toque um controle para troca de cena",
        _ => ""
    };

    public MidiSettings Settings => _project.Current.Midi;

    public MidiModule(ProjectModule project, SceneModule scenes, ILogger logger)
    {
        _project = project;
        _scenes = scenes;
        _logger = logger;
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
            Dispatch(item.Message);
        }

        PollDevices();
    }

    public void Render() { }

    public void Shutdown()
    {
        CloseInput();
        CloseOutput();
        _logger.Info($"[MIDI] Shutdown (received={ReceivedCount} dispatched={DispatchedCount} applied={MappingsApplied})");
    }

    public void ArmLearnLayerOpacity(int layerIndex = 0)
    {
        Learn = MidiLearnTarget.LayerOpacity;
        _learnLayer = layerIndex;
        _learnScene = -1;
        _logger.Info($"[MIDI] learn armed: layer.opacity layer={layerIndex}");
    }

    public void ArmLearnSceneSwitch(int sceneIndex)
    {
        Learn = MidiLearnTarget.SceneSwitch;
        _learnScene = sceneIndex;
        _learnLayer = -1;
        _logger.Info($"[MIDI] learn armed: scene.switch scene={sceneIndex}");
    }

    public void CancelLearn()
    {
        Learn = MidiLearnTarget.None;
        _logger.Info("[MIDI] learn cancelled");
    }

    private int _learnLayer = -1;
    private int _learnScene = -1;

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
        }
    }

    private void CaptureLearn(MidiMessage message)
    {
        if (!message.IsControlChange && !message.IsNoteOn && !message.IsProgramChange) return;

        var control = message.IsControlChange ? "cc" : message.IsProgramChange ? "pc" : "note";
        var mapping = new MidiMappingData
        {
            Control = control,
            Number = message.Data1,
            Channel = message.Channel,
            Action = Learn == MidiLearnTarget.SceneSwitch ? "scene.switch" : "layer.opacity",
            Target = (Learn == MidiLearnTarget.SceneSwitch ? _learnScene : _learnLayer)
                .ToString(CultureInfo.InvariantCulture)
        };

        Settings.Mappings.RemoveAll(m => m.Control == control && m.Number == message.Data1 && m.Channel == message.Channel);
        Settings.Mappings.Add(mapping);
        _project.MarkDirty("midi-learn");
        _logger.Info($"[MIDI] learned {control}:{message.Data1} ch={message.Channel} -> {mapping.Action} target={mapping.Target}");
        Learn = MidiLearnTarget.None;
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
    }

    private void TryOpenInput()
    {
        if (_inHandle != IntPtr.Zero) return;
        var index = MidiInterop.FindDeviceIndex(_inputDevices, Settings.InputDevice);
        if (index < 0)
        {
            _logger.Info("[MIDI] no input device available");
            return;
        }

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
    }

    private void TryOpenOutput()
    {
        if (_outHandle != IntPtr.Zero) return;
        var index = MidiInterop.FindDeviceIndex(_outputDevices, Settings.OutputDevice);
        if (index < 0)
        {
            _logger.Info("[MIDI] no output device available");
            return;
        }

        var result = MidiInterop.midiOutOpen(out var handle, (UIntPtr)(uint)index, IntPtr.Zero, IntPtr.Zero, 0);
        if (result != MidiInterop.MmsyserrNoError)
        {
            _logger.Warn($"[MIDI] midiOutOpen failed: {result} device={index}");
            return;
        }

        _outHandle = handle;
        OutputDeviceName = _outputDevices[index];
        _logger.Info($"[MIDI] output opened: {OutputDeviceName}");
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
