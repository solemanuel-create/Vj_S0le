using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Pins the audio-reactive uniform contract so every shipped shader (and any
/// new ones added to <c>ShaderLibrary/</c>) declares the three symbolic
/// uniforms the renderer sets every frame:
///
///   uniform float u_audio_symmetry;
///   uniform float u_audio_scale;
///   uniform float u_audio_speed;
///
/// Without these declarations the GL linker would optimise the uniforms out
/// (they have no effect in shader code), and the shader would compile but
/// render the same flat look it had before this feature. The test exists so
/// adding a new shader without the contract fails the build, not silently
/// disables audio reactivity.
/// </summary>
public class ShaderUniformContractTests
{
    private static readonly string[] RequiredUniforms =
    {
        "u_audio_symmetry",
        "u_audio_scale",
        "u_audio_speed",
        "u_audio_burst",
        "u_audio_amp",
        "u_audio_hue",
        "u_audio_bands[12]",
    };

    /// <summary>
    /// Walks up to the repo root (the folder holding <c>Vj_S0le_0.slnx</c>)
    /// and returns every <c>.fs</c>/<c>.glsl</c>/<c>.frag</c>/<c>.isf</c>
    /// under <c>Vj_S0le_0/Vj_S0le_0/ShaderLibrary/</c>.
    /// </summary>
    private static IEnumerable<string> ShaderLibraryFiles()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (Directory.GetFiles(dir.FullName, "Vj_S0le_0.slnx").Length > 0)
                break;
            dir = dir.Parent;
        }
        if (dir == null)
            throw new DirectoryNotFoundException("Vj_S0le_0.slnx not found above " + AppContext.BaseDirectory);

        var lib = Path.Combine(dir.FullName, "Vj_S0le_0", "ShaderLibrary");
        if (!Directory.Exists(lib))
            yield break;

        var extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".fs", ".frag", ".glsl", ".isf" };

        foreach (var file in Directory.EnumerateFiles(lib, "*", SearchOption.AllDirectories)
                                       .OrderBy(p => p, StringComparer.Ordinal))
        {
            if (extensions.Contains(Path.GetExtension(file)))
                yield return file;
        }
    }

    [Fact]
    public void Library_Has_At_Least_One_Shader()
    {
        // Guard so an empty library surfaces as a clear test failure rather
        // than a silently-vacuous "all shaders have the contract" pass.
        Assert.NotEmpty(ShaderLibraryFiles());
    }

    [Fact]
    public void Every_Shader_Declares_The_Three_Audio_Reactive_Uniforms()
    {
        var missing = new List<string>();
        foreach (var path in ShaderLibraryFiles())
        {
            var text = File.ReadAllText(path);
            var name = Path.GetRelativePath(RepoRoot(), path).Replace('\\', '/');
            foreach (var u in RequiredUniforms)
            {
                // `uniform float u_audio_symmetry;` — match the declaration
                // form, not bare identifier occurrences inside shader code
                // (which would always be true since the renderer sets it).
                var needle = $"uniform float {u};";
                if (text.IndexOf(needle, StringComparison.Ordinal) < 0)
                    missing.Add($"{name}: missing `{needle}`");
            }
        }
        Assert.True(missing.Count == 0,
            "Shader contract violation. Every shader must declare the three " +
            "audio-reactive uniforms the renderer sets:\n  " +
            string.Join("\n  ", missing));
    }

    /// <summary>
    /// Pins the body-reactive uniform contract (2026-12-22): every shipped
    /// shader must declare <c>u_kinect_presence</c> and
    /// <c>u_tracking_presence</c> so movement captured by the Kinect (depth /
    /// skeleton bridge) or hand OSC reaches the shader. The renderer writes
    /// both every frame; a shader that does not declare them silently ignores
    /// the performer — the exact "Kinect does nothing" failure mode.
    /// </summary>
    [Fact]
    public void Every_Shader_Declares_Kinect_And_Tracking_Presence()
    {
        var required = new[] { "u_kinect_presence", "u_tracking_presence" };
        var missing = new List<string>();
        foreach (var path in ShaderLibraryFiles())
        {
            var text = File.ReadAllText(path);
            var name = Path.GetRelativePath(RepoRoot(), path).Replace('\\', '/');
            foreach (var u in required)
            {
                var needle = $"uniform float {u};";
                if (text.IndexOf(needle, StringComparison.Ordinal) < 0)
                    missing.Add($"{name}: missing `{needle}`");
            }
        }
        Assert.True(missing.Count == 0,
            "Body-reactive contract violation. Every shader must declare the " +
            "kinect/tracking presence uniforms the renderer sets:\n  " +
            string.Join("\n  ", missing));
    }

    /// <summary>
    /// Regression for the audio-rings.fs compile failure: GLSL has no nested
    /// functions, so a signature+body indented inside <c>main()</c> is a hard
    /// <c>'{' : syntax error</c> on the GPU driver. Catches the class of bug
    /// without needing a GL context in CI.
    /// </summary>
    [Fact]
    public void No_Shader_Defines_Functions_Inside_Main()
    {
        var offenders = new List<string>();
        foreach (var path in ShaderLibraryFiles())
        {
            var lines = File.ReadAllLines(path);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                // Indented type+name+(...) — a function signature. Top-level
                // (column 0) definitions are legal GLSL.
                if (line.Length == 0 || !char.IsWhiteSpace(line[0])) continue;
                var t = line.TrimStart();
                var m = System.Text.RegularExpressions.Regex.Match(
                    t, @"^(?:vec[234]|float|int|bool|void|mat[234])\s+[A-Za-z_]\w*\s*\(.*\)\s*\{?\s*$");
                if (!m.Success) continue;
                var hasBody = line.Contains('{')
                    || (i + 1 < lines.Length && lines[i + 1].Trim() == "{");
                if (hasBody)
                    offenders.Add($"{Path.GetFileName(path)}:{i + 1}: {t}");
            }
        }
        Assert.True(offenders.Count == 0,
            "GLSL forbids nested function definitions — move helpers to top level:\n  "
            + string.Join("\n  ", offenders));
    }

    /// <summary>
    /// Regression for the dead-uniform bug: <c>CacheShaderUniforms</c> in
    /// RenderModule.cs registers locations only for the names in its hardcoded
    /// list, and <c>SetShaderUniform</c> silently no-ops on anything missing.
    /// Fourteen uniforms (u_scale/u_symmetry/u_color/u_detail faders,
    /// u_cam_on/u_video_prev camera fusion and the finger emitters, removed
    /// with the hand tracking in 2026-12-28) were declared and used by every
    /// library shader but never registered — they stayed 0 forever, so the FX
    /// faders did nothing and fusion/finger glow were dead.
    /// This test parses the C# source and fails if any uniform the renderer
    /// sets for the .fs path is absent from the registration list.
    /// </summary>
    [Fact]
    public void Every_Shader_Uniform_The_Renderer_Sets_Is_Registered()
    {
        // RenderModule é partial (RenderModule.*.cs) — o contrato cobre o
        // renderer inteiro, então lê todas as partes concatenadas.
        var renderDir = Path.Combine(RepoRoot(), "Vj_S0le_0", "Render");
        var parts = Directory.GetFiles(renderDir, "RenderModule*.cs");
        Assert.True(parts.Length > 0, "RenderModule*.cs not found in " + renderDir);
        var src = string.Concat(parts.OrderBy(f => f, StringComparer.Ordinal)
            .Select(File.ReadAllText));

        // Registration list: the `string[] names = { ... };` block inside
        // CacheShaderUniforms, plus the two indexed loops.
        var regMatch = System.Text.RegularExpressions.Regex.Match(
            src, @"CacheShaderUniforms[\s\S]*?string\[\] names =\s*\{(?<names>[\s\S]*?)\};");
        Assert.True(regMatch.Success, "CacheShaderUniforms names array not found");
        var registered = new HashSet<string>(StringComparer.Ordinal);
        foreach (System.Text.RegularExpressions.Match m in
                 System.Text.RegularExpressions.Regex.Matches(regMatch.Groups["names"].Value, "\"([^\"]+)\""))
            registered.Add(m.Groups[1].Value.Split('[')[0]);
        registered.Add("u_audio_bands");    // u_audio_bands[{bi}] loop
        registered.Add("u_audio_spectrum"); // u_audio_spectrum[{si}] loop (audio-spectrum.fs)
        registered.Add("u_audio_peaks");    // u_audio_peaks[{si}] loop (audio-spectrum.fs)
        registered.Add("u_sig_zone");       // u_sig_zone[{zi}] loop

        // Every uniform name the .fs path tries to write.
        var setNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                     src, "SetShader(?:Int)?Uniform\\(gl, \\$?\"(?<n>[^\"]+)\""))
            setNames.Add(m.Groups["n"].Value.Split('[')[0]);
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
                     src, "_shaderUniforms\\.TryGetValue\\(\\$?\"(?<n>[^\"]+)\""))
            setNames.Add(m.Groups["n"].Value.Split('[')[0]);

        var missing = setNames.Where(n => n.StartsWith("u_") && !registered.Contains(n))
            .OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Assert.True(missing.Length == 0,
            "Uniforms set by the renderer but never registered in " +
            "CacheShaderUniforms — they stay 0 in every library shader:\n  " +
            string.Join("\n  ", missing));
    }

    /// <summary>
    /// Regression for the undefined-behavior sweep (2026-12-26): GLSL leaves
    /// <c>smoothstep(edge0, edge1, x)</c> undefined when edge0 &gt; edge1.
    /// NVIDIA tolerates the inverted ramp (it computes the same clamp
    /// formula), but Intel returned 0 for every call — the point-cloud
    /// fragment shader shipped invisible sprites because of exactly this.
    /// 159 call sites across the library + generative sources were rewritten
    /// to the defined form <c>(1.0 - smoothstep(edge1, edge0, x))</c>.
    /// This test fails the build if a reversed edge pair comes back.
    /// </summary>
    [Fact]
    public void No_Shader_Uses_Reversed_Smoothstep_Edges()
    {
        var offenders = new List<string>();
        var numericPair = new System.Text.RegularExpressions.Regex(
            @"smoothstep\(\s*(-?[0-9]+(?:\.[0-9]+)?)\s*,\s*(-?[0-9]+(?:\.[0-9]+)?)\s*,",
            System.Text.RegularExpressions.RegexOptions.Compiled);
        // edge1 literal 0.0 with a non-zero/positive edge0 — the "soft disc"
        // idiom that was always written reversed.
        var zeroEdge = new System.Text.RegularExpressions.Regex(
            @"smoothstep\(\s*(?!0\.0\b|-)[^,()]+,\s*0\.0\s*,",
            System.Text.RegularExpressions.RegexOptions.Compiled);
        // `smoothstep(v, v * 0.NN, x)` — edge0 is the larger radius.
        var scaledDown = new System.Text.RegularExpressions.Regex(
            @"smoothstep\(\s*([A-Za-z_]\w*)\s*,\s*\1\s*\*\s*0\.[0-9]+\s*,",
            System.Text.RegularExpressions.RegexOptions.Compiled);
        // `smoothstep(v + a, v - a, x)` — the + edge is always the larger.
        var plusMinus = new System.Text.RegularExpressions.Regex(
            @"smoothstep\(\s*([A-Za-z_]\w*)\s*\+\s*[^,()]+,\s*\1\s*-\s*[^,()]+,",
            System.Text.RegularExpressions.RegexOptions.Compiled);

        var files = ShaderLibraryFiles().ToList();
        var genPath = Path.Combine(RepoRoot(), "Vj_S0le_0", "Generative", "GenerativeModule.cs");
        if (File.Exists(genPath)) files.Add(genPath);

        foreach (var path in files)
        {
            var text = File.ReadAllText(path);
            var name = Path.GetRelativePath(RepoRoot(), path).Replace('\\', '/');
            foreach (System.Text.RegularExpressions.Match m in numericPair.Matches(text))
            {
                if (double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)
                    > double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture))
                    offenders.Add($"{name}: numeric edges reversed: {m.Value.TrimEnd(',')}");
            }
            if (zeroEdge.IsMatch(text))
                offenders.Add($"{name}: smoothstep(x, 0.0, ...) — edge1 literal zero with positive edge0");
            foreach (System.Text.RegularExpressions.Match m in scaledDown.Matches(text))
                offenders.Add($"{name}: scaled-down edge: {m.Value.TrimEnd(',')}");
            foreach (System.Text.RegularExpressions.Match m in plusMinus.Matches(text))
                offenders.Add($"{name}: +/- edge pair: {m.Value.TrimEnd(',')}");
        }
        Assert.True(offenders.Count == 0,
            "Reversed smoothstep edges are undefined in GLSL (broke on Intel). " +
            "Use (1.0 - smoothstep(edge1, edge0, x)) instead:\n  " +
            string.Join("\n  ", offenders.Distinct().Take(20)));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (Directory.GetFiles(dir.FullName, "Vj_S0le_0.slnx").Length > 0)
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Vj_S0le_0.slnx not found above " + AppContext.BaseDirectory);
    }
}
