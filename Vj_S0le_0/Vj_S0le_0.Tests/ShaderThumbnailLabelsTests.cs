using Vj_S0le_0.Shaders;
using Xunit;

namespace Vj_S0le_0.Tests;

public sealed class ShaderThumbnailLabelsTests
{
    [Theory]
    [InlineData("isf-gradient.isf", "Isf gradient")]
    [InlineData("pack/audio_rings.fs", "Audio rings")]
    [InlineData("pack\\fractal-warp.frag", "Fractal warp")]
    public void TitleUsesFileNameInsteadOfLongMetadata(string file, string expected)
        => Assert.Equal(expected, ShaderThumbnailLabels.Title(file));
}
