using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Vj_S0le_0.Media;

/// <summary>
/// Thin P/Invoke layer over the NDI SDK runtime (Processing.NDI.Lib.x64.dll),
/// which ships with "NDI 6 Tools/Runtime" on the operator machine. Struct
/// layouts mirror Processing.NDI.structs.h — the video frame is 72 bytes on
/// x64 (verified against the public SDK header).
/// </summary>
internal static class NdiInterop
{
    private const string Lib = "Processing.NDI.Lib.x64";

    // NDIlib_send_timecode_synthesize — let the SDK generate timecodes.
    internal const long TimecodeSynthesize = long.MaxValue;

    internal const int FourCC_BGRA = unchecked((int)0x41524742); // NDI_LIB_FOURCC('B','G','R','A')
    internal const int FourCC_BGRX = unchecked((int)0x58524742); // NDI_LIB_FOURCC('B','G','R','X')
    internal const int FrameTypeNone = 0;
    internal const int FrameTypeVideo = 1;
    internal const int FrameTypeAudio = 2;
    internal const int FrameTypeMetadata = 3;
    internal const int FrameTypeError = 4;

    [StructLayout(LayoutKind.Sequential)]
    internal struct NdiSource
    {
        public IntPtr p_ndi_name;   // "MACHINE (SOURCE)" UTF8
        public IntPtr p_url_name;   // network address UTF8
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NdiVideoFrameV2
    {
        public int xres;
        public int yres;
        public int FourCC;
        public int frame_rate_N;
        public int frame_rate_D;
        public float picture_aspect_ratio;
        public int frame_format_type;
        public long timecode;
        public IntPtr p_data;
        public int line_stride_in_bytes;
        public IntPtr p_metadata;
        public long timestamp;
    }

    /// <summary>
    /// NDIlib_audio_frame_v2_t (NDI Advanced SDK, public header): planar
    /// 32-bit float (FLTP) — channel c lives at p_data + c*channel_stride.
    /// Layout verified against Processing.NDI.structs.h / ndi-sys bindings.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct NdiAudioFrameV2
    {
        public int sample_rate;
        public int no_channels;
        public int no_samples;
        public long timecode;
        public IntPtr p_data;
        public int channel_stride_in_bytes;
        public IntPtr p_metadata;
        public long timestamp;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NdiMetadataFrame
    {
        public int length;
        public long timecode;
        public IntPtr p_data;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NdiFindCreate
    {
        // ABI of NDIlib_find_create_t (Processing.NDI.Find.h): bool first,
        // followed by two pointers. bool must marshal as one byte or every
        // pointer is at the wrong offset and find_create_v2 can AV.
        [MarshalAs(UnmanagedType.I1)] public bool show_local_sources;
        public IntPtr p_groups;    // NULL = all groups
        public IntPtr p_extra_ips; // NULL = use the configured discovery list
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NdiSendCreate
    {
        public IntPtr p_ndi_name;
        public IntPtr p_groups;
        [MarshalAs(UnmanagedType.I1)] public bool clock_video;
        [MarshalAs(UnmanagedType.I1)] public bool clock_audio;
    }

    static NdiInterop()
    {
        // Resolve the native lib without requiring it next to the exe: the
        // NDI 6 installer keeps it under Program Files, not on PATH.
        NativeLibrary.SetDllImportResolver(typeof(NdiInterop).Assembly, Resolve);
    }

    private static IntPtr Resolve(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (!libraryName.StartsWith(Lib, StringComparison.OrdinalIgnoreCase)) return IntPtr.Zero;
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, Lib + ".dll"),
            Path.Combine(AppContext.BaseDirectory, "x64", Lib + ".dll"),
            @"C:\Program Files\NDI\NDI 6 Tools\Runtime\" + Lib + ".dll",
            @"C:\Program Files\NDI\NDI 6 Runtime\v6\" + Lib + ".dll",
            @"C:\Program Files\NDI\NDI 6 Runtime\v5\" + Lib + ".dll",
            @"C:\Program Files (x86)\NDI\NDI 6 Tools\Runtime\" + Lib + ".dll",
        };
        foreach (var path in candidates)
            if (File.Exists(path))
                return NativeLibrary.Load(path);
        return IntPtr.Zero;
    }

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern bool NDIlib_initialize();

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void NDIlib_destroy();

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern IntPtr NDIlib_find_create_v2(ref NdiFindCreate p_create_settings);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void NDIlib_find_destroy(IntPtr p_instance);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern bool NDIlib_find_wait_for_sources(IntPtr p_instance, uint timeout_in_ms);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern IntPtr NDIlib_find_get_current_sources(IntPtr p_instance, out uint p_no_sources);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern IntPtr NDIlib_recv_create_v3(IntPtr p_create_settings);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void NDIlib_recv_destroy(IntPtr p_instance);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void NDIlib_recv_connect(IntPtr p_instance, IntPtr p_src, IntPtr p_groups, uint timeout_in_ms);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void NDIlib_recv_disconnect(IntPtr p_instance);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int NDIlib_recv_capture_v2(IntPtr p_instance,
        ref NdiVideoFrameV2 p_video_data, ref NdiAudioFrameV2 p_audio_data,
        ref NdiMetadataFrame p_metadata, uint timeout_in_ms);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void NDIlib_recv_free_video_v2(IntPtr p_instance, ref NdiVideoFrameV2 p_video_data);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void NDIlib_recv_free_audio_v2(IntPtr p_instance, ref NdiAudioFrameV2 p_audio_data);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void NDIlib_recv_free_metadata(IntPtr p_instance, ref NdiMetadataFrame p_metadata);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern IntPtr NDIlib_send_create(ref NdiSendCreate p_create_settings);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void NDIlib_send_destroy(IntPtr p_instance);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void NDIlib_send_send_video_v2(IntPtr p_instance, ref NdiVideoFrameV2 p_video_data);

    /// <summary>Process-wide init; the SDK is refcounted internally per instance.</summary>
    internal static bool Initialize()
    {
        try { return NDIlib_initialize(); }
        catch (DllNotFoundException) { return false; }
        catch (EntryPointNotFoundException) { return false; }
        catch (BadImageFormatException) { return false; }
    }

    internal static string? Utf8(IntPtr ptr)
    {
        if (ptr == IntPtr.Zero) return null;
        try { return Marshal.PtrToStringUTF8(ptr); }
        catch { return null; }
    }

    internal static IntPtr Utf8ToPtr(string? s)
    {
        if (string.IsNullOrEmpty(s)) return IntPtr.Zero;
        var bytes = Encoding.UTF8.GetBytes(s + "\0");
        var ptr = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, ptr, bytes.Length);
        return ptr;
    }

