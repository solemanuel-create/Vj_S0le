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

    // WAVEINCAPS.dwFormats: as flags de formato vivem em AudioCaptureFormat
    // (publico + testado), que e' a fonte unica da verdade. As duas flags
    // que o projeto usava aqui antes estavam erradas — 0x02000000 e'
    // WAVE_FORMAT_16S16 (stereo 44.1k) e 0x00200000 e' WAVE_FORMAT_1S16
    // (stereo 11k) —, entao a checagem de capacidade nunca casava com
    // nenhum device e a taxa vivia num fallback fixo de 48000 Hz.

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

    // --- Windows Audio service (Audiosrv) health ---
    // waveInGetNumDevs()==0 is ambiguous: "no capture devices" vs "the Windows
    // Audio service is stopped/crash-looping", which silently kills ALL
    // capture — including the Kinect USB Audio endpoint and the Kinect SDK
    // audio DMO (ProcessOutput -> ERROR_NOT_FOUND). Diagnose explicitly.
    internal enum ServiceState { Unknown, Running, Stopped, Other }

    [StructLayout(LayoutKind.Sequential)]
    private struct ServiceStatus
    {
        public uint DwServiceType;
        public uint DwCurrentState;
        public uint DwControlsAccepted;
        public uint DwWin32ExitCode;
        public uint DwServiceSpecificExitCode;
        public uint DwCheckPoint;
        public uint DwWaitHint;
    }

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr OpenSCManagerW(string? machineName, string? databaseName, uint desiredAccess);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr OpenServiceW(IntPtr scmHandle, string serviceName, uint desiredAccess);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool QueryServiceStatus(IntPtr serviceHandle, out ServiceStatus status);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool CloseServiceHandle(IntPtr handle);

    private const uint ScManagerConnect = 0x0001;
    private const uint ServiceQueryStatus = 0x0004;

    internal static ServiceState WindowsAudioServiceState()
    {
        var scm = OpenSCManagerW(null, null, ScManagerConnect);
        if (scm == IntPtr.Zero) return ServiceState.Unknown;
        try
        {
            var svc = OpenServiceW(scm, "Audiosrv", ServiceQueryStatus);
            if (svc == IntPtr.Zero) return ServiceState.Unknown;
            try
            {
                if (!QueryServiceStatus(svc, out var st)) return ServiceState.Unknown;
                return st.DwCurrentState switch
                {
                    4 => ServiceState.Running,   // SERVICE_RUNNING
                    1 => ServiceState.Stopped,   // SERVICE_STOPPED
                    _ => ServiceState.Other,
                };
            }
            finally { CloseServiceHandle(svc); }
        }
        finally { CloseServiceHandle(scm); }
    }

    /// <summary>
    /// Lista os devices de captura MME. <paramref name="Channels"/> e' o
    /// wChannels do WAVEINCAPS (canais que o device anuncia) e
    /// <paramref name="Formats"/> o dwFormats (bits de formato suportados).
    /// </summary>
    internal static List<(int Index, string Name, uint Formats, ushort Channels)> ListDevices()
    {
        var count = (int)waveInGetNumDevs();
        var devices = new List<(int, string, uint, ushort)>(count);
        for (var i = 0; i < count; i++)
        {
            var caps = new WaveInCaps();
            var result = waveInGetDevCaps((UIntPtr)(uint)i, ref caps, (uint)Marshal.SizeOf<WaveInCaps>());
            devices.Add((i, result == MmsyserrNoError ? caps.SzPname : $"in:{i}",
                result == MmsyserrNoError ? caps.DwFormats : 0u,
                result == MmsyserrNoError ? caps.WChannels : (ushort)0));
        }
        return devices;
    }

    internal static int FindDeviceIndex(List<(int Index, string Name, uint Formats, ushort Channels)> devices, string? match)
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
