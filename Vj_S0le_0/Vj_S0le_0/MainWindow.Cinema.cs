using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Vj_S0le_0.Cinema;
using Vj_S0le_0.Project;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 15 — transporte cinema: play/stop/speed, TAP tempo, cues
/// (add/delete/apply) e setlist. Extraido de MainWindow.xaml.cs sem mudanca
/// de logica (partial class). _tapTimes migrou junto.
/// </summary>
public partial class MainWindow
{
    // ---- handlers ----

    private void PrevSceneBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null || _project == null) return;
        var n = _project.Current.Scenes.Count;
        if (n == 0) return;
        _scenes.SwitchTo((_scenes.ActiveSceneIndex - 1 + n) % n);
        _sceneSig = ""; _layerSig = "";
    }

    private void CinemaPlayBtn_Click(object sender, RoutedEventArgs e) => _cinema?.TogglePlay();
    private void CinemaStopBtn_Click(object sender, RoutedEventArgs e) => _cinema?.Stop();

    private void CinemaSpeedSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _cinema == null || _project == null) return;
        _cinema.SetSpeed(e.NewValue);
        if (CinemaSpeedText != null) CinemaSpeedText.Text = $"{_cinema.Settings.Speed:0.##}x";
        _project.MarkDirty("ui-cinema-speed");
    }

    // Tap tempo — consenso das referências (UltimateVJ, Mixxx, LMMS, makepad):
    // mínimo 4 toques, janela de 8, gap >2.5s reinicia a série, intervalos
    // <0.12s são ignorados (bounce), mediana dos intervalos → BPM, clamp 20–300.
    private readonly List<DateTimeOffset> _tapTimes = new();
    private const double TapMaxGapSecs = 2.5;
    private const double TapMinIntervalSecs = 0.12;

    private void CinemaTapBtn_Click(object sender, RoutedEventArgs e)
    {
        var now = DateTimeOffset.UtcNow;
        if (_tapTimes.Count > 0 && (now - _tapTimes[^1]).TotalSeconds > TapMaxGapSecs)
            _tapTimes.Clear();
        _tapTimes.Add(now);
        if (_tapTimes.Count > 8) _tapTimes.RemoveAt(0);
        if (_tapTimes.Count < 4) return;

        var intervals = new List<double>(_tapTimes.Count - 1);
        for (var i = 1; i < _tapTimes.Count; i++)
        {
            var d = (_tapTimes[i] - _tapTimes[i - 1]).TotalSeconds;
            if (d >= TapMinIntervalSecs) intervals.Add(d);
        }
        if (intervals.Count < 3) return;
        intervals.Sort();
        var bpm = 60.0 / intervals[intervals.Count / 2];
        if (bpm < 20 || bpm > 300) return;
        _cinema?.SetBpm(Math.Round(bpm * 2) / 2);
        StatusText.Text = $"Status: tap tempo {bpm:F1} BPM";
    }

    private void NextCueBtn_Click(object sender, RoutedEventArgs e)
    {
        var fired = _cinema?.FireNextCue();
        if (fired == null) StatusText.Text = "Status: cinema sem cue pendente";
    }

    private void CinemaLtcBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_cinema == null) return;
        _cinema.ToggleLtcSync();
        StatusText.Text = $"Status: cinema LTC {(_cinema.Settings.LtcSync ? "sync ON (SMPTE audio)" : "off")}";
        RefreshCinemaPanel();
    }

    private void CinemaSetlistCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_uiSync || _cinema == null) return;
        if (CinemaSetlistCombo?.SelectedItem is not string name || string.IsNullOrWhiteSpace(name)) return;
        if (string.Equals(name, _cinema.Settings.ActiveSetlist, StringComparison.OrdinalIgnoreCase)) return;
        if (_cinema.LoadSetlist(name))
        {
            StatusText.Text = $"Status: setlist -> {name} ({_cinema.Settings.Cues.Count} cues)";
            RefreshCinemaPanel();
        }
    }

    private void CinemaSetlistBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_cinema == null || sender is not Button { Tag: string tag }) return;
        switch (tag)
        {
            case "setlist-prev":
            case "setlist-next":
                var dir = tag == "setlist-next" ? 1 : -1;
                var name = _cinema.StepSetlist(dir);
                StatusText.Text = name != null
                    ? $"Status: setlist -> {name} ({_cinema.Settings.Cues.Count} cues)"
                    : "Status: sem setlists salvas";
                break;
            case "setlist-save":
            {
                var typed = CinemaSetlistNameBox?.Text?.Trim();
                var setName = !string.IsNullOrWhiteSpace(typed)
                    ? typed
                    : (!string.IsNullOrWhiteSpace(_cinema.Settings.ActiveSetlist)
                        ? _cinema.Settings.ActiveSetlist
                        : $"song-{_cinema.Settings.Setlists.Count + 1}");
                _cinema.SaveSetlist(setName);
                if (CinemaSetlistNameBox != null) CinemaSetlistNameBox.Text = setName;
                StatusText.Text = $"Status: setlist '{setName}' salva ({_cinema.Settings.Cues.Count} cues)";
                break;
            }
            case "setlist-delete":
            {
                var target = !string.IsNullOrWhiteSpace(CinemaSetlistNameBox?.Text)
                    ? CinemaSetlistNameBox!.Text.Trim()
                    : _cinema.Settings.ActiveSetlist;
                if (string.IsNullOrWhiteSpace(target)) { StatusText.Text = "Status: sem setlist ativa para remover"; break; }
                var removed = _cinema.DeleteSetlist(target);
                StatusText.Text = removed
                    ? $"Status: setlist '{target}' removida"
                    : $"Status: setlist '{target}' nao encontrada";
                if (removed && CinemaSetlistNameBox != null) CinemaSetlistNameBox.Text = _cinema.Settings.ActiveSetlist ?? "";
                break;
            }
            case "setlist-rename":
            {
                var from = _cinema.Settings.ActiveSetlist;
                var to = CinemaSetlistNameBox?.Text?.Trim();
                if (string.IsNullOrWhiteSpace(from)) { StatusText.Text = "Status: sem setlist ativa para renomear"; break; }
                if (string.IsNullOrWhiteSpace(to)) { StatusText.Text = "Status: informe o novo nome da setlist"; break; }
                var ok = _cinema.RenameSetlist(from, to);
                StatusText.Text = ok ? $"Status: setlist '{from}' -> '{to}'" : $"Status: nao foi possivel renomear '{from}'";
                break;
            }
            case "setlist-dup":
            {
                var src = _cinema.Settings.ActiveSetlist;
                var to = CinemaSetlistNameBox?.Text?.Trim();
                if (string.IsNullOrWhiteSpace(src)) { StatusText.Text = "Status: sem setlist ativa para duplicar"; break; }
                if (string.IsNullOrWhiteSpace(to) || string.Equals(to, src, StringComparison.OrdinalIgnoreCase))
                    to = src + "-copy";
                var dup = _cinema.DuplicateSetlist(src, to);
                if (dup != null && CinemaSetlistNameBox != null) CinemaSetlistNameBox.Text = dup.Name;
                StatusText.Text = dup != null ? $"Status: setlist '{src}' duplicada -> '{dup.Name}'" : "Status: nao foi possivel duplicar (nome ja existe?)";
                break;
            }
            case "setlist-auto":
                _cinema.ToggleAutoNext();
                StatusText.Text = $"Status: auto-avanco setlist {(_cinema.Settings.AutoNext ? "ON" : "OFF")}";
                break;
        }
        RefreshCinemaPanel();
    }

    private void CueActionBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string action })
            _cueAction = action;
        RefreshCinemaPanel();
    }

    private void AddCueBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_cinema == null) return;
        var target = CueTargetBox?.Text?.Trim() ?? "";
        double? value = null;
        if (_cueAction == "layer.opacity"
            && double.TryParse(CueValueBox?.Text,
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var v))
            value = Math.Clamp(v, 0, 1);
        var cue = _cinema.AddCue(_cinema.Position, _cueAction,
            string.IsNullOrEmpty(target) ? "0" : target, value);
        _cinemaSelectedCueId = cue.Id;
        StatusText.Text = $"Status: cue + {_cueAction}:{cue.Target} @{cue.Time:F1}s";
        RefreshCinemaPanel();
    }

    private void DeleteCueBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_cinema == null) return;
        var id = _cinemaSelectedCueId ?? _cinema.NextCue()?.Id;
        if (id == null) { StatusText.Text = "Status: sem cue para remover"; return; }
        if (_cinema.RemoveCue(id))
        {
            if (_cinemaSelectedCueId == id) _cinemaSelectedCueId = null;
            StatusText.Text = "Status: cue removido";
            RefreshCinemaPanel();
        }
    }

    private void ApplyCueEditBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_cinema == null) return;
        var id = _cinemaSelectedCueId ?? _cinema.NextCue()?.Id;
        if (id == null) { StatusText.Text = "Status: selecione um cue para editar"; return; }
        var cue = _cinema.FindCue(id);
        if (cue == null) { StatusText.Text = "Status: cue nao encontrado"; return; }

        if (double.TryParse(CueTimeBox?.Text,
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var tCue))
            cue.Time = Math.Clamp(tCue, 0, _cinema.Duration);

        var target = CueTargetBox?.Text?.Trim();
        if (!string.IsNullOrEmpty(target)) cue.Target = target;

        cue.Action = _cueAction;
        if (_cueAction == "layer.opacity"
            && double.TryParse(CueValueBox?.Text,
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var v))
            cue.Value = Math.Clamp(v, 0, 1);
        else if (_cueAction != "layer.opacity")
            cue.Value = null;

        _cinemaSelectedCueId = cue.Id;
        _cinema.ResortCues();
        StatusText.Text = $"Status: cue editado {cue.Action}:{cue.Target} @{cue.Time:F1}s";
        RefreshCinemaPanel();
    }

}
