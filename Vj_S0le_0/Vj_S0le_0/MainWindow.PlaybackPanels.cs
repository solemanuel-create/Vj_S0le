using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Color = System.Windows.Media.Color;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using FontFamily = System.Windows.Media.FontFamily;
using Orientation = System.Windows.Controls.Orientation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vj_S0le_0.Audio;
using Vj_S0le_0.Cinema;
using Vj_S0le_0.Core;
using Vj_S0le_0.Generative;
using Vj_S0le_0.Mapping;
using Vj_S0le_0.Media;
using Vj_S0le_0.Project;
using Vj_S0le_0.Render;
using Vj_S0le_0.Scenes;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 14c — paineis de transporte/generativo/cinema/audio, readouts
/// do topo e drag&drop de midia na grade de pads. Extraido de
/// MainWindow.Panels.cs sem mudanca de logica (partial class).
/// </summary>
public partial class MainWindow
{
    private static void SetSegMode(params object[] args)
    {
        // args: btnOnce, btnLoop, btnPing, currentMode
        var once = (Button)args[0]; var loop = (Button)args[1]; var ping = (Button)args[2];
        var mode = (string)args[3];
        once.Style = (Style)once.FindResource(mode.Equals("once", StringComparison.OrdinalIgnoreCase) ? "SegBtnOn" : "SegBtn");
        loop.Style = (Style)loop.FindResource(mode.Equals("loop", StringComparison.OrdinalIgnoreCase) || mode.Length == 0 ? "SegBtnOn" : "SegBtn");
        ping.Style = (Style)ping.FindResource(mode.Equals("pingpong", StringComparison.OrdinalIgnoreCase) ? "SegBtnOn" : "SegBtn");
    }

    private static string EffectDisplayName(string mode) => mode switch
    {
        "noise" => "Ruído", "geometry" => "Geometria", "particles" => "Partículas",
        "feedback" => "Feedback", "precolombian" => "Poporo Quimbaya", "rotoscope" => "Rotoscopia",
        "signals" => "Sinais", "acid" => "Ácido", "pointcloud" => "Nuvem procedural", _ => mode
    };

