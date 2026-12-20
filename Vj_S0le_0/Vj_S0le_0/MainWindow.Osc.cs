using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Vj_S0le_0.Core;
using Vj_S0le_0.Project;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 4 — painel // OSC (Fase 19): roteador HandleOscCommand e handlers
/// de UI do painel (portas, Hz, editor, RefreshOscPanel). Extraido de
/// MainWindow.xaml.cs sem mudanca de logica (partial class). O campo
/// _syncingOscUi migrou junto — uso exclusivo neste painel.
/// </summary>
public partial class MainWindow
{
    private bool _syncingOscUi;

    // ---------- // OSC (Fase 19) ----------

    /// <summary>Roteia comandos OSC de entrada para os módulos reais.
    /// Endereços: /vj/scene/switch (f|i = índice), /vj/gen/mode (s),
    /// /vj/gen/enabled (f|i), /vj/cinema/play|pause|stop|toggle (bang).</summary>
    private bool HandleOscCommand(string address, IReadOnlyList<object> args)
    {
        var a = (address ?? "").Trim().ToLowerInvariant();
        switch (a)
        {
            case "/vj/scene/switch" or "/vj/scene/goto":
            {
                var scenes = _scenes;
                var proj = _project;
                if (scenes == null || proj == null || args.Count == 0) return false;
                int idx = args[0] switch
                {
                    float f => (int)MathF.Round(f),
                    double d => (int)Math.Round(d),
                    int i => i,
                    _ => -1
                };
                if (idx < 0 || idx >= scenes.SceneCount) return false;
                Dispatcher.Invoke(() =>
                {
                    scenes.SwitchTo(idx);
                    StatusText.Text = $"Status: osc scene → {proj.Current.Scenes[idx].Name}";
                });
                return true;
            }
            case "/vj/gen/mode":
            {
                var gen = _generative;
                if (gen == null || args.Count == 0) return false;
                var mode = args[0]?.ToString();
                if (!Generative.GenerativeModule.IsValidModeName(mode)) return false;
                Dispatcher.Invoke(() =>
                {
                    gen.SelectMode(mode!);
                    StatusText.Text = $"Status: osc gen → {mode}";
                });
                return true;
            }
            case "/vj/gen/enabled":
            {
                var gen = _generative;
                if (gen == null || args.Count == 0) return false;
                var v = args[0] switch
                {
                    float f => f,
                    double d => (float)d,
                    int i => i,
                    string s when float.TryParse(s, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var p) => p,
                    _ => -1f
                };
                if (v < 0f) return false;
                var on = v > 0.5f;
                Dispatcher.Invoke(() => gen.SetEnabled(on));
                return true;
            }
            case "/vj/hand/lm" or "/vj/hand/landmarks":
            {
                // Hand tracking (Fase 24): stream de landmarks MediaPipe do
                // sidecar tools/handtrack — dados, não comando; barato na
                // thread OscIn (parse + troca de referência).
                var tracking = _tracking;
                if (tracking == null) return false;
                tracking.SetHandFrame(args);
                return true;
            }
            case "/vj/cinema/play":
            case "/vj/cinema/pause":
            case "/vj/cinema/stop":
            case "/vj/cinema/toggle":
            {
                var cinema = _cinema;
                if (cinema == null) return false;
                Dispatcher.Invoke(() =>
                {
                    switch (a)
                    {
                        case "/vj/cinema/play": cinema.Play(); break;
                        case "/vj/cinema/pause": cinema.Pause(); break;
                        case "/vj/cinema/stop": cinema.Stop(); break;
                        default: cinema.TogglePlay(); break;
                    }
                });
                return true;
            }
        }
        return false;
    }

