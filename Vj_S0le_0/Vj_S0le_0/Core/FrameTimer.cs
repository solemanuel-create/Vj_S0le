using System;
using System.Diagnostics;

namespace Vj_S0le_0.Core;

public sealed class FrameTimer
{
    private readonly Stopwatch _sw = Stopwatch.StartNew();
    private long _lastTicks;
    private double _accum;
    private int _frames;
    private readonly double _reportInterval;

    public double DeltaTime { get; private set; }
    public double Fps { get; private set; }

    public FrameTimer(double reportIntervalSeconds = 1.0)
    {
        _reportInterval = reportIntervalSeconds;
        _lastTicks = _sw.ElapsedTicks;
    }

    public bool Tick()
    {
        var now = _sw.ElapsedTicks;
        DeltaTime = (now - _lastTicks) / (double)Stopwatch.Frequency;
        _lastTicks = now;
        if (DeltaTime < 0) DeltaTime = 0;
        if (DeltaTime > 0.25) DeltaTime = 0.25; // clamp stalls

        _accum += DeltaTime;
        _frames++;
        if (_accum >= _reportInterval)
        {
            Fps = _frames / _accum;
            _frames = 0;
            _accum = 0;
            return true;
        }
        return false;
    }

    public void Reset()
    {
        _sw.Restart();
        _lastTicks = _sw.ElapsedTicks;
        _accum = 0;
        _frames = 0;
        DeltaTime = 0;
        Fps = 0;
    }
}