    /// <summary>Finder that also allows same-machine sources (NDI Test Patterns, Studio Monitor).</summary>
    internal static IntPtr CreateFinder()
    {
        var create = new NdiFindCreate
        {
            show_local_sources = true,
            p_groups = IntPtr.Zero,
            p_extra_ips = IntPtr.Zero
        };
        return NDIlib_find_create_v2(ref create);
    }

    internal static void FindDestroy(IntPtr finder)
    {
        if (finder != IntPtr.Zero) NDIlib_find_destroy(finder);
    }

    internal static void FindWaitForSources(IntPtr finder, uint timeoutMs) =>
        NDIlib_find_wait_for_sources(finder, timeoutMs);

    /// <summary>Current sources as (pointer into the finder array, display name).</summary>
    internal static List<(IntPtr Ptr, string Name)> GetCurrentSources(IntPtr finder)
    {
        var list = new List<(IntPtr, string)>();
        var arr = NDIlib_find_get_current_sources(finder, out var count);
        if (arr == IntPtr.Zero || count == 0) return list;
        var stride = Marshal.SizeOf<NdiSource>();
        for (uint i = 0; i < count; i++)
        {
            var ptr = arr + (int)(i * stride);
            var s = Marshal.PtrToStructure<NdiSource>(ptr);
            list.Add((ptr, Utf8(s.p_ndi_name) ?? ""));
        }
        return list;
    }

    internal static IntPtr RecvCreate() => NDIlib_recv_create_v3(IntPtr.Zero);

    internal static void RecvConnect(IntPtr recv, IntPtr source, uint timeoutMs) =>
        NDIlib_recv_connect(recv, source, IntPtr.Zero, timeoutMs);

    internal static int RecvCapture(IntPtr recv, ref NdiVideoFrameV2 video,
        ref NdiAudioFrameV2 audio, ref NdiMetadataFrame metadata, uint timeoutMs) =>
        NDIlib_recv_capture_v2(recv, ref video, ref audio, ref metadata, timeoutMs);

    internal static void RecvFreeVideo(IntPtr recv, ref NdiVideoFrameV2 frame) => NDIlib_recv_free_video_v2(recv, ref frame);
    internal static void RecvFreeAudio(IntPtr recv, ref NdiAudioFrameV2 frame) => NDIlib_recv_free_audio_v2(recv, ref frame);
    internal static void RecvFreeMetadata(IntPtr recv, ref NdiMetadataFrame frame) => NDIlib_recv_free_metadata(recv, ref frame);
    internal static void RecvDisconnect(IntPtr recv) => NDIlib_recv_disconnect(recv);
    internal static void RecvDestroy(IntPtr recv)
    {
        if (recv != IntPtr.Zero) NDIlib_recv_destroy(recv);
    }

    internal static IntPtr SendCreate(string name)
    {
        var namePtr = Utf8ToPtr(name);
        var create = new NdiSendCreate
        {
            p_ndi_name = namePtr,
            p_groups = IntPtr.Zero,
            clock_video = true,
            clock_audio = true
        };
        var send = NDIlib_send_create(ref create);
        if (namePtr != IntPtr.Zero) Marshal.FreeHGlobal(namePtr);
        return send;
    }

    internal static void SendDestroy(IntPtr send)
    {
        if (send != IntPtr.Zero) NDIlib_send_destroy(send);
    }

    /// <summary>
    /// Blocking discovery used by the picker and smoke paths. Returns
    /// (ndi_name, url_name) pairs; empty when nothing answers in timeoutMs.
    /// </summary>
    internal static List<(string Name, string Url)> FindSources(uint timeoutMs = 3000)
    {
        var result = new List<(string, string)>();
        var create = new NdiFindCreate
        {
            show_local_sources = true,
            p_groups = IntPtr.Zero,
            p_extra_ips = IntPtr.Zero
        };
        var finder = IntPtr.Zero;
        try
        {
            finder = NDIlib_find_create_v2(ref create);
            if (finder == IntPtr.Zero) return result;
            NDIlib_find_wait_for_sources(finder, timeoutMs);
            var arr = NDIlib_find_get_current_sources(finder, out var count);
            if (arr == IntPtr.Zero || count == 0) return result;
            var stride = Marshal.SizeOf<NdiSource>();
            for (uint i = 0; i < count; i++)
            {
                var s = Marshal.PtrToStructure<NdiSource>(arr + (int)(i * stride));
                var name = Utf8(s.p_ndi_name) ?? "";
                var url = Utf8(s.p_url_name) ?? "";
                if (name.Length > 0) result.Add((name, url));
            }
        }
        catch { }
        finally
        {
            if (finder != IntPtr.Zero) NDIlib_find_destroy(finder);
        }
        return result;
    }
}
