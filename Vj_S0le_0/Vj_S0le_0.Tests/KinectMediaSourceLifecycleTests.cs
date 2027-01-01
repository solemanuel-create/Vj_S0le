using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Xunit;
using Vj_S0le_0.Media;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Regressao de lifecycle do KinectMediaSource sem hardware: os modos
/// sinteticos (kinect:test / kinect:pointcloud3d-test) exercitam Open ->
/// Ready -> frame -> Close pela mesma estrutura de threads e locks do stream
/// real (KFB1). Garante que fonte fechada nao expoe frame, Close/Dispose sao
/// idempotentes e o protocolo documentado em KFB1_PROTOCOL.md fica alinhado
/// com o leitor.
/// </summary>
public class KinectMediaSourceLifecycleTests
{
    private sealed class CollectingLogger : Vj_S0le_0.Core.ILogger
    {
        public void Info(string message) { }
        public void Warn(string message) { }
        public void Error(string message, Exception? ex = null) { }
        public void Debug(string message) { }
    }

    private static bool WaitUntil(Func<bool> cond, int timeoutMs = 4000)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            if (cond()) return true;
            Thread.Sleep(10);
        }
        return cond();
    }

    [Theory]
    [InlineData("kinect:color", "color")]
    [InlineData("kinect://rgb", "color")]
    [InlineData("kinect:ir", "infrared")]
    [InlineData("kinect:bodyindex", "player")]
    [InlineData("kinect:pc3d", "pointcloud3d")]
    [InlineData("kinect:pc3d-test", "pointcloud3d-test")]
    [InlineData("kinect:smoke", "test")]
    public void ParseMode_CoversAliases(string uri, string expected)
        => Assert.Equal(expected, KinectMediaSource.ParseMode(uri));

    [Theory]
    [InlineData("kinect:color:mic", "color", true, false)]
    [InlineData("kinect:pointcloud3d+mic", "pointcloud3d", true, true)]
    [InlineData("kinect:pointcloud3d-test-mic", "pointcloud3d-test", true, true)]
    [InlineData("kinect:color", "color", false, false)]
    [InlineData("kinect:pointcloud3d-test", "pointcloud3d-test", false, true)]
    public void Ctor_StripsMicSuffix_AndKeepsPointCloudFlag(
        string uri, string expectedMode, bool mic, bool pointCloud)
    {
        using var src = new KinectMediaSource("k", uri, new CollectingLogger());
        Assert.Equal(expectedMode, KinectMediaSource.ParseMode(uri.Substring(0, uri.Length - (mic ? 4 : 0))));
        Assert.Equal(mic, src.WantsMic);
        Assert.Equal(mic, src.HasMic);
        Assert.Equal(pointCloud, src.IsPointCloud);
    }

    [Fact]
    public void Unopened_Lifecycle_IsSafe_AndExposesNoFrame()
    {
        using var src = new KinectMediaSource("k", "kinect:test", new CollectingLogger());

        Assert.Equal(MediaSourceState.Unloaded, src.State);
        Assert.Null(src.PixelsBgra);
        Assert.False(src.HasNewFrame);
        Assert.Null(src.ConsumeFrame());
        Assert.False(src.TryGetPointCloudFrame(out var buf, out var count));
        Assert.Null(buf);
        Assert.Equal(0, count);
        Assert.Null(src.PointVerts);
        Assert.Equal(0, src.PointCount);
        Assert.Equal(0, src.Width);
        Assert.Equal(0, src.Height);

        src.Update(0.016);
        Assert.Equal(MediaSourceState.Unloaded, src.State);
        src.Close();
        src.Close();
        src.Dispose();
        Assert.Equal(MediaSourceState.Unloaded, src.State);
    }

    [Fact]
    public void TestMode_Open_PublishesBgraAndMic_ThenCloseZeroesEverything()
    {
        using var src = new KinectMediaSource("k", "kinect:test", new CollectingLogger());
        var pcmSeen = new ManualResetEventSlim(false);
        float[]? pcm = null;
        var rate = 0;
        src.PcmReady += (samples, sr) =>
        {
            if (pcm == null) { pcm = samples; rate = sr; }
            pcmSeen.Set();
        };

        src.Open();
        Assert.True(WaitUntil(() => src.State == MediaSourceState.Ready && src.HasNewFrame),
            "modo teste nao entregou frame Ready");

        Assert.Equal(640, src.Width);
        Assert.Equal(480, src.Height);
        var frame = src.ConsumeFrame();
        Assert.NotNull(frame);
        Assert.Equal(640 * 480 * 4, frame!.Length);
        Assert.Equal(255, frame[3]);
        Assert.Equal(255, frame[frame.Length - 1]);
        Assert.False(src.HasNewFrame);
        Assert.Null(src.ConsumeFrame()); // proximo frame sintetico so apos ~33 ms
        var stats = src.Stats;
        Assert.InRange(stats.Level, 0f, 1f);
        Assert.InRange(stats.Presence, 0f, 1f);

        Assert.True(pcmSeen.Wait(3000), "PcmReady nao disparou no modo teste");
        Assert.NotNull(pcm);
        Assert.Equal(16000, rate);
        Assert.Equal(512, pcm!.Length);
        Assert.Contains(pcm, v => Math.Abs(v) > 0.01f);

        src.Close();
        Assert.Equal(MediaSourceState.Unloaded, src.State);
        Assert.Null(src.PixelsBgra);
        Assert.False(src.HasNewFrame);
        Assert.Null(src.ConsumeFrame());
        Assert.Equal(0, src.Width);
        Assert.Equal(0, src.Height);
        // A thread do test pattern pode estar no meio do calculo quando Close
        // roda; o guard de _stop sob _frameGate impede republicacao tardia.
        Assert.False(WaitUntil(() => src.PixelsBgra != null, 150),
            "Close deixou a thread republicar frame depois do fechamento");
        src.Close();
        src.Dispose();
        Assert.Equal(MediaSourceState.Unloaded, src.State);
    }

    [Fact]
    public void PointCloudTestMode_Open_PublishesValidRecords_ThenCloseZeroes()
    {
        using var src = new KinectMediaSource("k", "kinect:pointcloud3d-test", new CollectingLogger());
        Assert.True(src.IsPointCloud);

        src.Open();
        Assert.True(WaitUntil(() => src.State == MediaSourceState.Ready && src.TryGetPointCloudFrame(out _, out _)),
            "modo pointcloud3d-test nao publicou nuvem");
        Assert.True(src.TryGetPointCloudFrame(out var verts, out var count));
        Assert.NotNull(verts);
        Assert.True(count > 0);
        Assert.True(verts!.Length >= KinectMediaSource.PointRecordOffset + count * KinectMediaSource.PointRecordSize);
        Assert.Equal(count, verts[0] | (verts[1] << 8) | (verts[2] << 16) | (verts[3] << 24));
        var lastRecord = KinectMediaSource.PointRecordOffset + (count - 1) * KinectMediaSource.PointRecordSize;
        Assert.Equal(255, verts[lastRecord + 15]);
        Assert.Equal(count, src.PointCount);
        // A thread sintetica troca o buffer a cada ~33 ms; PointVerts e' uma
        // leitura independente e nao pode ser comparada por identidade com o
        // snapshot de TryGetPointCloudFrame (o contrato admite que leituras
        // separadas caiam em publicacoes diferentes).
        var pv = src.PointVerts;
        Assert.NotNull(pv);
        Assert.Equal(count, pv![0] | (pv[1] << 8) | (pv[2] << 16) | (pv[3] << 24));
        Assert.Equal(640, src.Width);
        Assert.Equal(480, src.Height);
        Assert.Null(src.ConsumeFrame()); // point cloud nao usa o caminho BGRA
        Assert.InRange(src.Stats.Presence, 0f, 1f);

        src.Close();
        Assert.Equal(MediaSourceState.Unloaded, src.State);
        Assert.Null(src.PointVerts);
        Assert.Equal(0, src.PointCount);
        Assert.False(src.TryGetPointCloudFrame(out _, out _));
        Assert.False(WaitUntil(() => src.PointVerts != null, 150),
            "Close deixou a thread republicar nuvem depois do fechamento");
        src.Close();
        src.Dispose();
    }

    [Fact]
    public void Kfb1Protocol_DocumentMatchesReaderLimits()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Vj_S0le_0.slnx")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        var doc = File.ReadAllText(Path.Combine(dir!.FullName, "KFB1_PROTOCOL.md"));
        Assert.Contains("magic", doc);
        Assert.Contains("payloadBytes", doc);
        Assert.Contains("mode=8", doc);
        Assert.Contains("9/10/11", doc);
        Assert.Contains("PointRecordOffset = 4", doc);
        Assert.Contains("PointRecordSize = 16", doc);

        var cs = File.ReadAllText(Path.Combine(dir.FullName, "Vj_S0le_0", "Media", "KinectMediaSource.cs"));
        Assert.Contains("header[4] == 8", cs);
        Assert.Contains("len > 4 * 1024 * 1024", cs);
        Assert.Contains("len > 8 * 1024 * 1024", cs);
        Assert.Contains("w > 4096 || h > 4096 || len <= 0 || len > 64 * 1024 * 1024", cs);
        Assert.Contains("KFB1_PROTOCOL.md", cs);
    }
}
