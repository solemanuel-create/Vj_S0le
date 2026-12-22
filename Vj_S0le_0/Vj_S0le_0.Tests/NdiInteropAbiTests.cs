using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Xunit;

namespace Vj_S0le_0.Tests;

public sealed class NdiInteropAbiTests
{
    [Fact]
    public void FindCreateMatchesTheNdiBoolThenPointerPointerAbi()
    {
        var asm = typeof(Vj_S0le_0.Generative.GenerativeModule).Assembly;
        var descriptor = asm.GetType("Vj_S0le_0.Media.NdiInterop+NdiFindCreate", throwOnError: true)!;

        Assert.Equal(IntPtr.Size == 8 ? 24 : 12, Marshal.SizeOf(descriptor));
        Assert.Equal(0, Marshal.OffsetOf(descriptor, "show_local_sources").ToInt32());
        Assert.Equal(IntPtr.Size, Marshal.OffsetOf(descriptor, "p_groups").ToInt32());
        Assert.Equal(IntPtr.Size * 2, Marshal.OffsetOf(descriptor, "p_extra_ips").ToInt32());
        Assert.Equal(typeof(bool), descriptor.GetField("show_local_sources")!.FieldType);
    }

    [Fact]
    public void FinderUsesTheOfficialFieldsAndShowsLocalSources()
    {
        var path = Path.Combine(RepoRoot(), "Vj_S0le_0", "Media", "NdiInterop.cs");
        var source = File.ReadAllText(path);

        Assert.Contains("show_local_sources = true", source);
        Assert.Contains("p_groups = IntPtr.Zero", source);
        Assert.Contains("p_extra_ips = IntPtr.Zero", source);
        Assert.DoesNotContain("allow_loopback_sources", source);
    }

    [Fact]
    public void ReceiveCaptureUsesCallerOwnedFrameStructs()
    {
        var asm = typeof(Vj_S0le_0.Generative.GenerativeModule).Assembly;
        var interop = asm.GetType("Vj_S0le_0.Media.NdiInterop", throwOnError: true)!;
        var video = interop.GetNestedType("NdiVideoFrameV2", BindingFlags.NonPublic)!;
        var audio = interop.GetNestedType("NdiAudioFrameV2", BindingFlags.NonPublic)!;
        var metadata = interop.GetNestedType("NdiMetadataFrame", BindingFlags.NonPublic)!;
        Assert.Equal(IntPtr.Size == 8 ? 72 : 56, Marshal.SizeOf(video));
        Assert.Equal(IntPtr.Size == 8 ? 56 : 36, Marshal.SizeOf(audio));
        Assert.Equal(IntPtr.Size == 8 ? 24 : 16, Marshal.SizeOf(metadata));

        var capture = interop.GetMethod("NDIlib_recv_capture_v2", BindingFlags.Static | BindingFlags.NonPublic)!;
        var parameters = capture.GetParameters();
        Assert.True(parameters[1].ParameterType.IsByRef);
        Assert.True(parameters[2].ParameterType.IsByRef);
        Assert.True(parameters[3].ParameterType.IsByRef);
    }

    [Fact]
    public void SendCreateUsesNativeBoolFields()
    {
        var asm = typeof(Vj_S0le_0.Generative.GenerativeModule).Assembly;
        var descriptor = asm.GetType("Vj_S0le_0.Media.NdiInterop+NdiSendCreate", throwOnError: true)!;
        Assert.Equal(IntPtr.Size == 8 ? 24 : 12, Marshal.SizeOf(descriptor));
        Assert.Equal(IntPtr.Size * 2, Marshal.OffsetOf(descriptor, "clock_video").ToInt32());
        Assert.Equal(IntPtr.Size * 2 + 1, Marshal.OffsetOf(descriptor, "clock_audio").ToInt32());
        Assert.Equal(typeof(bool), descriptor.GetField("clock_video")!.FieldType);
        Assert.Equal(typeof(bool), descriptor.GetField("clock_audio")!.FieldType);
    }

    [Fact]
    public void VideoFourCcUsesNdiLittleEndianCharacterOrder()
    {
        var asm = typeof(Vj_S0le_0.Generative.GenerativeModule).Assembly;
        var interop = asm.GetType("Vj_S0le_0.Media.NdiInterop", throwOnError: true)!;
        Assert.Equal(unchecked((int)0x41524742), (int)interop.GetField("FourCC_BGRA", BindingFlags.Static | BindingFlags.NonPublic)!.GetRawConstantValue()!);
        Assert.Equal(unchecked((int)0x58524742), (int)interop.GetField("FourCC_BGRX", BindingFlags.Static | BindingFlags.NonPublic)!.GetRawConstantValue()!);
    }

    [Fact]
    public void ReceiveLoopPassesFrameStructsToNdiAndFreesThemAfterCopy()
    {
        var path = Path.Combine(RepoRoot(), "Vj_S0le_0", "Media", "NdiMediaSource.cs");
        var source = File.ReadAllText(path);

        Assert.Contains("ref video, ref audio, ref metadata", source);
        Assert.Contains("OnVideoFrame(ref video)", source);
        Assert.Contains("RecvFreeVideo(_recv, ref video)", source);
        Assert.Contains("RecvFreeAudio(_recv, ref frame)", source);
        Assert.DoesNotContain("PtrToStructure<NdiInterop.NdiVideoFrameV2>", source);
        Assert.Contains("SourceDiscoveryTimeoutMs = 15000", source);
        Assert.Contains("discovery.ElapsedMilliseconds < SourceDiscoveryTimeoutMs", source);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Vj_S0le_0.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Vj_S0le_0.slnx not found");
    }
}
