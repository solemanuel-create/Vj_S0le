using System;
using System.IO;
using Xunit;
using Vj_S0le_0.Media;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato do pipeline de point cloud 3D (KFB1 modes 9/10): bridge emite
/// registros XYZ+RGB crus, KinectMediaSource parseia para o buffer de
/// pontos e o renderer desenha via GL_POINTS. Garante que as três pontas
/// do protocolo fiquem alinhadas — um drift silencioso aqui renderizaria
/// pontos corrompidos sem erro.
/// </summary>
public class KinectPointCloudContractTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Vj_S0le_0.slnx")))
            dir = dir.Parent;
        return dir?.FullName
            ?? throw new DirectoryNotFoundException("Vj_S0le_0.slnx not found above " + AppContext.BaseDirectory);
    }

    private static string ReadRepo(string rel)
        => File.ReadAllText(Path.Combine(RepoRoot(), rel));

    // ---------- ParseMode / LabelForMode ----------

    [Theory]
    [InlineData("kinect:pointcloud3d", "pointcloud3d")]
    [InlineData("kinect:pointcloud-3d", "pointcloud3d")]
    [InlineData("kinect:pc3d", "pointcloud3d")]
    [InlineData("kinect:pointcloud3d-depth", "pointcloud3d-depth")]
    [InlineData("kinect:pointcloud3d-ir", "pointcloud3d-ir")]
    [InlineData("kinect:pc3d-depth", "pointcloud3d-depth")]
    public void ParseMode_MapsGpuPointCloudUris(string uri, string expected)
        => Assert.Equal(expected, KinectMediaSource.ParseMode(uri));

    [Theory]
    [InlineData("pointcloud3d")]
    [InlineData("pointcloud3d-depth")]
    public void LabelForMode_CoversGpuModes(string mode)
        => Assert.False(string.IsNullOrWhiteSpace(KinectMediaSource.LabelForMode(mode)));

    [Fact]
    public void PointCloudTestMode_UsesTheDedicatedGpuRendererWithoutHardware()
    {
        Assert.Equal("pointcloud3d-test", KinectMediaSource.ParseMode("kinect:pointcloud3d-test"));
        var cs = ReadRepo(Path.Combine("Vj_S0le_0", "Media", "KinectMediaSource.cs"));
        Assert.Contains("StartTestPointCloud()", cs);
        Assert.Contains("_pointVerts = verts; _pointCount = points.Count", cs);
        Assert.Contains("pointcloud3d-test", cs);
        var media = ReadRepo(Path.Combine("Vj_S0le_0", "Media", "MediaModule.cs"));
        Assert.Contains("ParseMode(uri), \"pointcloud3d-test\"", media);
    }

    // ---------- Bridge C++ emits mode 9/10 ----------

    [Fact]
    public void Bridge_ParsesGpuPointCloudModes()
    {
        var cpp = ReadRepo(Path.Combine("KinectBridge", "main.cpp"));
        Assert.Contains("pointcloud3d-depth", cpp);
        Assert.Contains("return 9", cpp);
        Assert.Contains("return 10", cpp);
        Assert.Contains("return 11", cpp);
        // 16B record layout must match KinectMediaSource.PointRecordSize.
        Assert.Contains("f32 x,y,z", cpp);
    }

    [Fact]
    public void Bridge_PointPacket_IsCountPlusFixedRecords()
    {
        var cpp = ReadRepo(Path.Combine("KinectBridge", "main.cpp"));
        var mid = cpp.IndexOf("else if (mid == 9 || mid == 10 || mid == 11)", StringComparison.Ordinal);
        Assert.True(mid >= 0, "point-cloud emit branch not found");
        var tail = cpp.Substring(mid, Math.Min(12000, cpp.Length - mid));
        Assert.Contains("pointBuf.size() != need", tail); // reuse buffer, no per-frame zero-fill when stable
        Assert.Contains("record[12] = r", tail);            // direct fixed-stride writes
        Assert.Contains("const size_t payload = 4 + (size_t)count * 16;", tail);
        Assert.Contains("NuiImageGetColorPixelCoordinatesFromDepthPixelAtResolution", cpp);
        Assert.Contains("mid == 9 || mid == 10 || mid == 11", tail);
        Assert.Contains("NUI_IMAGE_TYPE_COLOR_INFRARED", cpp);
        Assert.Contains("playerSamples >= 64", tail);
        Assert.Contains("s.player == 0) continue;", tail);
        Assert.Contains("b = g = r = value", tail);
        Assert.Contains("b = g = r = value", tail);
        Assert.Contains("NuiSkeletonGetNextFrame(0, &skeletonFrame)", tail);
        Assert.Contains("sk.SkeletonPositions[ji]", tail);
        Assert.Contains("mid == 5 || mid == 9 || mid == 10 || mid == 11", cpp);
        Assert.Contains("writeFrame((uint8_t)mid, 640, 480", tail);
    }

    [Fact]
    public void Bridge_FillsPackedDepth_And_ColorCoords_Before_PointEmit()
    {
        // Regressão 2026-12-26: packedDepth e colorCoordinates eram lidos
        // vazios (UB) — o unproject e o mapa depth->color produziam
        // coordenadas/cores inválidas e os modos 9/11 caíam no fallback
        // monocromático. O fill tem que preceder o loop de emissão.
        var cpp = ReadRepo(Path.Combine("KinectBridge", "main.cpp"));
        var mid = cpp.IndexOf("else if (mid == 9 || mid == 10 || mid == 11)", StringComparison.Ordinal);
        Assert.True(mid >= 0);
        var tail = cpp.Substring(mid, Math.Min(20000, cpp.Length - mid));
        var fill = tail.IndexOf("packedDepth[i] = (USHORT)", StringComparison.Ordinal);
        var map = tail.IndexOf("NuiImageGetColorPixelCoordinateFrameFromDepthPixelFrameAtResolution", StringComparison.Ordinal);
        var emit = tail.IndexOf("record[12] = r", StringComparison.Ordinal);
        Assert.True(fill >= 0, "packedDepth nunca era preenchido");
        Assert.True(map >= 0, "frame mapper depth->color nunca era chamado");
        Assert.True(emit >= 0);
        Assert.True(fill < emit && map < emit, "fill deve preceder o loop de emissão");
        // Modo 11 (IR) deve consumir o frame IR — não cair no depth mono.
        Assert.Contains("mid == 11", tail);
        Assert.Contains("colorBgra[idx+1]", tail);
    }

    // ---------- C# reader routes packets 9/10 ----------

    [Fact]
    public void Reader_RoutesPointPacketsAwayFromBgraPath()
    {
        var cs = ReadRepo(Path.Combine("Vj_S0le_0", "Media", "KinectMediaSource.cs"));
        Assert.Contains("header[4] == 9 || header[4] == 10", cs);
        Assert.Contains("DeliverPoints(pb, len)", cs);
    }

    [Fact]
    public void PointBuffer_ExposesRecordLayoutContract()
    {
        // Renderer assumes: u32 count prefix + N x 16B (f32 xyz + u8 rgba).
        Assert.Equal(4, KinectMediaSource.PointRecordOffset);
        Assert.Equal(16, KinectMediaSource.PointRecordSize);
        var cs = ReadRepo(Path.Combine("Vj_S0le_0", "Media", "KinectMediaSource.cs"));
        Assert.Contains("BitConverter.ToSingle(v, o)", cs);   // xyz as f32
        Assert.Contains("_pointVerts = verts", cs);
        Assert.Contains("TryGetPointCloudFrame", cs);
        Assert.Contains("if (len == need) verts = pb", cs);
    }

    // ---------- Renderer draws GL_POINTS inside layer quad ----------

    [Fact]
    public void Renderer_DedicatedPointCloudPath()
    {
        var cs = ReadRepo(Path.Combine("Vj_S0le_0", "Render", "RenderModule.PointCloud.cs"))
            + "\n" + ReadRepo(Path.Combine("Vj_S0le_0", "ShaderLibrary", "PointCloud", "pointcloud.vert"))
            + "\n" + ReadRepo(Path.Combine("Vj_S0le_0", "ShaderLibrary", "PointCloud", "pointcloud.fsh"));
        Assert.Contains("gl.DrawArrays(OpenGL.GL_POINTS", cs);
        Assert.Contains("gl_Vertex", cs);
        Assert.Contains("gl_PointSize", cs);
        Assert.Contains("gl_PointCoord", cs);
        Assert.Contains("1.0 - smoothstep(0.35, 1.0, r)", cs);
        Assert.Contains("GL_PROGRAM_POINT_SIZE", cs);
        Assert.Contains("GL_POINT_SPRITE", cs);
        Assert.DoesNotContain("smoothstep(1.0, 0.35, r)", cs);
        Assert.Contains("PcSizeNearPx", cs);
        Assert.Contains("PcSizeFarPx", cs);
        Assert.Contains("u_audio_low", cs);
        Assert.Contains("u_audio_mid", cs);
        Assert.Contains("u_audio_high", cs);
        Assert.Contains("u_beat", cs);
        Assert.Contains("u_level", cs);
        Assert.Contains("u_centroid", cs);
        Assert.Contains("u_beat_phase", cs);
        Assert.Contains("_audio.Envelope", cs);
        Assert.Contains("_audio.Centroid", cs);
        Assert.Contains("_audio.BeatPhase", cs);
        Assert.Contains("p.x += wave * grain", cs);
        Assert.Contains("KinectMediaSource.PointRecordOffset", cs);
        Assert.Contains("pcs.TryGetPointCloudFrame", cs);
        Assert.Contains("DrawPointCloudWireGrid", cs);
        Assert.Contains("GL_LINES", cs);
        // Índices do grid chegam a 76799 — ushort estourava e ligava os
        // pontos do terço inferior da nuvem no vértice errado.
        Assert.Contains("GL_UNSIGNED_INT", cs);
        Assert.DoesNotContain("GL_UNSIGNED_SHORT", cs);
        // Fumaça do microfone: uniforms u_smoke/u_smoke_onset no shader e
        // canal dedicado MicLevel/MicOnset no source (não mistura no bus).
        Assert.Contains("u_smoke", cs);
        Assert.Contains("u_smoke_onset", cs);
        Assert.Contains("vSmoke", cs);
        Assert.Contains("kmic.MicLevel", cs);
        Assert.Contains("kmic.MicOnset", cs);
        Assert.Contains("kmic.HasMic", cs);
        Assert.Contains("u_sprite", cs);

        var ui = ReadRepo(Path.Combine("Vj_S0le_0", "MainWindow.Kinect.cs"));
        Assert.Contains("RefreshKinectSourceStatus", ui);
        Assert.Contains("sem imagem:", ui);
        Assert.DoesNotContain("Text = \"ao vivo: \" + label", ui);
    }

    [Fact]
    public void DrawLayer_RoutesPointCloudSources()
    {
        var cs = ReadRepo(Path.Combine("Vj_S0le_0", "Render", "RenderModule.MediaDraw.cs"));
        Assert.Contains("pcs.IsPointCloud", cs);
        Assert.Contains("DrawKinectPointCloud(gl, src, pcs, alpha, data)", cs);
    }

    // ---------- 2D sources (webcam/NDI) synthesize point clouds ----------

    [Fact]
    public void PointCloudSynth_EmitsKfb1Layout()
    {
        var synth = ReadRepo(Path.Combine("Vj_S0le_0", "Media", "PointCloudSynth.cs"));
        Assert.Contains("GridW = 320", synth);
        Assert.Contains("GridH = 240", synth);
        Assert.Contains("RecordSize = 16", synth);
        Assert.Contains("HeaderSize = 4", synth);
        // Depth-from-luma must stay inside the renderer's near/far window.
        Assert.Contains("ZNear = 0.85f", synth);
        Assert.Contains("ZFar = 4.40f", synth);
        Assert.Contains("WriteF32", synth);
    }

    [Fact]
    public void Webcam_ParsesPointcloudSuffix_AndStripsDeviceSpec()
    {
        var cs = ReadRepo(Path.Combine("Vj_S0le_0", "Media", "WebcamMediaSource.cs"));
        Assert.Contains(":pointcloud", cs);
        Assert.Contains("_deviceSpec", cs);
        Assert.Contains("PointCloudSynth.Fill", cs);
        Assert.Contains("IPointCloudSource", cs);
        Assert.Contains("TryGetPointCloudFrame", cs);
    }

    [Fact]
    public void Ndi_ParsesPointcloudSuffix_AndStripsWantedName()
    {
        var cs = ReadRepo(Path.Combine("Vj_S0le_0", "Media", "NdiMediaSource.cs"));
        Assert.Contains(":pointcloud", cs);
        Assert.Contains("PointCloudSynth.Fill", cs);
        Assert.Contains("IPointCloudSource", cs);
        Assert.Contains("TryGetPointCloudFrame", cs);
    }

    [Fact]
    public void Ui_HasPointCloudPickToggle_ForWebcamAndNdi()
    {
        var xaml = ReadRepo(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));
        Assert.Contains("PointCloudPickBtn", xaml);
        var cam = ReadRepo(Path.Combine("Vj_S0le_0", "MainWindow.Camera.cs"));
        Assert.Contains("_pointCloudPick", cam);
        Assert.Contains(":pointcloud", cam);
        var ndi = ReadRepo(Path.Combine("Vj_S0le_0", "MainWindow.Ndi.cs"));
        Assert.Contains(":pointcloud", ndi);
    }

    // ---------- UI exposes both modes ----------

    [Fact]
    public void Xaml_HasButtonsForGpuPointCloudModes()
    {
        var xaml = ReadRepo(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));
        Assert.Contains("Tag=\"pointcloud3d\"", xaml);
        Assert.Contains("Tag=\"pointcloud3d-depth\"", xaml);
        Assert.Contains("Tag=\"pointcloud3d-ir\"", xaml);
    }
}
