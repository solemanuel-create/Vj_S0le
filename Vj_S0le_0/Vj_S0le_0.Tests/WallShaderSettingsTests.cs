using Vj_S0le_0.Project;
using Xunit;

namespace Vj_S0le_0.Tests;

public class WallShaderSettingsTests
{
    [Fact]
    public void ProjectRoundTrip_PreservesIndependentWallShaders()
    {
        var project = new ProjectDocument();
        project.Wall.Quadrants = true;
        project.Wall.Shaders = new() { "plasma.fs", "tunnel.fs", WallSettings.NoShader, "" };
        var restored = ProjectDocument.FromJson(project.ToJson());
        Assert.NotNull(restored);
        Assert.True(restored!.Wall.Quadrants);
        Assert.Equal(project.Wall.Shaders, restored.Wall.Shaders);
    }

    [Fact]
    public void LegacyWall_DefaultsToGlobalShader()
    {
        var wall = new WallSettings();
        Assert.Empty(wall.Shaders);
    }

    [Theory]
    [InlineData(-1, 0, true)]
    [InlineData(-1, 1, false)]
    [InlineData(2, 0, false)]
    [InlineData(2, 2, true)]
    [InlineData(2, 3, false)]
    [InlineData(-1, 4, false)]
    public void VisibleAreas_RespectEnabledAndSolo(int solo, int index, bool expected)
    {
        var wall = new WallSettings { SoloCell = solo, CellEnabled = new() { true, false, true, true } };
        Assert.Equal(expected, wall.IsCellVisible(index));
    }

    [Fact]
    public void RoundTrip_PreservesSourcesAndVisibility()
    {
        var doc = new ProjectDocument();
        doc.Wall.Sources = new() { "webcam:HD User Facing", WallSettings.EmptySource, "", "media/test.mp4" };
        doc.Wall.CellEnabled = new() { true, false, true, true };
        doc.Wall.SoloCell = 2;
        var back = ProjectDocument.FromJson(doc.ToJson())!;
        Assert.Equal(doc.Wall.Sources, back.Wall.Sources);
        Assert.Equal(doc.Wall.CellEnabled, back.Wall.CellEnabled);
        Assert.Equal(2, back.Wall.SoloCell);
    }
}
