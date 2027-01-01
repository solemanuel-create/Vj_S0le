using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using Orientation = System.Windows.Controls.Orientation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SharpGL.WPF;
using Vj_S0le_0.Audio;
using Vj_S0le_0.Cinema;
using Vj_S0le_0.Core;
using Vj_S0le_0.Generative;
using Vj_S0le_0.Mapping;
using Vj_S0le_0.Media;
using Vj_S0le_0.Midi;
using Vj_S0le_0.Output;
using Vj_S0le_0.Piano;
using Vj_S0le_0.Project;
using Vj_S0le_0.Render;
using Vj_S0le_0.Scenes;
using Vj_S0le_0.Shaders;
using Forms = System.Windows.Forms;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 20 — SMOKES: toda a infra de testes --smoke-* (output, scene, midi, piano, audio, shader, generative, cinema, videoart, wall, mapping, webcam, kinect, tracking, media, autosave, resource usage, summary). Extraido de MainWindow.xaml.cs sem mudanca de logica
/// (partial class — I7).
/// </summary>
/// <summary>
/// SMOKES — shader (.fs) e generativo (modos "G"): specs em diretório temporário, compile e probes de cor.
/// </summary>
public partial class MainWindow
{
    private string PrepareShaderSmokeDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vj-shader-smoke");
        if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
        System.IO.Directory.CreateDirectory(dir);

