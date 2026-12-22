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
    [InlineData("kinect:pc3d-depth", "pointcloud3d-depth")]
    public void ParseMode_MapsGpuPointCloudUris(string uri, string expected)
        => Assert.Equal(expected, KinectMediaSource.ParseMode(uri));

    [Theory]
    [InlineData("pointcloud3d")]
    [InlineData("pointcloud3d-depth")]
    public void LabelForMode_CoversGpuModes(string mode)
        => Assert.False(string.IsNullOrWhiteSpace(KinectMediaSource.LabelForMode(mode)));

    // ---------- Bridge C++ emits mode 9/10 ----------

    [Fact]
    public void Bridge_ParsesGpuPointCloudModes()
    {
        var cpp = ReadRepo(Path.Combine("KinectBridge", "main.cpp"));
        Assert.Contains("pointcloud3d-depth", cpp);
        Assert.Contains("return 9", cpp);
        Assert.Contains("return 10", cpp);
        // 16B record layout must match KinectMediaSource.PointRecordSize.
        Assert.Contains("f32 x,y,z + u8 r,g,b,pad", cpp);
    }

    [Fact]
    public void Bridge_PointPacket_IsCountPlusFixedRecords()
    {
        var cpp = ReadRepo(Path.Combine("KinectBridge", "main.cpp"));
        var mid = cpp.IndexOf("mid == 9 || mid == 10", StringComparison.Ordinal);
        Assert.True(mid >= 0, "point-cloud emit branch not found");
        var tail = cpp.Substring(mid, Math.Min(4000, cpp.Length - mid));
        Assert.Contains("pts.resize(4, 0)", tail);          // u32 count placeholder
        Assert.Contains("(pts.size() - 4) / 16", tail);     // 16B records
        Assert.Contains("writeFrame((uint8_t)mid, 640, 480", tail);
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
    }

    // ---------- Renderer draws GL_POINTS inside layer quad ----------

    [Fact]
    public void Renderer_DedicatedPointCloudPath()
    {
        var cs = ReadRepo(Path.Combine("Vj_S0le_0", "Render", "RenderModule.PointCloud.cs"));
        Assert.Contains("gl.DrawArrays(OpenGL.GL_POINTS", cs);
        Assert.Contains("gl_Vertex", cs);
        Assert.Contains("gl_PointSize", cs);
        Assert.Contains("gl_PointCoord", cs);
        Assert.Contains("KinectMediaSource.PointRecordOffset", cs);
    }

    [Fact]
    public void DrawLayer_RoutesPointCloudSources()
    {
        var cs = ReadRepo(Path.Combine("Vj_S0le_0", "Render", "RenderModule.MediaDraw.cs"));
        Assert.Contains("ksrc.IsPointCloud", cs);
        Assert.Contains("DrawKinectPointCloud(gl, ksrc, alpha, data)", cs);
    }

    // ---------- UI exposes both modes ----------

    [Fact]
    public void Xaml_HasButtonsForGpuPointCloudModes()
    {
        var xaml = ReadRepo(Path.Combine("Vj_S0le_0", "MainWindow.xaml"));
        Assert.Contains("Tag=\"pointcloud3d\"", xaml);
        Assert.Contains("Tag=\"pointcloud3d-depth\"", xaml);
    }
}
