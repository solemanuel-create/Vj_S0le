using Vj_S0le_0.Media;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// VideoAudioCore — a janela de PCM do VideoAudioBus é indexada pela posição
/// do arquivo (segundos) × rate do arquivo, com fileRate assinado (ping-pong
/// toca ao contrário; speed consome PCM mais rápido).
/// </summary>
public class VideoAudioCoreTests
{
    private static float[] Ramp(int n)
    {
        var p = new float[n];
        for (var i = 0; i < n; i++) p[i] = i / (float)n;
        return p;
    }

    [Fact]
    public void MixInto_ReadsWindowAtPosition()
    {
        // pcm 1s @1000Hz: sample i vale i/1000. pos=0.5s, fileRate=1,
        // dst 100Hz por 10ms -> src começa em 500 e avança 10 amostras.
        var pcm = Ramp(1000);
        var dst = new float[1]; // 1 sample = 10ms @100Hz
        var fed = VideoAudioCore.MixInto(pcm, 1000, posSec: 0.5, fileRate: 1.0,
            dstRate: 100, dst);
        Assert.Equal(1, fed);
        Assert.Equal(0.5f, dst[0], 3); // src=500 -> pcm[500]=0.5
    }

    [Fact]
    public void MixInto_InterpolatesBetweenSamples()
    {
        var pcm = new[] { 0f, 1f };
        var dst = new float[1];
        // pos tal que src=0.5 -> lerp entre pcm[0] e pcm[1]
        VideoAudioCore.MixInto(pcm, 2, posSec: 0.25, fileRate: 0, dstRate: 1, dst);
        // fileRate=0 retorna 0 — usa rate mínimo não-zero para o teste
        dst[0] = 0;
        VideoAudioCore.MixInto(pcm, 2, posSec: 0.25, fileRate: 0.0001, dstRate: 1, dst);
        Assert.True(dst[0] > 0.4f && dst[0] < 0.6f);
    }

    [Fact]
    public void MixInto_Speed2_ConsumesTwiceAsFast()
    {
        var pcm = Ramp(1000);
        var dst = new float[10]; // 10 samples @1000Hz dst = 10ms
        // fileRate=2: em 10ms de parede o arquivo anda 20ms -> src 500->520
        VideoAudioCore.MixInto(pcm, 1000, 0.5, fileRate: 2.0, dstRate: 1000, dst);
        // último sample: src ~519 -> ~0.519
        Assert.Equal(0.519f, dst[9], 2);
    }

    [Fact]
    public void MixInto_NegativeRate_PlaysBackwards()
    {
        var pcm = new float[1000];
        for (var i = 0; i < pcm.Length; i++) pcm[i] = i < 500 ? 0f : 1f; // degrau em 0.5s
        var dst = new float[1];
        // pos=0.6s andando para trás (fileRate=-1): src=600-1=599 -> lado "1"
        VideoAudioCore.MixInto(pcm, 1000, 0.6, fileRate: -1.0, dstRate: 1000, dst);
        Assert.Equal(1f, dst[0], 3);
        // pos=0.4s para trás: src=399 -> lado "0"
        dst[0] = 0;
        VideoAudioCore.MixInto(pcm, 1000, 0.4, fileRate: -1.0, dstRate: 1000, dst);
        Assert.Equal(0f, dst[0], 3);
    }

    [Fact]
    public void MixInto_OutOfRange_StaysSilent()
    {
        var pcm = Ramp(100);
        var dst = new float[4];
        var fed = VideoAudioCore.MixInto(pcm, 100, posSec: 5.0, fileRate: 1.0, dstRate: 100, dst);
        Assert.Equal(0, fed);
        Assert.All(dst, v => Assert.Equal(0f, v));
    }

    [Fact]
    public void MixInto_ZeroRate_Nothing()
    {
        var pcm = Ramp(100);
        var dst = new float[4];
        Assert.Equal(0, VideoAudioCore.MixInto(pcm, 100, 0.1, fileRate: 0, dstRate: 100, dst));
    }

    [Fact]
    public void MixInto_AccumulatesIntoExisting()
    {
        var pcm = new[] { 0.5f, 0.5f, 0.5f, 0.5f };
        var dst = new float[2] { 0.25f, 0.25f };
        VideoAudioCore.MixInto(pcm, 4, posSec: 0.0, fileRate: 1.0, dstRate: 2, dst);
        // src=0 e 0.5 -> pcm 0.5 cada; acumula sobre 0.25 -> 0.75
        Assert.Equal(0.75f, dst[0], 3);
        Assert.Equal(0.75f, dst[1], 3);
    }
}
