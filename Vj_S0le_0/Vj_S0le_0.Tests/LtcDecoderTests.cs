using System;
using Vj_S0le_0.Audio;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// LTC decoder round-trip: a spec-faithful encoder (SMPTE 12M bi-phase
/// mark, 80 bits = 64 data + 16-bit sync 0x3FFD MSB-first) generates the
/// audio; the decoder must recover hh:mm:ss:ff. This is the only way to
/// validate without a physical LTC source — Audiosrv is crash-looping on
/// the dev machine, so no real LTC can be captured yet.
/// </summary>
public class LtcDecoderTests
{
    private const int Rate = 48000;

    /// <summary>Builds the 80-bit LTC word in transmission order.</summary>
    private static bool[] BuildWord(int hours, int minutes, int seconds, int frames, int fps)
    {
        var bits = new bool[80];
        void Digit(int pos, int value, int width)
        {
            for (var i = 0; i < width; i++) bits[pos + i] = ((value >> i) & 1) != 0; // LSB first
        }
        var fu = frames % 10; var ft = frames / 10;
        var su = seconds % 10; var st = seconds / 10;
        var mu = minutes % 10; var mt = minutes / 10;
        var hu = hours % 10; var ht = hours / 10;
        Digit(0, fu, 4);            // frame units
        // 4-7 user1 = 0
        Digit(8, ft, 2);            // frame tens
        bits[10] = fps == 30;       // dfbit (29.97 DF)
        // 11 colframe, 12-15 user2
        Digit(16, su, 4);           // secs units
        // 20-23 user3
        Digit(24, st, 3);           // secs tens
        bits[27] = fps == 25;       // BGF0 lives at bit27 on 25fps
        Digit(32, mu, 4);           // mins units
        // 36-39 user5
        Digit(40, mt, 3);           // mins tens
        bits[43] = fps != 25;       // BGF0 at bit43 on 24/30fps family
        Digit(48, hu, 4);           // hours units
        // 52-55 user7
        Digit(56, ht, 2);           // hours tens
        // 58 bgfb1, 59 bgfb2, 60-63 user8
        // sync word 0x3FFD transmitted MSB-first
        var sync = 0x3FFD;
        for (var i = 0; i < 16; i++) bits[64 + i] = ((sync >> (15 - i)) & 1) != 0;
        return bits;
    }

    /// <summary>Renders LTC audio: transition at every cell boundary,
    /// plus mid-cell transition for '1' bits (bi-phase mark).</summary>
    private static float[] Encode(int fps, int hours, int minutes, int seconds, int frames, int frameCount)
    {
        var bitPeriod = (double)Rate / (fps * 80.0);
        var totalBits = frameCount * 80;
        var len = (int)Math.Ceiling(totalBits * bitPeriod) + 64;
        var pcm = new float[len];
        var level = 1.0f;
        var transitions = new System.Collections.Generic.List<double>();
        for (var f = 0; f < frameCount; f++)
        {
            var word = BuildWord(hours, minutes, seconds, frames, fps);
            for (var b = 0; b < 80; b++)
            {
                var cellStart = (f * 80 + b) * bitPeriod;
                transitions.Add(cellStart);                 // boundary: always
                if (word[b]) transitions.Add(cellStart + bitPeriod / 2); // '1': mid-cell
            }
        }
        transitions.Sort();
        var ti = 0;
        var cur = level;
        for (var n = 0; n < len; n++)
        {
            while (ti < transitions.Count && transitions[ti] <= n) { cur = -cur; ti++; }
            pcm[n] = cur * 0.4f;
        }
        return pcm;
    }

    private static LtcSample DecodeOne(int fps, int h, int m, int s, int f, int frames = 40)
    {
        var pcm = Encode(fps, h, m, s, f, frames);
        var dec = new LtcDecoder();
        dec.Reset(Rate);
        // Feed in irregular chunks to prove block-boundary safety.
        var pos = 0;
        var rng = new Random(7);
        while (pos < pcm.Length)
        {
            var n = Math.Min(pcm.Length - pos, 997 + rng.Next(3000));
            var chunk = new float[n];
            Array.Copy(pcm, pos, chunk, 0, n);
            dec.Feed(chunk);
            pos += n;
        }
        Assert.NotNull(dec.LastFrame);
        return dec.LastFrame!;
    }

    [Fact]
    public void Decodes_30fps_timecode()
    {
        var tc = DecodeOne(30, 1, 2, 3, 4);
        Assert.Equal(1, tc.Hours);
        Assert.Equal(2, tc.Minutes);
        Assert.Equal(3, tc.Seconds);
        Assert.Equal(4, tc.Frames);
        Assert.Equal(30, tc.FpsHint);
        Assert.True(tc.DropFrame);
        Assert.Equal(3723.0 + 4.0 / 30.0, tc.TimelineSeconds, 3);
    }

    [Fact]
    public void Decodes_25fps_timecode()
    {
        var tc = DecodeOne(25, 0, 59, 58, 24);
        Assert.Equal(0, tc.Hours);
        Assert.Equal(59, tc.Minutes);
        Assert.Equal(58, tc.Seconds);
        Assert.Equal(24, tc.Frames);
        Assert.Equal(25, tc.FpsHint);
    }

    [Fact]
    public void Decodes_midnight_rollover()
    {
        var tc = DecodeOne(30, 23, 59, 59, 29);
        Assert.Equal(23, tc.Hours);
        Assert.Equal(59, tc.Minutes);
        Assert.Equal(59, tc.Seconds);
        Assert.Equal(29, tc.Frames);
    }

    [Fact]
    public void Shipped_encoder_output_decodes()
    {
        // Guards the smoke path: LtcEncoder (main project) must produce
        // audio the decoder locks onto, same contract as the test encoder.
        var pcm = Vj_S0le_0.Audio.LtcEncoder.Render(Rate, 30, 0, 0, 30, 0, 30);
        var dec = new LtcDecoder();
        dec.Reset(Rate);
        var pos = 0;
        while (pos < pcm.Length)
        {
            var n = Math.Min(8192, pcm.Length - pos);
            var chunk = new float[n];
            Array.Copy(pcm, pos, chunk, 0, n);
            dec.Feed(chunk);
            pos += n;
        }
        Assert.NotNull(dec.LastFrame);
        Assert.Equal(30, dec.LastFrame!.Seconds);
        Assert.True(dec.LastFrame.TimelineSeconds > 30.9);
    }

    [Fact]
    public void Lock_survives_silence_gap()
    {
        var pcm = Encode(30, 0, 0, 5, 0, 30);
        var gap = new float[Rate / 2]; // 500ms of silence
        var tail = new float[Rate / 4];
        var all = new float[pcm.Length + gap.Length + tail.Length];
        Array.Copy(pcm, all, pcm.Length);
        Array.Copy(pcm, 0, all, pcm.Length + gap.Length, Math.Min(pcm.Length, tail.Length));
        var dec = new LtcDecoder();
        dec.Reset(Rate);
        dec.Feed(all);
        Assert.NotNull(dec.LastFrame);
        Assert.Equal(5, dec.LastFrame!.Seconds);
    }
}