        File.WriteAllText(Path.Combine(dir, "smoke-pass.fs"),
@"uniform float u_time;
uniform vec2 u_resolution;
uniform float u_alpha;
uniform float u_audio_low;
uniform float u_audio_mid;
uniform float u_audio_high;
void main()
{
    vec2 uv = gl_FragCoord.xy / u_resolution;
    vec3 c = vec3(0.2, 0.8, 0.4)
        + vec3(uv.x * 0.0 + u_time * 0.0 + u_audio_low * 0.0
        + u_audio_mid * 0.0 + u_audio_high * 0.0);
    gl_FragColor = vec4(c, u_alpha);
}");

        File.WriteAllText(Path.Combine(dir, "smoke-fail.fs"),
@"uniform float u_time;
void main()
{
    gl_FragColor = vec4(1.0, 0.0, 0.0;
}");

        File.WriteAllText(Path.Combine(dir, "smoke-isf.isf"),
@"/*{
    ""DESCRIPTION"": ""Smoke ISF"",
    ""CATEGORY"": ""Generator"",
    ""INPUTS"": [
        { ""NAME"": ""speed"", ""TYPE"": ""float"", ""DEFAULT"": 1.0, ""MIN"": 0.0, ""MAX"": 4.0 }
    ]
}*/
void main()
{
    vec2 uv = gl_FragCoord.xy / RENDERSIZE;
    gl_FragColor = vec4(0.1, 0.2, 0.9 + 0.0 * speed * TIME + 0.0 * uv.x, u_alpha);
}");

        // Shadertoy-style aliases: the probe is white only if the renderer really
        // pushed values into iResolution, iTime and iFrame (unset -> black).
        var pack = Path.Combine(dir, "pack");
        System.IO.Directory.CreateDirectory(pack);
        File.WriteAllText(Path.Combine(pack, "alias.fs"),
@"uniform vec2 iResolution;
uniform float iTime;
uniform float iFrame;
uniform float u_delta;
void main()
{
    float r = step(100.0, iResolution.x);
    float g = step(0.001, iTime) * step(0.001, u_delta);
    float b = step(0.5, iFrame);
    gl_FragColor = vec4(r, g, b, 1.0);
}");

        _logger?.Info($"[Shader] smoke dir {dir}");
        return dir;
    }

    private void RunShaderSmoke()
    {
        if (_shader == null || _project == null || _render == null)
        {
            _smokeShaderStatus = "no-shader-module";
            _smokeShaderDone = true;
            return;
        }

        try
        {
            _shaderSmokeOldJson = System.Text.Json.JsonSerializer.Serialize(
                _project.Current.Shader, ProjectDocument.JsonOptions);
            _shaderSmokeLibOk = _shader.Entries.Count >= 4
                && _shader.Entries.Any(e => e.FileName.Contains('/'));

            if (!_shader.SelectByFile("smoke-pass.fs"))
            {
                _smokeShaderStatus = "fail:missing-pass";
                _smokeShaderDone = true;
                return;
            }
            _render.ResetShaderProbe();
            _shaderSmokeStage = 1;
            _shaderSmokeDeadline = DateTimeOffset.Now.AddSeconds(2);
            _logger?.Info($"[SMOKE] shader stage=pass lib={_shader.Entries.Count}");
        }
        catch (Exception ex)
        {
            _smokeShaderStatus = "error:" + ex.GetType().Name;
            _smokeShaderDone = true;
            _logger?.Error("[SMOKE] shader failed", ex);
        }
    }

    private void PollShaderSmoke()
    {
        if (_smokeShaderDone || _shaderSmokeStage == 0 || _shader == null || _project == null || _render == null)
            return;
        if (DateTimeOffset.Now < _shaderSmokeDeadline) return;

        try
        {
            switch (_shaderSmokeStage)
            {
                case 1:
                    _shaderSmokeProbe = _render.LastShaderProbe ?? "na";
                    _shaderSmokePassOk = _shader.ActiveCompiled
                        && ProbeIs(_shaderSmokeProbe, 51, 204, 102);
                    _shader.SelectByFile("smoke-isf.isf");
                    _render.ResetShaderProbe();
                    _shaderSmokeStage = 2;
                    _shaderSmokeDeadline = DateTimeOffset.Now.AddSeconds(2);
                    _logger?.Info($"[SMOKE] shader stage=isf probe={_shaderSmokeProbe} compiled={_shader.ActiveCompiled}");
                    break;

                case 2:
                    _shaderSmokeIsfProbe = _render.LastShaderProbe ?? "na";
                    _shaderSmokeIsfOk = _shader.ActiveCompiled
                        && ProbeIs(_shaderSmokeIsfProbe, 26, 51, 230);
                    _shader.SelectByFile("pack/alias.fs");
                    _render.ResetShaderProbe();
                    _shaderSmokeStage = 3;
                    _shaderSmokeDeadline = DateTimeOffset.Now.AddSeconds(2);
                    _logger?.Info($"[SMOKE] shader stage=alias isf_probe={_shaderSmokeIsfProbe} compiled={_shader.ActiveCompiled}");
                    break;

                case 3:
                    _shaderSmokeAliasProbe = _render.LastShaderProbe ?? "na";
                    _shaderSmokeAliasOk = _shader.ActiveCompiled
                        && ProbeIs(_shaderSmokeAliasProbe, 255, 255, 255);
                    // Hot reload: swap the file under the active shader and let the
                    // ~1 s library poll pick it up without restarting.
                    _shader.SelectByFile("smoke-pass.fs");
                    _render.ResetShaderProbe(_shader.Revision + 1);
                    File.WriteAllText(Path.Combine(_shader.Directory, "smoke-pass.fs"),
@"uniform float u_alpha;
void main()
{
    gl_FragColor = vec4(0.9, 0.2, 0.1, u_alpha);
}");
                    _shaderSmokeStage = 4;
                    _shaderSmokeDeadline = DateTimeOffset.Now.AddSeconds(4);
                    _logger?.Info($"[SMOKE] shader stage=hot alias_probe={_shaderSmokeAliasProbe} revision={_shader.Revision}");
                    break;

                case 4:
                    _shaderSmokeHotProbe = _render.LastShaderProbe ?? "na";
                    _shaderSmokeHotOk = _shader.ActiveCompiled
                        && ProbeIs(_shaderSmokeHotProbe, 230, 51, 26);
                    _shader.SelectByFile("smoke-fail.fs");
                    _shaderSmokeStage = 5;
                    _shaderSmokeDeadline = DateTimeOffset.Now.AddSeconds(2);
                    _logger?.Info($"[SMOKE] shader stage=fail hot_probe={_shaderSmokeHotProbe} compiled={_shader.ActiveCompiled} revision={_shader.Revision}");
                    break;

                case 5:
                    _shaderSmokeFailOk = !_shader.ActiveCompiled
                        && !string.IsNullOrEmpty(_shader.ActiveLog);

                    var s = _project.Current.Shader;
                    s.Alpha = 0.333;
                    _shader.SetEnabled(false);
                    _project.SaveNow("shader-smoke");
                    _project.Reload();
                    var reloaded = _project.Current;
                    _shaderSmokePersistOk = reloaded.SchemaVersion == ProjectDocument.CurrentSchemaVersion
                        && Math.Abs(reloaded.Shader.Alpha - 0.333) < 1e-9
                        && !reloaded.Shader.Enabled;

                    var restored = System.Text.Json.JsonSerializer.Deserialize<ShaderSettings>(
                        _shaderSmokeOldJson, ProjectDocument.JsonOptions) ?? new ShaderSettings();
                    _project.Current.Shader = restored;
                    _project.SaveNow("shader-smoke-restore");

                    var ok = _shaderSmokeLibOk && _shaderSmokePassOk && _shaderSmokeIsfOk
                        && _shaderSmokeAliasOk && _shaderSmokeHotOk
                        && _shaderSmokeFailOk && _shaderSmokePersistOk;
                    _smokeShaderStatus = $"{(ok ? "ok" : "fail")}:lib={_shader.Entries.Count}"
                        + $":pass={(_shaderSmokePassOk ? "ok" : "fail")}:probe={_shaderSmokeProbe}"
                        + $":isf={(_shaderSmokeIsfOk ? "ok" : "fail")}:isf_probe={_shaderSmokeIsfProbe}"
                        + $":alias={(_shaderSmokeAliasOk ? "ok" : "fail")}:alias_probe={_shaderSmokeAliasProbe}"
                        + $":hot={(_shaderSmokeHotOk ? "ok" : "fail")}:hot_probe={_shaderSmokeHotProbe}"
                        + $":fail={(_shaderSmokeFailOk ? "ok" : "fail")}"
                        + $":persist={(_shaderSmokePersistOk ? "ok" : "fail")}"
                        + $":log={(_shader.ActiveLog.Length > 60 ? _shader.ActiveLog.Substring(0, 60) : _shader.ActiveLog).Replace('\n', ' ')}";
                    _logger?.Info($"[SMOKE] shader {_smokeShaderStatus}");
                    _smokeShaderDone = true;
                    break;
            }
        }
        catch (Exception ex)
        {
            _smokeShaderStatus = "error:" + ex.GetType().Name;
            _smokeShaderDone = true;
            _logger?.Error("[SMOKE] shader failed", ex);
        }
    }

    private int _genSmokeStage;

    private DateTimeOffset _genSmokeDeadline;

    private readonly System.Collections.Generic.List<string> _genSmokeProbes = new();

    private readonly System.Collections.Generic.List<bool> _genSmokeCompiled = new();

    private void PollGenerativeSmoke(int elapsed)
    {
        if (_generative == null || _project == null || _render == null) return;
        if (_genSmokeStage == 0)
        {
            if (elapsed < 3) return;
            _generative.SelectMode("noise");
            _render.ResetGenerativeProbe();
            _genSmokeStage = 1;
            _genSmokeDeadline = DateTimeOffset.Now.AddSeconds(2);
            return;
        }
        if (DateTimeOffset.Now < _genSmokeDeadline) return;

        _genSmokeProbes.Add(_render.LastGenerativeProbe ?? "na");
        _genSmokeCompiled.Add(_generative.ActiveCompiled);
        var modes = GenerativeModule.Modes;
        if (_genSmokeStage < modes.Length)
        {
            _generative.SelectMode(modes[_genSmokeStage]);
            _render.ResetGenerativeProbe();
            _genSmokeStage++;
            _genSmokeDeadline = DateTimeOffset.Now.AddSeconds(2);
            return;
        }

        var ok = _genSmokeCompiled.Count == modes.Length
            && _genSmokeCompiled.All(c => c)
            && _genSmokeProbes.All(ProbeNonBlack);

        // Persist check: schema v8 must round-trip the generative block.
        var g = _project.Current.Generative;
        g.Mode = "feedback";
        g.Speed = 1.5;
        g.Alpha = 0.8;
        _project.SaveNow("generative-smoke");
        _project.Reload();
        var reloaded = _project.Current;
        var persisted = reloaded.SchemaVersion == ProjectDocument.CurrentSchemaVersion
            && reloaded.Generative.Mode == "feedback"
            && Math.Abs(reloaded.Generative.Speed - 1.5) < 1e-9
            && Math.Abs(reloaded.Generative.Alpha - 0.8) < 1e-9;

        _generative.SetEnabled(false);
        _project.SaveNow("generative-smoke-off");

        _smokeGenerativeStatus = $"{(ok && persisted ? "ok" : "fail")}:modes={string.Join(',', modes)}"
            + $":probes={string.Join('|', _genSmokeProbes)}:persist={(persisted ? "ok" : "fail")}";
        _logger?.Info($"[SMOKE] generative {_smokeGenerativeStatus}");
        _smokeGenerativeDone = true;
    }

}
