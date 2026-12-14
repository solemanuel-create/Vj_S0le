using System.Linq;
using Vj_S0le_0.Lighting;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Regressao: o teste FIXO antigo ligava os 7 canais em 255, ativando
/// strobe/macro em ParLeds de 7 canais. Referencias em REFERENCES.md.
/// </summary>
public class DmxFixtureProfileTests
{
    [Fact]
    public void ConstValues_Rgb7_LeavesEffectChannelsOff()
    {
        var values = DmxFixtureProfiles.ConstValues("RGB7", 7);

        Assert.Equal(new[] { 255, 255, 255, 255, 0, 0, 0 }, values);
    }

    [Fact]
    public void ConstValues_Rgb7B_TurnsOnRgbAndDimmerOnly()
    {
        // Perfil OFL/Stairville: R,G,B,Macro,Speed/Strobe,Mode,Dimmer.
        var values = DmxFixtureProfiles.ConstValues("RGB7B", 7);

        Assert.Equal(new[] { 255, 255, 255, 0, 0, 0, 255 }, values);
    }

    [Fact]
    public void ConstValues_NeverSetsStrobeOrMacroTo255()
    {
        // RGB7: ch5-7 = Strobe/Macro/Speed. RGB7B: ch4-6 = Macro/Strobe/Mode
        // e ch7 = Dimmer (que deve ficar em 255).
        foreach (var effect in new[] { 4, 5, 6 })
            Assert.Equal(0, DmxFixtureProfiles.ConstValues("RGB7", 7)[effect]);
        foreach (var effect in new[] { 3, 4, 5 })
            Assert.Equal(0, DmxFixtureProfiles.ConstValues("RGB7B", 7)[effect]);
    }

    [Fact]
    public void NormalizeMode_LegacyRgbWith7Channels_BecomesRgb7()
    {
        Assert.Equal("RGB7", DmxFixtureProfiles.NormalizeMode("RGB", 7));
        Assert.Equal("RGB7B", DmxFixtureProfiles.NormalizeMode("RGB7_ALT", 7));
    }

    [Fact]
    public void AudioPatches_Rgb7_HaveConstDimAndEffectsOff()
    {
        var patches = DmxFixtureProfiles.AudioPatches("RGB7", 7);

        Assert.Equal(7, patches.Count);
        Assert.Equal("const", patches[0].Source);
        Assert.Equal(255, patches[0].OutMax); // Dim ON
        Assert.Equal("audio.low", patches[1].Source);
        Assert.Equal("audio.mid", patches[2].Source);
        Assert.Equal("audio.high", patches[3].Source);
        Assert.All(patches.Skip(4), p => Assert.Equal(0, p.OutMax)); // Strobe/Macro/Speed OFF
    }
}