    private void RefreshGenerativePanel()
    {
        var g = _generative;
        if (g == null) { GenStateText.Text = "--"; return; }
        // Os sliders de parametros valem para o generativo E para os shaders
        // da biblioteca (u_time/u_scale/u_symmetry/u_color/u_detail chegam ao
        // passe do shader) — a faixa aparece se QUALQUER um dos dois estiver
        // ativo; desligados os dois, ela encolhe e devolve espaco ao canvas.
        var shaderOn = _shader?.Enabled == true;
        if (GenParamsBox != null)
            GenParamsBox.Visibility = (g.Enabled || shaderOn) ? Visibility.Visible : Visibility.Collapsed;
        var s = g.Settings;
        var description = Generative.LayerEffectCatalog.Effects.FirstOrDefault(e => e.Mode == g.Mode)?.Description;
        GenModeDescription.Text = g.Enabled
            ? $"{EffectDisplayName(g.Mode)} · {description ?? "Efeito generativo"}"
            : "Selecione um efeito para ativá-lo.";
        GenStateText.Text = g.Enabled ? $"{g.Mode} · {(g.ActiveCompiled ? "ok" : "...")}" : "off";
        if (!_genModesBuilt)
        {
            _genModesBuilt = true;
            _genModeButtons.Clear();
            // Chips aparecem em DOIS lugares: strip EFEITOS VISUAIS (com os
            // parâmetros) e o card // GENERATIVE MODE do inspector — os dois
            // conjuntos compartilham _genModeButtons para o highlight de modo.
            var panels = new List<WrapPanel>();
            if (GenModePanel != null) panels.Add(GenModePanel);
            if (InspectorGenPanel != null) panels.Add(InspectorGenPanel);
            foreach (var panel in panels)
            {
                panel.Children.Clear();
                foreach (var mode in GenerativeModule.Modes)
                {
                    var m = mode;
                    var btn = new Button
                    {
                        Content = new TextBlock { Text = EffectDisplayName(mode), FontSize = 13, FontWeight = FontWeights.SemiBold },
                        Style = (Style)FindResource("SegBtn"),
                        Margin = new Thickness(0, 0, 3, 3),
                        Tag = m,
                        ToolTip = $"{mode} — FX global (frame inteiro). Para uma layer só, use LAYER SHADER."
                    };
                    btn.Click += GenModeBtn_Click;
                    panel.Children.Add(btn);
                    _genModeButtons.Add(btn);
                }
            }
        }
        foreach (var b in _genModeButtons)
        {
            var on = g.Enabled && string.Equals((string)b.Tag!, g.Mode, StringComparison.OrdinalIgnoreCase);
            b.Style = (Style)FindResource(on ? "SegBtnOn" : "SegBtn");
        }
        _uiSync = true;
        GenSpeedSlider.Value = Math.Clamp(s.Speed, 0.05, 4);
        GenScaleSlider.Value = Math.Clamp(s.Scale, 0.1, 4);
        GenTrailSlider.Value = Math.Clamp(s.Trail, 0.8, 0.985);
        GenSeedSlider.Value = Math.Clamp(s.Seed, 0, 999);
        GenAlphaSlider.Value = Math.Clamp(s.Alpha, 0, 1);
        GenDetailSlider.Value = Math.Clamp(s.Detail <= 0 ? 1.0 : s.Detail, 0.1, 4);
        GenColorSlider.Value = Math.Clamp((s.Detail == 0 && s.Color == 0 && s.React == 0 && s.Symmetry == 0) ? 0.5 : s.Color, 0, 1);
        GenReactSlider.Value = Math.Clamp((s.Detail == 0 && s.Color == 0 && s.React == 0 && s.Symmetry == 0) ? 1.0 : s.React, 0, 2);
        GenSymmetrySlider.Value = Math.Clamp(s.Symmetry <= 0 ? 1 : s.Symmetry, 1, 8);
        // Rastro so' existe no modo feedback (buffer u_prev); nos demais
        // modos e nos shaders da biblioteca o fader nao teria efeito.
        GenTrailSlider.IsEnabled = g.Enabled
            && string.Equals(g.Mode, "feedback", StringComparison.OrdinalIgnoreCase);
        GenSpeedVal.Text = $"{s.Speed:F2}";
        GenScaleVal.Text = $"{s.Scale:F2}";
        GenTrailVal.Text = $"{s.Trail:F2}";
        GenSeedVal.Text = s.Seed.ToString();
        GenAlphaVal.Text = $"{s.Alpha:F2}";
        GenDetailVal.Text = $"{GenDetailSlider.Value:F2}";
        GenColorVal.Text = $"{GenColorSlider.Value:F2}";
        GenReactVal.Text = $"{GenReactSlider.Value:F2}";
        GenSymVal.Text = $"{(int)Math.Round(GenSymmetrySlider.Value)}";
        _uiSync = false;
        SyncVideoOnlyButton();
    }

