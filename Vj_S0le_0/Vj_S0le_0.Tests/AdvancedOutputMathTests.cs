using Vj_S0le_0.Mapping;
using Vj_S0le_0.Project;
using Xunit;

namespace Vj_S0le_0.Tests;

public class AdvancedOutputMathTests
{
    private static float[] Apply(float[] h, double x, double y)
    {
        var w = h[6] * x + h[7] * y + h[8];
        return new[] { (float)((h[0] * x + h[1] * y + h[2]) / w),
                       (float)((h[3] * x + h[4] * y + h[5]) / w) };
    }

    [Fact]
    public void InverseHomography_MapsNdcBackToUnitQuad()
    {
        // Left-half output quad: NDC x in [-1,0]. The matrix must map screen
        // position -> input UV (the shader's direction), not the forward map.
        var quad = new List<AdvancedPoint>
        {
            new() { X = 0, Y = 0 },
            new() { X = 0.5, Y = 0 },
            new() { X = 0.5, Y = 1 },
            new() { X = 0, Y = 1 },
        };

        Assert.True(AdvancedOutputMath.TryComputeInverseHomography(quad, out var h));

        var center = Apply(h, -0.5, 0.0);
        Assert.Equal(0.5, center[0], 3);
        Assert.Equal(0.5, center[1], 3);

        var topLeft = Apply(h, -1.0, 1.0);
        Assert.Equal(0.0, topLeft[0], 3);
        Assert.Equal(0.0, topLeft[1], 3);

        var bottomRight = Apply(h, 0.0, -1.0);
        Assert.Equal(1.0, bottomRight[0], 3);
        Assert.Equal(1.0, bottomRight[1], 3);
    }

    [Fact]
    public void InverseHomography_FullQuadIsIdentity()
    {
        var quad = AdvancedPoint.UnitSquare();
        Assert.True(AdvancedOutputMath.TryComputeInverseHomography(quad, out var h));

        // NDC (-1,-1) is bottom-left of the screen quad -> UV (0,1).
        var bl = Apply(h, -1.0, -1.0);
        Assert.Equal(0.0, bl[0], 3);
        Assert.Equal(1.0, bl[1], 3);

        var tr = Apply(h, 1.0, 1.0);
        Assert.Equal(1.0, tr[0], 3);
        Assert.Equal(0.0, tr[1], 3);
    }
}
