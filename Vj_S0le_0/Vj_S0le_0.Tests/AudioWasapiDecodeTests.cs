using System;
using NAudio.Wave;
using Vj_S0le_0.Audio;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato do decode WASAPI shared-mode (interleaved nativo -> mono float).
/// O endpoint tipicamente entrega IEEE float32, mas PCM16/24/32 e stereo
/// aparecem em devices legados — o funil _pending/FFT/LTC depende desse
/// decode estavel. Extraido de AudioModule.OnWasapiData (P1-8).
/// </summary>
public class AudioWasapiDecodeTests
{
    private static byte[] Floats(params float[] samples)
    {
        var buf = new byte[samples.Length * 4];
        for (var i = 0; i < samples.Length; i++)
            BitConverter.GetBytes(samples[i]).CopyTo(buf, i * 4);
        return buf;
    }

    private static byte[] Int16s(params short[] samples)
    {
        var buf = new byte[samples.Length * 2];
        for (var i = 0; i < samples.Length; i++)
            BitConverter.GetBytes(samples[i]).CopyTo(buf, i * 2);
        return buf;
    }

    [Fact]
    public void Float32_Stereo_DownmixesToMono()
    {
        // L=1.0 R=-1.0 -> 0 ; L=R=0.5 -> 0.5
        var mono = AudioWasapiDecode.ToMono(Floats(1f, -1f, 0.5f, 0.5f),
            WaveFormatEncoding.IeeeFloat, 32, 2, 1024);
        Assert.Equal(2, mono.Length);
        Assert.Equal(0f, mono[0], 5);
        Assert.Equal(0.5f, mono[1], 5);
    }

    [Fact]
    public void Float32_Mono_PassesThrough()
    {
        var mono = AudioWasapiDecode.ToMono(Floats(0.25f, -0.5f),
            WaveFormatEncoding.IeeeFloat, 32, 1, 1024);
        Assert.Equal(new[] { 0.25f, -0.5f }, mono);
    }

    [Fact]
    public void Pcm16_Stereo_DownmixesAndScales()
    {
        // 16384/32768 = 0.5 ; -16384/32768 = -0.5 -> media = 0
        var mono = AudioWasapiDecode.ToMono(Int16s(16384, -16384, 16384, -16384),
            WaveFormatEncoding.Pcm, 16, 2, 1024);
        Assert.Equal(2, mono.Length);
        Assert.Equal(0f, mono[0], 5);
        Assert.Equal(0f, mono[1], 5);
    }

    [Fact]
    public void Pcm24_SignedDecodes()
    {
        // 24-bit little-endian: 0x800000 = -8388608/8388608 = -1.0 ; 0x7FFFFF ~ +1.0
        var buf = new byte[] { 0x00, 0x00, 0x80, 0xFF, 0xFF, 0x7F };
        var mono = AudioWasapiDecode.ToMono(buf, WaveFormatEncoding.Pcm, 24, 1, 1024);
        Assert.Equal(2, mono.Length);
        Assert.Equal(-1f, mono[0], 4);
        Assert.Equal(0.9999998f, mono[1], 4);
    }

    [Fact]
    public void Pcm32_ScalesByInt32Max()
    {
        var buf = new byte[8];
        BitConverter.GetBytes(int.MaxValue).CopyTo(buf, 0);
        BitConverter.GetBytes(int.MinValue).CopyTo(buf, 4);
        var mono = AudioWasapiDecode.ToMono(buf, WaveFormatEncoding.Pcm, 32, 1, 1024);
        Assert.Equal(2, mono.Length);
        Assert.Equal(0.999999999f, mono[0], 6);
        Assert.Equal(-1f, mono[1], 6);
    }

    [Fact]
    public void IncompleteTrailingFrame_IsDropped()
    {
        // 5 bytes com stereo float32 (8 B/frame) -> 0 frames completos
        var mono = AudioWasapiDecode.ToMono(new byte[5], WaveFormatEncoding.IeeeFloat, 32, 2, 1024);
        Assert.Empty(mono);
    }

    [Fact]
    public void MaxFrames_CapsOutput()
    {
        var mono = AudioWasapiDecode.ToMono(Floats(0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.6f),
            WaveFormatEncoding.IeeeFloat, 32, 1, 2);
        Assert.Equal(2, mono.Length);
        Assert.Equal(0.1f, mono[0], 5);
        Assert.Equal(0.2f, mono[1], 5);
    }

    [Fact]
    public void UnknownEncoding_ReturnsZeros_NotThrow()
    {
        // ADPCM 16-bit: encoding nao suportado -> zeros por frame (8 B / 2 B = 4 frames)
        var mono = AudioWasapiDecode.ToMono(Floats(1f, 1f),
            WaveFormatEncoding.DviAdpcm, 16, 1, 1024);
        Assert.Equal(4, mono.Length);
        Assert.All(mono, s => Assert.Equal(0f, s));
    }

    [Fact]
    public void EmptyOrInvalid_ReturnsEmpty()
    {
        Assert.Empty(AudioWasapiDecode.ToMono(ReadOnlySpan<byte>.Empty,
            WaveFormatEncoding.IeeeFloat, 32, 2, 1024));
        Assert.Empty(AudioWasapiDecode.ToMono(Floats(1f),
            WaveFormatEncoding.IeeeFloat, 32, 2, 0));
        Assert.Empty(AudioWasapiDecode.ToMono(Floats(1f),
            WaveFormatEncoding.IeeeFloat, 32, 0, 1024));
    }
}