    private void RefreshCinemaPanel()
    {
        var c = _cinema;
        if (c == null) return;
        var cues = c.Settings.Cues;
        var setName = string.IsNullOrWhiteSpace(c.Settings.ActiveSetlist) ? "live" : c.Settings.ActiveSetlist;
        var mtc = c.LastMtcSeconds >= 0 ? $" @{c.LastMtcSeconds:F1}s" : "";
        var ltc = c.LastLtcSeconds >= 0 ? $" LTC {c.LastLtcText}" : "";
        var sync = (c.Settings.ClockSync ? " CLK" : "") + (c.Settings.MtcSync ? $" MTC{mtc}" : "")
            + (c.Settings.LtcSync ? $" LTC{ltc}" : "");
        CinemaInfoText.Text = cues.Count == 0
            ? $"sem cues{sync}"
            : $"{cues.Count} cues | {setName} | {c.Settings.Speed:0.##}x{sync}";
        if (CinemaSetlistText != null)
        {
            if (c.Settings.Setlists.Count > 0)
            {
                var active = c.Settings.ActiveSetlist ?? "";
                var activeEntry = c.Settings.Setlists.FirstOrDefault(s => string.Equals(s.Name, active, StringComparison.OrdinalIgnoreCase));
                var detail = activeEntry != null ? $" '{activeEntry.Name}' ({activeEntry.Cues.Count} cues)" : "";
                CinemaSetlistText.Text = $"{c.Settings.Setlists.Count} setlists{detail}{(c.Settings.AutoNext ? " AUTO" : "")}";
            }
            else CinemaSetlistText.Text = "";
        }
        if (CinemaSetlistCombo != null)
        {
            _uiSync = true;
            var names = c.Settings.Setlists.Select(s => s.Name).ToList();
            var existing = CinemaSetlistCombo.Items.Cast<object>().Select(x => x?.ToString() ?? "").ToList();
            if (!names.SequenceEqual(existing))
            {
                CinemaSetlistCombo.Items.Clear();
                foreach (var n in names) CinemaSetlistCombo.Items.Add(n);
            }
            var active = c.Settings.ActiveSetlist ?? "";
            CinemaSetlistCombo.SelectedItem = names.FirstOrDefault(n => string.Equals(n, active, StringComparison.OrdinalIgnoreCase));
            _uiSync = false;
        }
        if (CinemaSetlistNameBox != null && !CinemaSetlistNameBox.IsKeyboardFocusWithin
            && !string.IsNullOrWhiteSpace(c.Settings.ActiveSetlist))
            CinemaSetlistNameBox.Text = c.Settings.ActiveSetlist;
        var next = c.NextCue();
        CinemaNextText.Text = next != null
            ? $"{next.Action}:{next.Target} @{CinemaModule.FireTime(next):F1}s"
            : "—";
        CinemaPosText.Text = $"{c.Position:F1} / {c.Duration:F1}s";
        var pct = c.Duration > 0 ? Math.Clamp(c.Position / c.Duration, 0, 1) : 0;
        var trackW = (CinemaFill.Parent as FrameworkElement)?.ActualWidth ?? 0;
        CinemaFill.Width = Math.Max(0, trackW * pct);
        if (CinemaSpeedSlider != null)
        {
            _uiSync = true;
            CinemaSpeedSlider.Value = Math.Clamp(c.Settings.Speed <= 0 ? 1.0 : c.Settings.Speed, 0.25, 4);
            if (CinemaSpeedText != null) CinemaSpeedText.Text = $"{(c.Settings.Speed <= 0 ? 1.0 : c.Settings.Speed):0.##}x";
            _uiSync = false;
        }
        RefreshCinemaGlyph();
        var on = (Style)FindResource("SegBtnOn");
        var off = (Style)FindResource("SegBtn");
        CueActSceneBtn.Style = _cueAction == "scene.switch" ? on : off;
        CueActLayerBtn.Style = _cueAction == "layer.opacity" ? on : off;
        CueActGenBtn.Style = _cueAction == "generative.mode" ? on : off;
        SyncSelectedCueEditor();
        RefreshCinemaTimeline();
    }

    /// <summary>Top-bar play/pause state — updated even when the timeline
    /// pane is hidden (the timer skips the heavy timeline refresh then).</summary>
    private void RefreshCinemaGlyph()
    {
        var c = _cinema;
        if (c == null || CinemaPlayGlyph == null || CinemaPlayBtn == null) return;
        var playing = c.Playing;
        CinemaPlayGlyph.Text = playing ? "❚❚" : "▶";
        CinemaPlayBtn.ToolTip = playing ? "Pause [C]" : "Play [C]";
    }

