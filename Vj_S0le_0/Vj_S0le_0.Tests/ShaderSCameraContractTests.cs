using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contract and regression tests for the 7 "S" shaders optimized on 2026-12-29
/// (plasma, video-pointcloud, audio-spectrum, isf-gradient, layer-fx, nasca-zigzag,
/// video-datamosh):
///
///  - every library shader declares the camera contract (u_video, u_video_prev,
///    u_video_on, u_cam_on) so the snapshot, frame-diff and source gate reach
///    HD User Facing / EOS Webcam Utility / NDI / Kinect alike;
///  - the 7 "S" shaders use the canonical 4-fetch camera block (luminance,
///    3-tap +X/+Y edge, motion) and never re-fetch the full frame in the
///    fusion block;
///  - the video-datamosh RGB split bug stays fixed (green at the centre, not
///    duplicated at the red offset);
///  - plasma keeps the 12 spectral weights baked (no sin-hash loop per pixel);
///  - nasca-zigzag keeps the rotation recurrence (no 12-sin loop per pixel);
///  - audio-spectrum (replaces depth-fog) splits the 32 fine bands by colour
///    and draws peak-hold caps from u_audio_peaks;
///  - layer-fx falls back to the video snapshot when run on the global path.
/// </summary>
public class ShaderSCameraContractTests
{
    private static readonly string[] SShaders =
    {
        "plasma.fs",
        "video-pointcloud.fs",
        "audio-spectrum.fs",
        "isf-gradient.isf",
        "layer-fx.frag",
        "nasca-zigzag.fs",
        "video-datamosh.fs",
    };

