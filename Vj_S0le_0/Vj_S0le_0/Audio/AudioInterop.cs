using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Vj_S0le_0.Audio;

internal static class AudioInterop
{
    internal const uint MmsyserrNoError = 0;
    internal const uint WaveMapper = 0xFFFFFFFF;
    internal const uint CallbackFunction = 0x00030000;
    internal const ushort WaveFormatPcm = 1;
    internal const uint WimData = 0x3C0;
    internal const uint WhdrDone = 0x1;

    // WAVEINCAPS.dwFormats bits: 48 kHz 16-bit mono and 44.1 kHz 16-bit mono.
    internal const uint Format48M16 = 0x02000000;
    internal const uint Format44M16 = 0x00200000;

    internal delegate void WaveInProc(IntPtr hwi, uint uMsg, IntPtr dwInstance, IntPtr dwParam1, IntPtr dwParam2);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct WaveInCaps
    {
        public ushort WMid;
        public ushort WPid;
        public uint VDriverVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string SzPname;
        public uint DwFormats;
        public ushort WChannels;
        public ushort WReserved1;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct WaveFormatEx
    {
        public ushort WFormatTag;
        public ushort NChannels;
        public uint NSamplesPerSec;
        public uint NAvgBytesPerSec;
        public ushort NBlockAlign;
        public ushort WBitsPerSample;
        public ushort CbSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct WaveHdr
    {
        public IntPtr LpData;
        public uint DwBufferLength;
        public uint DwBytesRecorded;
        public IntPtr DwUser;
        public uint DwFlags;
        public uint DwLoops;
        public IntPtr LpNext;
        public IntPtr Reserved;
    }

    [DllImport("winmm.dll")]
    internal static extern uint waveInGetNumDevs();

    [DllImport("winmm.dll", EntryPoint = "waveInGetDevCapsW", CharSet = CharSet.Unicode)]
    internal static extern uint waveInGetDevCaps(UIntPtr uDeviceId, ref WaveInCaps caps, uint size);

    [DllImport("winmm.dll")]
    internal static extern uint waveInOpen(out IntPtr handle, uint uDeviceId, ref WaveFormatEx format, WaveInProc callback, IntPtr instance, uint flags);

    [DllImport("winmm.dll")]
    internal static extern uint waveInPrepareHeader(IntPtr handle, IntPtr header, uint size);

    [DllImport("winmm.dll")]
    internal static extern uint waveInUnprepareHeader(IntPtr handle, IntPtr header, uint size);

    [DllImport("winmm.dll")]
    internal static extern uint waveInAddBuffer(IntPtr handle, IntPtr header, uint size);

    [DllImport("winmm.dll")]
    internal static extern uint waveInStart(IntPtr handle);

    [DllImport("winmm.dll")]
    internal static extern uint waveInStop(IntPtr handle);

    [DllImport("winmm.dll")]
    internal static extern uint waveInReset(IntPtr handle);

    [DllImport("winmm.dll")]
    internal static extern uint waveInClose(IntPtr handle);

    internal static List<(int Index, string Name, uint Formats)> ListDevices()
    {
        var count = (int)waveInGetNumDevs();
        var devices = new List<(int, string, uint)>(count);
        for (var i = 0; i < count; i++)
        {
            var caps = new WaveInCaps();
            var result = waveInGetDevCaps((UIntPtr)(uint)i, ref caps, (uint)Marshal.SizeOf<WaveInCaps>());
            devices.Add((i, result == MmsyserrNoError ? caps.SzPname : $"in:{i}",
                result == MmsyserrNoError ? caps.DwFormats : 0u));
        }
        return devices;
    }

    internal static int FindDeviceIndex(List<(int Index, string Name, uint Formats)> devices, string? match)
    {
        if (devices.Count == 0) return -1;
        if (string.IsNullOrWhiteSpace(match)) return devices[0].Index;
        if (int.TryParse(match, out var numeric) && numeric >= 0 && numeric < devices.Count)
            return devices[numeric].Index;
        foreach (var device in devices)
            if (device.Name.Contains(match, StringComparison.OrdinalIgnoreCase)) return device.Index;
        return -1;
    }
}
