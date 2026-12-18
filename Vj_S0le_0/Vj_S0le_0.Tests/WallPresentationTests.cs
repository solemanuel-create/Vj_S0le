using Vj_S0le_0.Project;
using Xunit;

namespace Vj_S0le_0.Tests;

public class WallPresentationTests
{
    [Theory]
    [InlineData(false, false, false, true, false)]
    [InlineData(false, false, true, true, true)]
    [InlineData(false, true, true, true, true)]
    [InlineData(true, true, true, false, true)]
    [InlineData(true, false, false, false, false)]
    public void WallToggleKeepsExistingOutput(bool mosaic, bool external, bool target, bool nextMosaic, bool nextExternal)
        => Assert.Equal(new WallPresentation(nextMosaic, nextExternal), new WallPresentation(mosaic, external).ToggleMosaic(target));

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FullscreenTogglePreservesMosaic(bool mosaic, bool external)
    {
        var state = new WallPresentation(mosaic, external);
        Assert.Equal(new WallPresentation(mosaic, !external), state.ToggleFullscreen());
        Assert.Equal(state, state.ToggleFullscreen().ToggleFullscreen());
    }
}
