using Vj_S0le_0.Tracking;
using Xunit;

namespace Vj_S0le_0.Tests;

public class DepthTextureTests
{
    [Fact]
    public void CopiesProximityBottomUpAndResetsAvailability()
    {
        var core = new DepthSignalCore(8, 8);
        var output = new byte[64];
        Assert.False(core.CopyProximityBottomUp(output));
        var bgra = new byte[8 * 8 * 4];
        for (var c = 0; c < 3; c++) bgra[c] = 90;
        core.Update(bgra, 8, 8);
        Assert.True(core.CopyProximityBottomUp(output));
        Assert.Equal(90, output[7 * 8]);
        Assert.Equal(0, output[0]);
        Assert.False(core.CopyProximityBottomUp(new byte[63]));
        var revision = core.Revision;
        core.Reset();
        Assert.True(core.Revision > revision);
        Assert.False(core.CopyProximityBottomUp(output));
    }
}
