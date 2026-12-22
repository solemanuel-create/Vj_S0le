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
/// I7 — video wall: toggle W, ApplyWallConfig, NormSceneIndex e
/// SyncWallCells. Extraido de MainWindow.xaml.cs sem mudanca de logica
/// (partial class).
/// </summary>
public partial class MainWindow
{
    /// <summary>W key / wall toggle: quadrants off->on->off, or screens wall.</summary>
    private void ToggleWall()
    {
        var wall = _project!.Current.Wall;
        var programOutActive = _programOutWindow != null;
        if (wall.Quadrants || _output!.WallActive || (wall.Enabled && programOutActive))
        {
            wall.Quadrants = false;
            wall.Enabled = false;
            _output!.SetWall(Array.Empty<int>());
            if (programOutActive) CloseProgramOut();
            _scenes?.InvalidateWallCache();
            _project.MarkDirty("wall");
            _logger?.Info("[Wall] off");
            StatusText.Text = "Status: wall off";
            return;
        }

        var screens = wall.Screens.Count > 0 ? wall.Screens : DefaultWallScreens();
        if (screens.Count == 0)
        {
            StatusText.Text = "Status: wall precisa de 2+ telas";
            return;
        }

        // Coerencia de operacao (sempre): UI na tela principal, fullscreen limpo
        // no display de saida. Para 1 tela de saida (caso comum: projetor/Display 2)
        // usa ProgramOut dedicado (clean feed) e mantem a UI na tela 1.
        // Para 2+ telas de saida, usa o modo wall span (multi-tela real).
        var primaryIdx = 0;
        try
        {
            var all = Forms.Screen.AllScreens;
            primaryIdx = Array.FindIndex(all, s => s.Primary);
            if (primaryIdx < 0) primaryIdx = 0;
        }
        catch { }

        var outputScreens = screens.Where(s => s != primaryIdx).Distinct().ToList();
        if (outputScreens.Count == 0) outputScreens = screens;

        wall.Enabled = true;
        wall.Screens = outputScreens;
        wall.ConsoleScreen = primaryIdx;
        _project.MarkDirty("wall");

        if (outputScreens.Count == 1)
        {
            // UI na tela 1 + fullscreen limpo no display 2 (ProgramOut).
            OpenProgramOut(outputScreens[0],
                _project.Current.ProgramOut.Width, _project.Current.ProgramOut.Height);
            _logger?.Info($"[Wall] on (program-out) ui=primary output={outputScreens[0]}");
            StatusText.Text = $"Status: wall (OUT) -> tela {outputScreens[0] + 1}";
        }
        else
        {
            _output.SetWall(outputScreens);
            _logger?.Info($"[Wall] on screens=[{string.Join(",", outputScreens)}] console={primaryIdx}");
            StatusText.Text = $"Status: wall {outputScreens.Count} telas";
        }
    }

    /// <summary>Apply --wall args and the persisted wall config at startup.</summary>
    private void ApplyWallConfig()
    {
        if (_output == null || _project == null) return;
        var wall = _project.Current.Wall;
        if (_wallRequested)
        {
            wall.Enabled = true;
            wall.Quadrants = _wallQuadsRequested;
            if (_wallScreensArg is { Count: > 0 }) wall.Screens = _wallScreensArg;
            else if (wall.Screens.Count == 0) wall.Screens = DefaultWallScreens();
            if (_wallScenesArg is { Count: > 0 }) wall.Scenes = _wallScenesArg;
            if (_wallMirrorArg) wall.Mirror = true;
            if (_wallConsoleArg is { } wc) wall.ConsoleScreen = wc;
            _project.MarkDirty("wall");
        }
        else
        {
            // MadMapper-style: fullscreen/wall is a manual toggle (W key,
            // WALL button or --wall args) — always boot into the windowed
            // console so the operator UI is visible on launch.
            wall.Enabled = false;
            wall.Quadrants = false;
            return;
        }
        if (!wall.Enabled) return;
        if (wall.Quadrants)
        {
            _logger?.Info("[Wall] quadrants mode on");
            return;
        }
        if (wall.Screens.Count > 0)
        {
            // Coerencia de operacao: UI na tela principal, fullscreen limpo no display.
            // 1 tela de saida -> ProgramOut (clean feed) mantendo UI na tela 1.
            // 2+ telas de saida -> wall span multi-tela.
            var primaryIdx = 0;
            try { var all = Forms.Screen.AllScreens; primaryIdx = Array.FindIndex(all, s => s.Primary); if (primaryIdx < 0) primaryIdx = 0; } catch { }
            var outputScreens = wall.Screens.Where(s => s != primaryIdx).Distinct().ToList();
            if (outputScreens.Count == 0) outputScreens = wall.Screens;
            wall.Screens = outputScreens;
            if (wall.ConsoleScreen < 0) wall.ConsoleScreen = primaryIdx;
            if (outputScreens.Count == 1)
            {
                _programOutRequested = true;
                _outScreenArg = outputScreens[0];
                _logger?.Info($"[Wall] --wall => program-out on {outputScreens[0]}, UI on primary");
            }
            else
            {
                _output.SetWall(outputScreens);
            }
        }
    }