    private void SyncSelectedCueEditor()
    {
        if (_cinema == null) return;
        var cue = _cinemaSelectedCueId == null ? null : _cinema.FindCue(_cinemaSelectedCueId);
        if (cue == null) return;
        if (CueTimeBox != null && !CueTimeBox.IsKeyboardFocusWithin)
            CueTimeBox.Text = cue.Time.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        if (CueTargetBox != null && !CueTargetBox.IsKeyboardFocusWithin)
            CueTargetBox.Text = cue.Target ?? "";
        if (CueValueBox != null && !CueValueBox.IsKeyboardFocusWithin)
            CueValueBox.Text = cue.Value?.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) ?? "";
    }

    // Visual cue editor: markers on a 0..Duration strip. Drag retimes a cue
    // live (resort+dirty on drop), click on empty track seeks the playhead,
    // right-click on a marker deletes it. Rebuilt each UI tick (~8 Hz) —
    // cheap at cue-list sizes and keeps the playhead line honest.
    private void RefreshCinemaTimeline()
    {
        var canvas = CinemaTimeline;
        var c = _cinema;
        if (canvas == null || c == null) return;
        canvas.Children.Clear();
        _cinemaCueRects.Clear();
        var w = canvas.ActualWidth;
        var h = canvas.ActualHeight;
        if (w <= 0 || h <= 0) return;
        var duration = c.Duration;

        double TimeToX(double t) => duration > 0 ? Math.Clamp(t / duration, 0, 1) * w : 0;

        foreach (var cue in c.Settings.Cues)
        {
            var x = TimeToX(cue.Time);
            var key = cue.Action switch
            {
                "scene.switch" => "Acc",
                "layer.opacity" => "Green",
                "generative.mode" => "Muted",
                _ => "Faint"
            };
            var brush = (Brush)(TryFindResource(key) as Brush ?? Brushes.DimGray);
            var selected = cue.Id == _cinemaSelectedCueId;
            var marker = new Border
            {
                Width = selected ? 7 : 5,
                Height = h - 4,
                Background = brush,
                Opacity = selected ? 1.0 : 0.85,
                ToolTip = $"{cue.Action}:{cue.Target} @{cue.Time:F1}s"
            };
            Canvas.SetLeft(marker, x - marker.Width / 2);
            Canvas.SetTop(marker, 2);
            canvas.Children.Add(marker);
            _cinemaCueRects.Add((cue.Id, x - 4, x + 4));
        }

        if (duration > 0)
        {
            var playhead = new Border
            {
                Width = 1,
                Height = h,
                Background = (Brush)(TryFindResource("White") as Brush ?? Brushes.White)
            };
            Canvas.SetLeft(playhead, TimeToX(c.Position) - 0.5);
            canvas.Children.Add(playhead);
        }
    }

    private double CinemaTimelineTime(System.Windows.Input.MouseEventArgs e)
    {
        var canvas = CinemaTimeline;
        var c = _cinema;
        if (canvas == null || c == null) return 0;
        var w = canvas.ActualWidth;
        if (w <= 0 || c.Duration <= 0) return 0;
        var x = e.GetPosition(canvas).X;
        return Math.Clamp(x / w, 0, 1) * c.Duration;
    }

    private void CinemaTimeline_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_cinema == null) return;
        var pos = e.GetPosition(CinemaTimeline);
        var hit = _cinemaCueRects.FirstOrDefault(r => pos.X >= r.X0 && pos.X <= r.X1);
        if (hit.Id != null)
        {
            _cinemaDragCueId = hit.Id;
            _cinemaSelectedCueId = hit.Id;
            CinemaTimeline.CaptureMouse();
            e.Handled = true;
            return;
        }
        if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
        {
            var t = CinemaTimelineTime(e);
            if (System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift))
            {
                var target = CueTargetBox?.Text?.Trim() ?? "";
                double? value = null;
                if (_cueAction == "layer.opacity"
                    && double.TryParse(CueValueBox?.Text,
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var v))
                    value = Math.Clamp(v, 0, 1);
                var cue = _cinema.AddCue(t, _cueAction,
                    string.IsNullOrEmpty(target) ? "0" : target, value);
                _cinemaSelectedCueId = cue.Id;
                StatusText.Text = $"Status: cue {_cueAction}:{cue.Target} @{cue.Time:F1}s";
            }
            else
            {
                _cinema.Seek(t);
            }
            RefreshCinemaPanel();
            e.Handled = true;
        }
    }

    private void CinemaTimeline_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_cinemaDragCueId == null || _cinema == null || e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) return;
        var cue = _cinema.FindCue(_cinemaDragCueId);
        if (cue == null) { _cinemaDragCueId = null; return; }
        cue.Time = Math.Max(0, CinemaTimelineTime(e));
        RefreshCinemaTimeline();
    }

    private void CinemaTimeline_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_cinemaDragCueId == null) return;
        _cinemaDragCueId = null;
        CinemaTimeline.ReleaseMouseCapture();
        _cinema?.ResortCues();
        RefreshCinemaPanel();
    }

    private void CinemaTimeline_MouseRightDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_cinema == null) return;
        var pos = e.GetPosition(CinemaTimeline);
        var hit = _cinemaCueRects.FirstOrDefault(r => pos.X >= r.X0 && pos.X <= r.X1);
        if (hit.Id == null) return;
        if (_cinema.RemoveCue(hit.Id))
        {
            if (_cinemaSelectedCueId == hit.Id) _cinemaSelectedCueId = null;
            StatusText.Text = "Status: cue removido";
            RefreshCinemaPanel();
        }
        e.Handled = true;
    }

    private void RefreshAudioPanel()
    {
        var a = _audio;
        SyncAudioReactiveUi();
        if (AudioReactiveStatusText != null)
        {
            if (a == null || !a.Enabled)
                SetAudioReactiveStatus("OFF · selecione a entrada e ligue com A ou pelo botão", "Faint");
            else if (!a.DeviceOpen)
                SetAudioReactiveStatus($"SEM CAPTURA · {a.LastError ?? "tentando reconectar"}", "Amber");
            else
            {
                var driver = string.Equals(a.Settings.InputDriver, "wasapi", StringComparison.OrdinalIgnoreCase)
                    ? "WASAPI" : "MME / waveIn";
                var channels = a.CaptureChannels > 1 ? $"ch{a.CaptureChannels} · mix L+R" : "mono";
                SetAudioReactiveStatus($"{driver} · {a.DeviceName} · {a.SampleRate} Hz · {channels}", "Green");
            }
        }
        if (a == null || !a.Active)
        {
            AudioLed.Fill = (Brush)FindResource("Faint");
            SetBand(BandLowFill, BandLowVal, 0f);
            SetBand(BandMidFill, BandMidVal, 0f);
            SetBand(BandHighFill, BandHighVal, 0f);
            AudioBpmText.Text = "-";
            AudioOnsetText.Text = "0";
            AudioRmsText.Text = "0.00";
            return;
        }
        AudioLed.Fill = (Brush)FindResource(a.DeviceOpen ? "Green" : "Amber");
        SetBand(BandLowFill, BandLowVal, a.LowBand);
        SetBand(BandMidFill, BandMidVal, a.MidBand);
        SetBand(BandHighFill, BandHighVal, a.HighBand);
        AudioBpmText.Text = a.Bpm > 0 ? a.Bpm.ToString("F1") : "-";
        AudioOnsetText.Text = a.OnsetCount.ToString();
        AudioRmsText.Text = a.Rms.ToString("F2");
    }

    private void SetAudioReactiveStatus(string text, string brushKey)
    {
        if (!string.Equals(AudioReactiveStatusText.Text, text, StringComparison.Ordinal))
            AudioReactiveStatusText.Text = text;
        var brush = (Brush)FindResource(brushKey);
        if (!ReferenceEquals(AudioReactiveStatusText.Foreground, brush))
            AudioReactiveStatusText.Foreground = brush;
    }

    private void SetBand(Border fill, TextBlock val, float v)
    {
        var level = Math.Clamp(v * 1.6f, 0f, 1f);
        var w = (fill.Parent as FrameworkElement)?.ActualWidth ?? 0;
        fill.Width = Math.Max(0, w * level);
        val.Text = $"{v * 100:F0}";
    }

    private void RefreshTopReadouts()
    {
        var c = _cinema;
        if (c != null)
        {
            TcText.Text = FmtTc(c.Position);
            var pct = c.Duration > 0 ? Math.Clamp(c.Position / c.Duration * 100, 0, 100) : 0;
            TcPosText.Text = $"{pct:F1}%";
            BpmText.Text = c.Settings.Bpm > 0 ? c.Settings.Bpm.ToString("F1") : "--";
        }
        VpHudText.Text = $"OUT·AUX1  {_lastFpsLog:F0}FPS";
        VpResText.Text = $"{_project?.Current.Settings.OutputWidth ?? 0}x{_project?.Current.Settings.OutputHeight ?? 0}";

        var wall = _output?.WallActive == true || _project?.Current.Wall.Enabled == true;
        WallLed.Background = (Brush)FindResource(wall ? "Green" : "Faint");
        OutInfoText.Text = wall
            ? $"OUT → wall {_output!.WallCells.Count} cells"
            : _output?.IsFullscreen == true
                ? $"OUT → {_output.CurrentScreen} fullscreen"
                : $"OUT → {_output?.CurrentScreen ?? "preview"}";

        var managerFaults = _modules?.ManagerFaultedModules;
        var renderFaulted = _render != null && managerFaults?.Contains(_render) == true;
        var outputFaulted = _output != null && managerFaults?.Contains(_output) == true;
        LedGl.Fill = (Brush)FindResource(_render?.Health == ModuleHealth.Healthy && !renderFaulted ? "Green" : "Red");
        LedProj.Fill = (Brush)FindResource(_output?.Health == ModuleHealth.Healthy && !outputFaulted ? "Green" : "Red");
        LedWall.Fill = WallLed.Background;
        var anyBad = managerFaults?.Count > 0 || _modules?.Modules.Any(m => m.Health != ModuleHealth.Healthy) == true;
        LedMid.Fill = (Brush)FindResource(anyBad ? "Amber" : "Green");
        StatusLed.Fill = LedMid.Fill;
    }

    private static string FmtTc(double seconds)
    {
        if (seconds < 0 || double.IsNaN(seconds) || double.IsInfinity(seconds)) seconds = 0;
        var t = TimeSpan.FromSeconds(seconds);
        var frames = (int)Math.Round((seconds - t.TotalSeconds) * 25.0);
        if (frames >= 25) { t = t.Add(TimeSpan.FromSeconds(1)); frames -= 25; }
        return $"{(int)t.TotalHours:D2}:{t.Minutes:D2}:{t.Seconds:D2}:{frames:D2}";
    }

    // Drag&drop estilo Sonomika/Arena: arquivos do Explorer caem direto na
    // grade de pads e viram layers na cena (mesmo caminho do picker).
    private void PadsDragOver(object sender, System.Windows.DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop) ? System.Windows.DragDropEffects.Copy : System.Windows.DragDropEffects.None;
        e.Handled = true;
    }

    private void PadsDrop(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetData(System.Windows.DataFormats.FileDrop) is not string[] files) return;
        var media = files.Where(Vj_S0le_0.Scenes.SceneModule.IsMediaFile).ToArray();
        if (media.Length == 0)
        {
            StatusText.Text = "Status: arraste apenas arquivos de mídia (vídeo/imagem)";
            return;
        }
        var added = AddVideoFilesToScene(media);
        StatusText.Text = added > 0
            ? $"Status: {added} clipe(s) adicionados aos pads"
            : "Status: arquivo(s) já estavam na cena";
        e.Handled = true;
    }
}
