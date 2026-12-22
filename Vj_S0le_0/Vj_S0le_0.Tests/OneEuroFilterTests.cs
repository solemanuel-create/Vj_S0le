using Vj_S0le_0.Tracking;
using Xunit;

namespace Vj_S0le_0.Tests;

public sealed class OneEuroFilterTests
{
    [Fact]
    public void StationaryJitter_IsReduced()
    {
        var filter = new OneEuroFilter();
        var samples = new[] { 0.50, 0.51, 0.49, 0.505, 0.495, 0.51, 0.49 };
        var filtered = samples.Select(x => filter.Filter(x, 1.0 / 30.0)).ToArray();
        var inputRange = samples.Max() - samples.Min();
        var outputRange = filtered[^5..].Max() - filtered[^5..].Min();
        Assert.True(outputRange < inputRange * 0.7,
            $"Expected less stationary jitter: input={inputRange}, output={outputRange}");
    }

    [Fact]
    public void FastMotion_RaisesCutoffAndTracksStep()
    {
        var filter = new OneEuroFilter();
        filter.Filter(0.2, 1.0 / 30.0);
        var fast = filter.Filter(0.4, 1.0 / 30.0);
        Assert.InRange(fast, 0.28, 0.4);
    }

    [Fact]
    public void Reset_UsesNextSampleAsNewOrigin()
    {
        var filter = new OneEuroFilter();
        filter.Filter(0.1, 1.0 / 30.0);
        filter.Filter(0.9, 1.0 / 30.0);
        filter.Reset();
        Assert.Equal(0.75, filter.Filter(0.75, 1.0 / 30.0), 6);
    }
}
