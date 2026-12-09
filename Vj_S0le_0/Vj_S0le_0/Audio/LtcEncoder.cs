using System;
using System.Collections.Generic;

namespace Vj_S0le_0.Audio;

/// <summary>
/// Minimal SMPTE LTC encoder — produces mono float PCM (-1..1) carrying
/// bi-phase-mark timecode, per SMPTE 12M. Exists for smoke/self-test and
/// future "test tone" features; NOT a playback path. Bit layout mirrors
/// <see cref="LtcDecoder"/>: 80 bits = 64 data (LSB-first BCD, user bits
/// zeroed) + 16-bit sync 0x3FFD MSB-first; transition at every cell
/// boundary plus mid-cell for '1' bits.
/// </summary>
public static class LtcEncoder
{
    /// <summary>Renders <paramref name="frameCount"/> consecutive LTC frames
    /// starting at the given timecode into mono PCM at <paramref name="sampleRate"/>.</summary>
    public static float[] Render(int sampleRate, int fps, int hours, int minutes, int seconds, int frames, int frameCount, double amplitude = 0.4)
    {
        var bitPeriod = (double)sampleRate / (fps * 80.0);
        var totalBits = frameCount * 80;
        var len = (int)Math.Ceiling(totalBits * bitPeriod) + 32;
        var pcm = new float[len];

        var transitions = new List<double>(totalBits + totalBits / 2);
        var fpsPerHour = 3600 * fps;
        var fpsPerMinute = 60 * fps;
        var startFrame = ((hours * 60 + minutes) * 60 + seconds) * fps + frames;
        for (var f = 0; f < frameCount; f++)
        {
            // carry frames->seconds->minutes->hours: BCD digits sao 4/3/2 bits,
            // valores >=10 corromperiam flags vizinhos (dfbit/BGF).
            var tc = startFrame + f;
            var word = BuildWord(tc / fpsPerHour, (tc / fpsPerMinute) % 60,
                (tc / fps) % 60, tc % fps, fps);
            for (var b = 0; b < 80; b++)
            {
                var cellStart = (f * 80 + b) * bitPeriod;
                transitions.Add(cellStart);
                if (word[b]) transitions.Add(cellStart + bitPeriod / 2);
            }
        }
        transitions.Sort();

        var level = 1.0f;
        var ti = 0;
        for (var n = 0; n < len; n++)
        {
            while (ti < transitions.Count && transitions[ti] <= n) { level = -level; ti++; }
            pcm[n] = level * (float)amplitude;
        }
        return pcm;
    }

    private static bool[] BuildWord(int hours, int minutes, int seconds, int frames, int fps)
    {
        var bits = new bool[80];
        void Digit(int pos, int value, int width)
        {
            for (var i = 0; i < width; i++) bits[pos + i] = ((value >> i) & 1) != 0;
        }
        Digit(0, frames % 10, 4);
        Digit(8, frames / 10, 2);
        bits[10] = fps == 30;                    // dfbit on 29.97/30 DF
        Digit(16, seconds % 10, 4);
        Digit(24, seconds / 10, 3);
        bits[27] = fps == 25;                    // BGF0 position for 25fps
        Digit(32, minutes % 10, 4);
        Digit(40, minutes / 10, 3);
        bits[43] = fps != 25;                    // BGF0 position for 24/30fps
        Digit(48, hours % 10, 4);
        Digit(56, hours / 10, 2);
        var sync = 0x3FFD;
        for (var i = 0; i < 16; i++) bits[64 + i] = ((sync >> (15 - i)) & 1) != 0;
        return bits;
    }
}
