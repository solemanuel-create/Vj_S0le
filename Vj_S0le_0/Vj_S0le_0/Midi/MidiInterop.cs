using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Vj_S0le_0.Midi;

internal static class MidiInterop
{
    internal const uint MmsyserrNoError = 0;
    internal const uint CallbackFunction = 0x00030000;
    internal const uint MimData = 0x3C3;

    internal delegate void MidiInProc(IntPtr hMidiIn, uint wMsg, IntPtr dwInstance, IntPtr dwParam1, IntPtr dwParam2);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct MidiInCaps
    {
        public ushort WMidi;
        public ushort WPid;
        public uint VDriverVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string SzPname;
        public uint DwSupport;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct MidiOutCaps
    {
        public ushort WMidi;
        public ushort WPid;
        public uint VDriverVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string SzPname;
        public ushort WTechnology;
        public ushort WVoices;
        public ushort WNotes;
        public ushort WChannelMask;
        public uint DwSupport;
    }

    [DllImport("winmm.dll")]
    internal static extern uint midiInGetNumDevs();

    [DllImport("winmm.dll", EntryPoint = "midiInGetDevCapsW", CharSet = CharSet.Unicode)]
    internal static extern uint midiInGetDevCaps(UIntPtr uDeviceId, ref MidiInCaps caps, uint size);

    [DllImport("winmm.dll")]
    internal static extern uint midiInOpen(out IntPtr handle, UIntPtr uDeviceId, MidiInProc callback, IntPtr instance, uint flags);

    [DllImport("winmm.dll")]
    internal static extern uint midiInStart(IntPtr handle);

    [DllImport("winmm.dll")]
    internal static extern uint midiInStop(IntPtr handle);

    [DllImport("winmm.dll")]
    internal static extern uint midiInReset(IntPtr handle);

    [DllImport("winmm.dll")]
    internal static extern uint midiInClose(IntPtr handle);

    [DllImport("winmm.dll")]
    internal static extern uint midiOutGetNumDevs();

    [DllImport("winmm.dll", EntryPoint = "midiOutGetDevCapsW", CharSet = CharSet.Unicode)]
    internal static extern uint midiOutGetDevCaps(UIntPtr uDeviceId, ref MidiOutCaps caps, uint size);

    [DllImport("winmm.dll")]
    internal static extern uint midiOutOpen(out IntPtr handle, UIntPtr uDeviceId, IntPtr callback, IntPtr instance, uint flags);

    [DllImport("winmm.dll")]
    internal static extern uint midiOutShortMsg(IntPtr handle, uint message);

    [DllImport("winmm.dll")]
    internal static extern uint midiOutReset(IntPtr handle);

    [DllImport("winmm.dll")]
    internal static extern uint midiOutClose(IntPtr handle);

    internal static string[] ListInputDevices()
    {
        var count = (int)midiInGetNumDevs();
        var names = new List<string>(count);
        for (var i = 0; i < count; i++)
        {
            var caps = new MidiInCaps();
            var result = midiInGetDevCaps((UIntPtr)(uint)i, ref caps, (uint)Marshal.SizeOf<MidiInCaps>());
            names.Add(result == MmsyserrNoError ? caps.SzPname : $"in:{i}");
        }
        return names.ToArray();
    }

    internal static string[] ListOutputDevices()
    {
        var count = (int)midiOutGetNumDevs();
        var names = new List<string>(count);
        for (var i = 0; i < count; i++)
        {
            var caps = new MidiOutCaps();
            var result = midiOutGetDevCaps((UIntPtr)(uint)i, ref caps, (uint)Marshal.SizeOf<MidiOutCaps>());
            names.Add(result == MmsyserrNoError ? caps.SzPname : $"out:{i}");
        }
        return names.ToArray();
    }

    internal static int FindDeviceIndex(string[] devices, string match, bool strict = false)
    {
        if (devices.Length == 0) return -1;
        if (string.IsNullOrWhiteSpace(match)) return 0;
        if (int.TryParse(match, out var numeric) && numeric >= 0 && numeric < devices.Length)
            return numeric;
        for (var i = 0; i < devices.Length; i++)
            if (devices[i].Contains(match, StringComparison.OrdinalIgnoreCase)) return i;
        return strict ? -1 : 0;
    }
}
