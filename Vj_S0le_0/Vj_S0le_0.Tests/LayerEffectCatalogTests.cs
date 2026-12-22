using System.Linq;
using Vj_S0le_0.Generative;
using Xunit;

namespace Vj_S0le_0.Tests;

public class LayerEffectCatalogTests
{
    [Fact]
    public void CatalogCoversEveryModeOnce()
    {
        Assert.Equal(GenerativeModule.Modes.OrderBy(m => m),
            LayerEffectCatalog.Effects.Select(e => e.Mode).OrderBy(m => m));
    }

    [Fact]
    public void DisplayName_ShaderModesShowFxPrefix()
    {
        Assert.Equal("fx: chakana.fs", LayerEffectCatalog.DisplayName("fs:chakana.fs"));
        Assert.Equal("Ruído", LayerEffectCatalog.DisplayName("noise"));
    }

    [Fact]
    public void CatalogEntriesHaveDescriptionsAndContiguousCategories()
    {
        Assert.All(LayerEffectCatalog.Effects, e =>
        {
            Assert.False(string.IsNullOrWhiteSpace(e.Category));
            Assert.False(string.IsNullOrWhiteSpace(e.Description));
        });
        var categories = LayerEffectCatalog.Effects.Select(e => e.Category).ToArray();
        var runs = categories.Where((c, i) => i == 0 || c != categories[i - 1]).ToArray();
        Assert.Equal(runs.Length, runs.Distinct().Count());
    }
}
