using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Vj_S0le_0.Generative;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Regressao do modo G precolombian -> Poporo Quimbaya psicodelico
/// fractalizado (2026-12-29, [IA-devin]). Trava o contrato minimo do
/// shader: silhueta do poporo, maquinaria fractal (KIFS + Droste + ecos),
/// todos os parametros/uniforms usados, sem heranca do sapo Moche e bordas
/// de smoothstep sempre crescentes.
/// </summary>
public sealed class PoporoGenerativeTests
{
    private static string Source() => GenerativeModule.SourceForModeName("precolombian") ?? string.Empty;

    [Fact]
    public void PrecolombianModeIsTheQuimbayaPoporoWithFractalMachinery()
    {
        var src = Source();
        Assert.DoesNotContain("frogDist", src);
        Assert.DoesNotContain("chakana(", src);
        Assert.Contains("float poporoDist(vec2 p)", src);
        Assert.Contains("zoom Droste", src);
        Assert.Contains("KIFS", src);
        Assert.Contains("u_bands[i]", src);
        Assert.Contains("u_sig_zone[zi]", src);
        Assert.Contains("gl_FragColor.rgb = applyInputReactivity", src);
    }

    [Theory]
    [InlineData("u_detail")]
    [InlineData("u_color")]
    [InlineData("u_react")]
    [InlineData("u_symmetry")]
    [InlineData("u_scale")]
    [InlineData("u_speed")]
    [InlineData("u_seed")]
    [InlineData("u_trail")]
    [InlineData("u_alpha")]
    [InlineData("u_beat_phase")]
    [InlineData("u_bpm")]
    [InlineData("u_pitch_hz")]
    [InlineData("u_pitch_conf")]
    [InlineData("u_audio_centroid")]
    [InlineData("u_onset")]
    [InlineData("u_sig_energy")]
    [InlineData("u_sig_density")]
    [InlineData("u_sig_speed")]
    [InlineData("u_sig_coherence")]
    [InlineData("u_sig_ambient")]
    [InlineData("u_kinect_cx")]
    [InlineData("u_tracking_cx")]
    [InlineData("u_cam_on")]
    [InlineData("u_video_on")]
    [InlineData("u_depth_on")]
    public void PoporoUsesEveryParameter(string uniform)
    {
        Assert.Contains(uniform, Source());
    }

    [Fact]
    public void PoporoSmoothstepLiteralsAreAscending()
    {
        var rx = new Regex(@"smoothstep\(\s*(-?[0-9]+(?:\.[0-9]+)?)\s*,\s*(-?[0-9]+(?:\.[0-9]+)?)\s*,");
        foreach (Match m in rx.Matches(Source()))
        {
            var a = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            var b = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            Assert.True(a < b, $"smoothstep({a}, {b}, ...) invertido no poporo");
        }
    }

    [Fact]
    public void CatalogShowsThePoporoNameAndDescription()
    {
        Assert.Equal("Poporo Quimbaya", LayerEffectCatalog.DisplayName("precolombian"));
        var fx = LayerEffectCatalog.Effects.Single(e => e.Mode == "precolombian");
        Assert.Contains("poporo", fx.Description, System.StringComparison.OrdinalIgnoreCase);
        Assert.Contains("fractal", fx.Description, System.StringComparison.OrdinalIgnoreCase);
    }
}
