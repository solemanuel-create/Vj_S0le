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
}