    private void OscBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_osc == null) return;
        var s = _osc.Settings;
        s.Enabled = !s.Enabled;
        _project?.MarkDirty();
        RefreshOscPanel();
        StatusText.Text = $"Status: osc {(s.Enabled ? "on" : "off")}";
    }

    private void OscOutHost_Commit(object sender, RoutedEventArgs e)
    {
        if (_osc == null || _syncingOscUi) return;
        var s = _osc.Settings;
        var v = OscOutHostBox.Text.Trim();
        if (v.Length == 0) v = "127.0.0.1";
        if (s.OutHost == v) return;
        s.OutHost = v;
        _project?.MarkDirty();
    }

    private void OscOutPort_Commit(object sender, RoutedEventArgs e)
    {
        if (_osc == null || _syncingOscUi) return;
        var s = _osc.Settings;
        if (int.TryParse(OscOutPortBox.Text.Trim(), out var p) && p >= 1 && p <= 65535 && p != s.OutPort)
        {
            s.OutPort = p;
            _project?.MarkDirty();
        }
    }

    private void OscInPort_Commit(object sender, RoutedEventArgs e)
    {
        if (_osc == null || _syncingOscUi) return;
        var s = _osc.Settings;
        if (int.TryParse(OscInPortBox.Text.Trim(), out var p) && p >= 0 && p <= 65535 && p != s.InPort)
        {
            s.InPort = p;
            _project?.MarkDirty();
            _osc.RestartReceiver();
        }
    }

    private void OscHz_Commit(object sender, RoutedEventArgs e)
    {
        if (_osc == null || _syncingOscUi) return;
        var s = _osc.Settings;
        if (double.TryParse(OscHzBox.Text.Trim(), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var hz)
            && hz >= 1 && hz <= 60 && Math.Abs(hz - s.OutHz) > 0.01)
        {
            s.OutHz = hz;
            _project?.MarkDirty();
        }
    }

    private void OscTimetag_Click(object sender, RoutedEventArgs e)
    {
        if (_osc == null || _syncingOscUi) return;
        var s = _osc.Settings;
        s.Timetag = OscTimetagChk?.IsChecked == true;
        _project?.MarkDirty();
    }

    private void OscEditor_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter)
            (sender as UIElement)?.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.Next));
    }

    private void RefreshOscPanel()
    {
        var s = _osc?.Settings;
        _syncingOscUi = true;
        try
        {
            if (OscBtn != null && OscBtnText != null && s != null)
            {
                OscBtn.Style = (Style)FindResource(s.Enabled ? "SegBtnOn" : "SegBtn");
                OscBtnText.Text = s.Enabled ? "ON" : "OFF";
            }
            if (OscOutHostBox != null && s != null && OscOutHostBox.Text != s.OutHost)
                OscOutHostBox.Text = s.OutHost;
            if (OscOutPortBox != null && s != null)
            {
                var t = s.OutPort.ToString();
                if (OscOutPortBox.Text != t) OscOutPortBox.Text = t;
            }
            if (OscInPortBox != null && s != null)
            {
                var t = s.InPort.ToString();
                if (OscInPortBox.Text != t) OscInPortBox.Text = t;
            }
            if (OscHzBox != null && s != null)
            {
                var t = s.OutHz.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                if (OscHzBox.Text != t) OscHzBox.Text = t;
            }
            if (OscTimetagChk != null && s != null && OscTimetagChk.IsChecked != s.Timetag)
                OscTimetagChk.IsChecked = s.Timetag;
            if (OscInfoText != null && s != null)
            {
                var dir = $"→{s.OutHost}:{s.OutPort} @{s.OutHz:0}Hz";
                var inn = s.InPort > 0 ? $" ←:{s.InPort}" : "";
                OscInfoText.Text = s.Enabled ? dir + inn : "off";
                if (s.Enabled && OscSectionExp is { IsExpanded: false })
                    OscSectionExp.IsExpanded = true;
            }
            if (OscStatusText != null)
            {
                if (_osc == null || s == null || !s.Enabled)
                    OscStatusText.Text = "";
                else
                {
                    var rx = _osc.RxCount > 0 ? $" · rx {_osc.RxCount} ({_osc.LastRxAddress})" : "";
                    var err = _osc.Health == ModuleHealth.Degraded ? $"degraded: {_osc.LastError}" : "";
                    OscStatusText.Text = $"tx {_osc.TxCount} · udp{rx}{err}";
                }
            }
        }
        finally { _syncingOscUi = false; }
    }

}