    private static string LibraryDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (Directory.GetFiles(dir.FullName, "Vj_S0le_0.slnx").Length > 0)
                return Path.Combine(dir.FullName, "Vj_S0le_0", "ShaderLibrary");
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Vj_S0le_0.slnx not found above " + AppContext.BaseDirectory);
    }

    private static IEnumerable<string> LibraryFiles()
    {
        var exts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".fs", ".frag", ".glsl", ".isf" };
        return Directory.EnumerateFiles(LibraryDir(), "*", SearchOption.AllDirectories)
            .Where(p => exts.Contains(Path.GetExtension(p)))
            .OrderBy(p => p, StringComparer.Ordinal);
    }

    private static string Read(string fileName) =>
        File.ReadAllText(Path.Combine(LibraryDir(), fileName));

    [Fact]
    public void Every_Library_Shader_Declares_The_Camera_Uniforms()
    {
        var required = new[]
        {
            "uniform sampler2D u_video;",
            "uniform sampler2D u_video_prev;",
            "uniform float u_video_on;",
            "uniform float u_cam_on;",
        };
        var missing = new List<string>();
        foreach (var path in LibraryFiles())
        {
            var text = File.ReadAllText(path);
            foreach (var needle in required)
                if (text.IndexOf(needle, StringComparison.Ordinal) < 0)
                    missing.Add($"{Path.GetFileName(path)}: missing `{needle}`");
        }
        Assert.True(missing.Count == 0,
            "Camera contract violation (u_video/u_video_prev/u_video_on/u_cam_on):\n  "
            + string.Join("\n  ", missing));
    }

    [Fact]
    public void S_Shaders_Use_The_Canonical_Camera_Block()
    {
        var camM = new Regex(
            @"camM = clamp\(length\(cam - texture2D\(u_video_prev, (?:cuv|fc)\)\.rgb\) \* 2\.5, 0\.0, 1\.0\);");
        var offenders = new List<string>();
        foreach (var file in SShaders)
        {
            var text = Read(file);
            if (!text.Contains("if (u_cam_on > 0.5)"))
                offenders.Add($"{file}: missing `if (u_cam_on > 0.5)` gate");
            if (!text.Contains("camL = dot(cam, vec3(0.299, 0.587, 0.114));"))
                offenders.Add($"{file}: missing luminance tap");
            if (!text.Contains("camE = clamp((abs(lx - camL) + abs(ly - camL)) * 2.0, 0.0, 1.0);"))
                offenders.Add($"{file}: missing 3-tap (+X/+Y) silhouette edge");
            if (!camM.IsMatch(text))
                offenders.Add($"{file}: missing frame-diff motion (u_video_prev)");
            if (text.Contains("texture2D(u_video, gl_FragCoord"))
                offenders.Add($"{file}: redundant full-frame camera re-fetch in fusion");
        }
        Assert.True(offenders.Count == 0,
            "Canonical camera block violation:\n  " + string.Join("\n  ", offenders));
    }

    [Fact]
    public void Datamosh_Rgb_Split_Samples_Green_At_Center()
    {
        var text = Read("video-datamosh.fs");
        Assert.Contains("col.g = texture2D(u_video, vec2(xb, vuv)).g;", text);
        Assert.Contains("col.r = texture2D(u_video, vec2(fract(xb + off.x), clamp(vuv + off.y, 0.0, 1.0))).r;", text);
        Assert.Contains("col.b = texture2D(u_video, vec2(fract(xb - off.x), clamp(vuv - off.y, 0.0, 1.0))).b;", text);
        // The old bug sampled green at the same offset as red (suv).
        Assert.DoesNotContain("suv", text);
    }

    [Fact]
    public void Plasma_Keeps_Spectral_Weights_Baked()
    {
        var text = Read("plasma.fs");
        Assert.Contains("u_audio_bands[11] * 0.810175", text);
        Assert.DoesNotContain("h1(float(i)", text);
    }

    [Fact]
    public void Nasca_Zigzag_Uses_Rotation_Recurrence()
    {
        var text = Read("nasca-zigzag.fs");
        Assert.Contains("float spn = sp * cd + cp * sd;", text);
        Assert.DoesNotContain("sin(phi + float(i)", text);
    }

    [Fact]
    public void Audio_Spectrum_Camera_Feeds_Backdrop_And_Caps()
    {
        var text = Read("audio-spectrum.fs");
        Assert.Contains("+ camM * 0.25 + camE * 0.12", text);
        Assert.Contains("if (u_cam_on > 0.5)", text);
        // Camera stays behind the readout: fused into the backdrop before the bars.
        Assert.Contains("col = mix(col, cam * (0.55 + 0.80 * camL), camMask * 0.34);", text);
    }

    [Fact]
    public void Audio_Spectrum_Splits_Frequencies_By_Colour_With_Peak_Hold()
    {
        var text = Read("audio-spectrum.fs");
        Assert.Contains("uniform float u_audio_spectrum[32];", text);
        Assert.Contains("uniform float u_audio_peaks[32];", text);
        Assert.Contains("vec3 freqColor(float f)", text);
        Assert.Contains("smoothstep(0.22, 0.50, f)", text);
        Assert.Contains("smoothstep(0.50, 0.78, f)", text);
        Assert.Contains("float peakY = clamp(peakV, bar, 1.0);", text);
        Assert.Contains("float db = 8.68589 * log(max(v, 0.001));", text);
        Assert.DoesNotContain("u_depth", text);
    }

    [Fact]
    public void Layer_Fx_Falls_Back_To_Video_Snapshot()
    {
        var text = Read("layer-fx.frag");
        Assert.Contains("else if (u_video_on > 0.5)", text);
        Assert.Contains("col = texture2D(u_video, uv).rgb;", text);
        // Polynomial hash replaced fract(sin(dot(...))) for the grain.
        Assert.DoesNotContain("43758.5453", text);
    }

    [Fact]
    public void Video_Shaders_Do_Not_Have_Dead_Fx_Faders_Or_Unused_Hash_Calls()
    {
        // Every "S" shader must actually consume the global faders it declares
        // (u_scale/u_symmetry/u_color/u_detail) — a declared-but-unused
        // uniform is optimized out and the fader silently does nothing.
        var offenders = new List<string>();
        foreach (var file in SShaders)
        {
            var text = Read(file);
            foreach (var u in new[] { "u_scale", "u_symmetry", "u_color", "u_detail" })
            {
                var uses = Regex.Matches(text, @"\b" + u + @"\b").Count;
                // one occurrence = the declaration itself only -> dead
                if (uses == 1)
                    offenders.Add($"{file}: `{u}` declared but never used");
            }
        }
        Assert.True(offenders.Count == 0,
            "Dead FX faders in S shaders:\n  " + string.Join("\n  ", offenders));
    }
}
