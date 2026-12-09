using System;

namespace Vj_S0le_0.Audio;

/// <summary>
/// SMPTE LTC (Linear Timecode) decoder — Manchester bi-phase mark audio
/// -> 80-bit LTC words -> hh:mm:ss:ff. Reimplements the standard decode
/// algorithm (transition-gap state machine + sync-word framing, same
/// approach as libltc/x42 but written for this codebase; libltc is LGPL
/// and its bit-exact offsets/API were not needed).
///
/// Wire format (SMPTE 12M): 80 bits per frame = 64 data bits + 16-bit
/// sync word 0x3FFD transmitted MSB-first. Data bits arrive LSB-first
/// per BCD digit, interleaved with user bits we ignore:
///   byte0: frames_units(4) user1(4)
///   byte1: frames_tens(2) drop(1) color(1) user2(4)
///   byte2: secs_units(4)  user3(4)
///   byte3: secs_tens(3)   parity(1) user4(4)
///   byte4: mins_units(4)  user5(4)
///   byte5: mins_tens(3)   bgfb0(1) user6(4)
///   byte6: hours_units(4) user7(4)
///   byte7: hours_tens(2)  bgfb1(1) bgfb2(1) user8(4)
///   byte8-9: sync word
/// fps is NOT unambiguously encoded: 25fps swaps BGFB positions vs the
/// 24/30 family. We expose a heuristic (bit27 set -> 25) plus an
/// operator override; 24 vs 30/29.97 needs the project setting.
/// </summary>
public sealed class LtcDecoder
{
    public const int BitsPerFrame = 80;

    private int _sampleRate = 48000;
    private double _period;          // audio samples per LTC bit (adaptive)
    private double _lmt;             // transition gap that means "full bit"
    private double _min = -0.2, _max = 0.2; // tracked signal extremes
    private bool _hi;                // current comparator state
    private bool _biphasePrev;
    private bool _biphaseState = true;
    private int _cnt;
    private int _bitCnt;
    private int _sync;
    private readonly byte[] _frame = new byte[10];
    private long _samplePos;

    /// <summary>Last successfully decoded frame (null until first sync lock).</summary>
    public LtcSample? LastFrame { get; private set; }
    /// <summary>Stream sample index where the last frame completed.</summary>
    public long LastFrameSample { get; private set; } = -1;
    /// <summary>True while frames keep arriving (caller applies a freshness window).</summary>
    public bool HasLock => LastFrame != null;

    public void Reset(int sampleRate)
    {
        _sampleRate = sampleRate > 0 ? sampleRate : 48000;
        _period = _sampleRate / 2400.0; // assume 30fps until the PLL tracks
        _lmt = _period * 0.75;
        _min = -0.2; _max = 0.2;
        _hi = false;
        _biphasePrev = false;
        _biphaseState = true;
        _cnt = 0; _bitCnt = 0; _sync = 0;
        Array.Clear(_frame, 0, _frame.Length);
        _samplePos = 0;
        LastFrame = null;
        LastFrameSample = -1;
    }

    /// <summary>Feed mono PCM (-1..1). Safe to call with any block size.</summary>
    public void Feed(float[] samples)
    {
        if (samples == null || samples.Length == 0) return;
        if (_sampleRate <= 0) return;
        for (var i = 0; i < samples.Length; i++)
        {
            var s = samples[i];
            Step(s);
            _samplePos++;
        }
    }

    private void Step(float s)
    {
        // Track extremes with a 1/16 decay toward 0 (same envelope idea as
        // the reference decoder — adapts to any LTC level automatically).
        _min -= _min * (1.0 / 16.0);
        _max -= _max * (1.0 / 16.0);
        if (s < _min) _min = s;
        if (s > _max) _max = s;

        var minThr = _min * 0.5;  // center=0: SAMPLE_CENTER - (CENTER-min)*8/16
        var maxThr = _max * 0.5;

        if ((_hi && s > maxThr) || (!_hi && s < minThr))
        {
            if (_cnt > _lmt)
            {
                // Long gap ~= full bit period -> '0' cell boundary pair.
                Decode2();
                Decode2();
            }
            else
            {
                // Short gap ~= half bit -> mid-cell transition of a '1'.
                _cnt *= 2;
                Decode2();
            }

            if (_cnt > _period * 4)
            {
                // Silence gap: parser resyncs on the next sync word.
                _bitCnt = 0;
            }
            else
            {
                _period = (_period * 3.0 + _cnt) / 4.0;
                _lmt = _period * 0.75;
            }
            _cnt = 0;
            _hi = !_hi;
        }
        _cnt++;
    }

