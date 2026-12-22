using Vj_S0le_0.Project;
using Xunit;

namespace Vj_S0le_0.Tests;

public class LayerEffectTests
{
    [Fact]
    public void LegacyMode_ConvertsWithoutChangingOriginalSettings()
    {
        var layer = new LayerData { GenMode = "geometry", GenScale = 2, GenOpacity = .35 };
        var fx = Assert.Single(LayerEffect.FromLegacy(layer));
        Assert.Equal("geometry", fx.Mode);
        Assert.Equal(2, fx.Scale);
        Assert.Equal(.35, fx.Opacity);
        Assert.Null(layer.Effects);
    }

    [Fact]
    public void Effects_AreOrderedBoundedAndNormalized()
    {
        var fx = LayerEffect.Normalize(new[] {
            new LayerEffect { Mode = "geometry", Scale = 50, Opacity = -1, Blend = "add" },
            new LayerEffect { Mode = "invalid" },
            new LayerEffect { Mode = "acid", Scale = double.NaN, Blend = "unknown" }
        });
        Assert.Equal(2, fx.Length);
        Assert.Equal("geometry", fx[0].Mode);
        Assert.Equal(4, fx[0].Scale);
        Assert.Equal(0, fx[0].Opacity);
        Assert.Equal("add", fx[0].Blend);
        Assert.Equal("acid", fx[1].Mode);
        Assert.Equal(1, fx[1].Scale);
        Assert.Equal("normal", fx[1].Blend);
    }

    [Fact]
    public void ShaderMode_IsPreservedNormalizedAndOrdered()
    {
        var fx = LayerEffect.Normalize(new[] {
            new LayerEffect { Mode = "fs:chakana.fs", Opacity = 1 },
            new LayerEffect { Mode = "FS:  other.fs  " },
            new LayerEffect { Mode = "fs:" },
            new LayerEffect { Mode = "noise" }
        });
        Assert.Equal(3, fx.Length);
        Assert.Equal("fs:chakana.fs", fx[0].Mode);
        Assert.True(fx[0].IsShader);
        Assert.Equal("chakana.fs", fx[0].ShaderFile);
        Assert.Equal("fs:other.fs", fx[1].Mode);
        Assert.True(fx[1].IsShader);
        Assert.Equal("noise", fx[2].Mode);
        Assert.False(fx[2].IsShader);
    }

    [Fact]
    public void ShaderMode_RoundTripsThroughProjectJson()
    {
        var doc = new ProjectDocument();
        var layer = new LayerData { Effects = new[] { new LayerEffect { Mode = "fs:chakana.fs", Opacity = 1 } } };
        var scene = new SceneData();
        scene.Layers.Add(layer); doc.Scenes.Add(scene);
        var restored = ProjectDocument.FromJson(doc.ToJson());
        var fx = Assert.Single(restored!.Scenes[^1].Layers[0].Effects!);
        Assert.Equal("fs:chakana.fs", fx.Mode);
        Assert.True(fx.IsShader);
    }

    [Fact]
    public void CloneAndProjectRoundTrip_PreserveIndependentChain()
    {
        var doc = new ProjectDocument();
        var layer = new LayerData { Effects = new[] { new LayerEffect { Mode = "acid" } } };
        var draft = layer.Clone();
        draft.Effects![0] = draft.Effects[0] with { Opacity = .1 };
        Assert.Equal(.7, layer.Effects![0].Opacity);
        var scene = new SceneData();
        scene.Layers.Add(layer); doc.Scenes.Add(scene);
        var restored = ProjectDocument.FromJson(doc.ToJson());
        Assert.Equal(layer.Effects[0], restored!.Scenes[^1].Layers[0].Effects![0]);
    }
}
