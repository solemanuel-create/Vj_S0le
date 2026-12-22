namespace Vj_S0le_0.Tracking;

/// <summary>
/// Adaptive low-pass filter for normalized hand coordinates. Reduces jitter
/// while stationary and raises its cutoff as motion speeds up.
/// </summary>
public sealed class OneEuroFilter
{
    private const double MinCutoff = 1.5;
    private const double Beta = 5.0;
    private const double DerivativeCutoff = 1.0;
    private bool _initialized;
    private double _previousRaw;
    private double _filteredValue;
    private double _filteredDerivative;

    public double Filter(double value, double deltaSeconds)
    {
        if (!_initialized || !double.IsFinite(value))
        {
            _initialized = double.IsFinite(value);
            _previousRaw = value;
            _filteredValue = value;
            _filteredDerivative = 0;
            return value;
        }

        var dt = Math.Clamp(deltaSeconds, 1.0 / 240.0, 0.1);
        var derivative = (value - _previousRaw) / dt;
        _previousRaw = value;
        _filteredDerivative = LowPass(derivative, _filteredDerivative,
            Alpha(dt, DerivativeCutoff));
        var cutoff = MinCutoff + Beta * Math.Abs(_filteredDerivative);
        _filteredValue = LowPass(value, _filteredValue, Alpha(dt, cutoff));
        return _filteredValue;
    }

    public void Reset()
    {
        _initialized = false;
        _previousRaw = 0;
        _filteredValue = 0;
        _filteredDerivative = 0;
    }

    private static double LowPass(double value, double previous, double alpha)
        => alpha * value + (1 - alpha) * previous;

    private static double Alpha(double dt, double cutoff)
    {
        var tau = 1 / (2 * Math.PI * cutoff);
        return 1 / (1 + tau / dt);
    }
}