    private void Decode2()
    {
        if (_hi == _biphasePrev)
        {
            _biphaseState = true;
            ParseBit(0);
        }
        else
        {
            _biphaseState = !_biphaseState;
            if (_biphaseState) ParseBit(1);
        }
        _biphasePrev = _hi;
    }

    private void ParseBit(int bit)
    {
        if (_bitCnt == 0) Array.Clear(_frame, 0, _frame.Length);

        if (_bitCnt >= BitsPerFrame)
        {
            // Sliding window: shift the 80-bit buffer right one bit so it
            // always holds the most recent 80 received bits.
            for (var k = 0; k < 10; k++)
            {
                var bi = _frame[k];
                var bo = (byte)((bi >> 1) & 0x7F);
                if (k + 1 < 10 && (_frame[k + 1] & 1) != 0) bo |= 0x80;
                _frame[k] = bo;
            }
            _bitCnt--;
        }

        _sync = ((_sync << 1) | (bit != 0 ? 1 : 0)) & 0xFFFF;
        if (bit != 0 && _bitCnt < BitsPerFrame)
            _frame[_bitCnt >> 3] |= (byte)(1 << (_bitCnt & 7));
        _bitCnt++;

        if (_sync == 0x3FFD && _bitCnt == BitsPerFrame)
        {
            Emit();
            _bitCnt = 0;
        }
        // 0xBFFC = reverse-playback sync word: unsupported in v1 (rare).
    }

    private void Emit()
    {
        var f = _frame;
        var sample = new LtcSample
        {
            FrameUnits = f[0] & 0x0F,
            FrameTens = f[1] & 0x03,
            DropFrame = (f[1] & 0x04) != 0,
            ColorFrame = (f[1] & 0x08) != 0,
            SecsUnits = f[2] & 0x0F,
            SecsTens = f[3] & 0x07,
            MinsUnits = f[4] & 0x0F,
            MinsTens = f[5] & 0x07,
            HoursUnits = f[6] & 0x0F,
            HoursTens = f[7] & 0x03,
            Bgfb0 = (f[5] & 0x08) != 0,
            Bgfb1 = (f[7] & 0x04) != 0,
            Bgfb2 = (f[7] & 0x08) != 0,
            Bit27 = (f[3] & 0x08) != 0 // biphase parity / 25fps BGF0 slot
        };

        // fps heuristic: 25fps family parks BGF0 at bit27; the 24/30 family
        // parks it at bit43 (Bgfb0). Operators can override via project.
        sample.FpsHint = sample.Bit27 && !sample.Bgfb0 ? 25 : 30;
        sample.Frames = sample.FrameTens * 10 + sample.FrameUnits;
        sample.Seconds = sample.SecsTens * 10 + sample.SecsUnits;
        sample.Minutes = sample.MinsTens * 10 + sample.MinsUnits;
        sample.Hours = sample.HoursTens * 10 + sample.HoursUnits;
        sample.TimelineSeconds = sample.Hours * 3600.0 + sample.Minutes * 60.0
            + sample.Seconds + sample.Frames / (double)sample.FpsHint;

        LastFrame = sample;
        LastFrameSample = _samplePos;
    }
}

/// <summary>Decoded SMPTE LTC frame (BCD fields unpacked).</summary>
public sealed class LtcSample
{
    public int Hours, Minutes, Seconds, Frames;
    public int FrameUnits, FrameTens, SecsUnits, SecsTens;
    public int MinsUnits, MinsTens, HoursUnits, HoursTens;
    public bool DropFrame, ColorFrame, Bgfb0, Bgfb1, Bgfb2, Bit27;
    /// <summary>25 or 30 — heuristic only; 24/29.97 needs operator override.</summary>
    public int FpsHint;
    /// <summary>hh:mm:ss + ff/fps as a single timeline position in seconds.</summary>
    public double TimelineSeconds;

    public override string ToString()
        => $"{Hours:D2}:{Minutes:D2}:{Seconds:D2}:{Frames:D2}@{FpsHint}fps"
           + (DropFrame ? " DF" : "") + (ColorFrame ? " CF" : "");
}