    private static int NormSceneIndex(int scene, int sceneCount)
        => sceneCount <= 0 ? 0 : ((scene % sceneCount) + sceneCount) % sceneCount;

    /// <summary>
    /// Push wall cells into the renderer every frame: quadrants of the current
    /// viewport, or one cell per wall screen mapped to its scene index.
    /// </summary>
    private void SyncWallCells()
    {
        if (_render == null || _project == null || _output == null)
        {
            _render?.SetWallCells(null);
            return;
        }

        var wall = _project.Current.Wall;
        SyncWallSources(wall.Enabled && wall.Quadrants ? wall : null);
        if (!wall.Enabled)
        {
            _render.SetWallCells(null);
            _render.WallMirror = false;
            return;
        }
        _render.WallMirror = wall.Mirror;
        // Console-screen mode (Resolume/MadMapper style): one program across
        // the whole window union — no per-screen cells — with chrome confined
        // to the console screen. Mapping and overlays work across both screens.
        if (wall.ConsoleScreen >= 0)
        {
            _render.SetWallCells(null);
            return;
        }
        var sceneCount = Math.Max(1, _project.Current.Scenes.Count);
        var list = new List<RenderModule.WallCell>();

        if (wall.Quadrants)
        {
            var w = _render.ProgramOutEnabled ? _render.ProgramOutWidth : _render.ViewportWidth;
            var h = _render.ProgramOutEnabled ? _render.ProgramOutHeight : _render.ViewportHeight;
            if (w > 8 && h > 8)
            {
                var hw = w / 2;
                var hh = h / 2;
                for (var i = 0; i < 4; i++)
                {
                    // cell coords are top-down (window space); GL viewport is bottom-up
                    var tx = i % 2 == 0 ? 0 : hw;
                    var ty = i < 2 ? 0 : hh;
                    var tw = i % 2 == 0 ? hw : w - hw;
                    var th = i < 2 ? hh : h - hh;
                    var gx = tx;
                    var gy = h - ty - th;
                    var scene = wall.Scenes.Count > i ? wall.Scenes[i] : i;
                    var shader = wall.Shaders != null && i < wall.Shaders.Count ? wall.Shaders[i] : "";
                    var enabled = wall.IsCellVisible(i);
                    var uri = wall.Sources != null && i < wall.Sources.Count ? wall.Sources[i] : "";
                    var overrideSource = !string.IsNullOrEmpty(uri);
                    var source = overrideSource && _wallSources.TryGetValue(uri, out var lease) ? lease.Source : null;
                    var calibration = wall.Calibrations != null && i < wall.Calibrations.Count ? wall.Calibrations[i] : null;
                    list.Add(new RenderModule.WallCell(gx, gy, tw, th, NormSceneIndex(scene, sceneCount), shader, enabled, source, overrideSource, calibration));
                }
            }
        }
        else if (_output.WallActive)
        {
            var vh = _render.ViewportHeight;
            // WallCellRect arrives in WPF DIPs relative to the union origin;
            // the GL viewport works in physical pixels.
            var px = _render.DipToPixelScale;
            var i = 0;
            foreach (var c in _output.WallCells)
            {
                var scene = wall.Scenes.Count > i ? wall.Scenes[i] : i;
                var gx = (int)Math.Round(c.X * px);
                var gy = vh - (int)Math.Round((c.Y + c.Height) * px);
                var gw = Math.Max(1, (int)Math.Round(c.Width * px));
                var gh = Math.Max(1, (int)Math.Round(c.Height * px));
                var shader = wall.Shaders != null && i < wall.Shaders.Count ? wall.Shaders[i] : "";
                var calibration = wall.Calibrations != null && i < wall.Calibrations.Count ? wall.Calibrations[i] : null;
                list.Add(new RenderModule.WallCell(gx, gy, gw, gh,
                    NormSceneIndex(scene, sceneCount), shader, Calibration: calibration));
                i++;
            }
        }

        _render.SetWallCells(list.Count > 0 ? list : null);
    }

}
