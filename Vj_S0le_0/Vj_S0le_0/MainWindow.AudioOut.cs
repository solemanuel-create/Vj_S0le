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
/// I7 fatia 22 — AUDIO OUTPUT: WASAPI monitor, devices, EQ, react, presets, SyncAudioUi. Extraido de MainWindow.xaml.cs sem mudanca de logica
/// (partial class — I7).
/// </summary>
public partial class MainWindow
{
    // ---- AUDIO OUTPUT (WASAPI monitor) -------------------------------------

    private Audio.AudioOutputDevice? _audioOut;
    private bool _audioOutDevicesLoaded;
    private string _audioOutDevicesBackend = "";

    /// <summary>Lazy: WASAPI so' sobe quando ha settings/midia para tocar.</summary>
    private Audio.AudioOutputDevice AudioOut
    {
        get
        {
            if (_audioOut == null)
            {
                _audioOut = new Audio.AudioOutputDevice(_logger);
                _player.Output = _audioOut;
            }
            return _audioOut;
        }
    }

    private void ApplyAudioOutputSettings()
    {
        var s = _project?.Current?.Audio;
        if (s == null) return;
        var o = AudioOut;
        o.SetBackend(s.OutputDriver ?? "wasapi");
        o.SetDevice(s.OutputDevice ?? "");
        o.Volume = (float)s.OutputVolume;
        o.EqLowDb = (float)s.EqLowDb;
        o.EqMidDb = (float)s.EqMidDb;
        o.EqHiDb = (float)s.EqHiDb;
    }

    private string CurrentAudioBackend =>
        Audio.AudioOutputDevice.IsValidBackend(_project?.Current?.Audio?.OutputDriver)
            ? _project!.Current.Audio.OutputDriver! : "wasapi";

    private void RefreshAudioOutDevices()
    {
        if (AudioOutCombo == null) return;
        var backend = CurrentAudioBackend;
        var selected = AudioOutCombo.SelectedItem is ComboBoxItem ci ? ci.Tag as string : "";
        AudioOutCombo.Items.Clear();
        var defLabel = backend switch
        {
            "asio" => "(primeiro driver ASIO)",
            "mme" => "(padrao do Windows)",
            _ => "(padrao do Windows)"
        };
        AudioOutCombo.Items.Add(new ComboBoxItem { Content = defLabel, Tag = "" });
        foreach (var ep in Audio.AudioOutputDevice.EnumerateDevices(backend))
        {
            var name = ep.Name.Length > 44 ? ep.Name[..44] + "…" : ep.Name;
            AudioOutCombo.Items.Add(new ComboBoxItem { Content = name, Tag = ep.Id, ToolTip = ep.Name });
        }
        foreach (ComboBoxItem item in AudioOutCombo.Items)
            if (string.Equals(item.Tag as string, selected, StringComparison.Ordinal))
            { item.IsSelected = true; break; }
        _audioOutDevicesBackend = backend;
        _audioOutDevicesLoaded = true;
    }

    private void AudioDriverCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingAudioUi || _project == null || AudioDriverCombo.SelectedItem is not ComboBoxItem item) return;
        var driver = item.Tag as string ?? "wasapi";
        var audio = _project.Current.Audio;
        if (string.Equals(audio.OutputDriver, driver, StringComparison.Ordinal)) return;
        audio.OutputDriver = driver;
        audio.OutputDevice = ""; // id do backend anterior nao vale no novo
        _project.MarkDirty("audio-out");
        AudioOut.SetBackend(driver);
        AudioOut.SetDevice("");
        AudioOut.EnsureStarted(); // abre ja' — feedback imediato se o driver falhar
        _audioOutDevicesLoaded = false;
        RefreshAudioOutDevices();
        if (AudioOutCombo != null)
            foreach (ComboBoxItem ci in AudioOutCombo.Items)
                if (string.Equals(ci.Tag as string, "", StringComparison.Ordinal)) { ci.IsSelected = true; break; }
        StatusText.Text = $"Status: driver de saida '{item.Content}' — dispositivo: padrao";
    }

    private void AudioOutRefresh_Click(object sender, RoutedEventArgs e)
    {
        _audioOutDevicesLoaded = false;
        RefreshAudioOutDevices();
    }

    private void AudioOutCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingAudioUi || _project == null || AudioOutCombo.SelectedItem is not ComboBoxItem item) return;
        var id = item.Tag as string ?? "";
        if (string.Equals(_project.Current.Audio.OutputDevice, id, StringComparison.Ordinal)) return;
        _project.Current.Audio.OutputDevice = id;
        _project.MarkDirty("audio-out");
        AudioOut.SetDevice(id);
        AudioOut.EnsureStarted(); // reabre no device novo na hora
        StatusText.Text = $"Status: saida '{(id.Length == 0 ? "padrao" : item.Content)}'";
    }

    private void AudioOutVol_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncingAudioUi || _project == null || AudioOutVolSlider == null) return;
        _project.Current.Audio.OutputVolume = AudioOutVolSlider.Value / 100.0;
        if (AudioOutVolText != null) AudioOutVolText.Text = $"{AudioOutVolSlider.Value:F0}%";
        _project.MarkDirty("audio-out");
        AudioOut.Volume = (float)(AudioOutVolSlider.Value / 100.0);
    }

    private void AudioEqLow_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        => AudioEqChanged("eq_low_db", AudioEqLowSlider, AudioEqLowText, v => AudioOut.EqLowDb = v);
    private void AudioEqMid_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        => AudioEqChanged("eq_mid_db", AudioEqMidSlider, AudioEqMidText, v => AudioOut.EqMidDb = v);
    private void AudioEqHi_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        => AudioEqChanged("eq_hi_db", AudioEqHiSlider, AudioEqHiText, v => AudioOut.EqHiDb = v);

    private void AudioEqChanged(string field, Slider slider, TextBlock? text, Action<float> apply)
    {
        if (_syncingAudioUi || _project == null || slider == null) return;
        var v = (float)slider.Value;
        var s = _project.Current.Audio;
        if (field == "eq_low_db") s.EqLowDb = v;
        else if (field == "eq_mid_db") s.EqMidDb = v;
        else s.EqHiDb = v;
        if (text != null) text.Text = $"{v:+0;-0;0}dB";
        _project.MarkDirty("audio-out");
        apply(v);
    }

    private bool _syncingAudioUi;

    private void AudioReact_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingAudioUi || _audio == null || AudioReactCombo.SelectedItem is not ComboBoxItem item) return;
        if (double.TryParse(item.Tag as string, NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
            _audio.SetReactivity(v);
    }

    private void SyncAudioUi()
    {
        var s = _audio?.Settings;
        if (s == null) return;
        _syncingAudioUi = true;
        try
        {
            if (AudioPresetCombo != null)
                foreach (var item in AudioPresetCombo.Items.OfType<ComboBoxItem>())
                    item.IsSelected = string.Equals(item.Tag as string, s.Preset, StringComparison.OrdinalIgnoreCase)
                        || (s.Preset.Length == 0 && item.Tag as string == "");
            if (AudioReactCombo != null)
                foreach (var item in AudioReactCombo.Items.OfType<ComboBoxItem>())
                    if (double.TryParse(item.Tag as string, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
                        && Math.Abs(v - s.Reactivity) < 0.01)
                        item.IsSelected = true;
        }
        finally { _syncingAudioUi = false; }

        // Monitor OUT: devices + sliders do projeto.
        var ps = _project?.Current?.Audio;
        if (ps != null)
        {
            if (!_audioOutDevicesLoaded || _audioOutDevicesBackend != CurrentAudioBackend)
                RefreshAudioOutDevices();
            _syncingAudioUi = true;
            try
            {
                if (AudioDriverCombo != null)
                    foreach (ComboBoxItem item in AudioDriverCombo.Items)
                        if (string.Equals(item.Tag as string, ps.OutputDriver ?? "wasapi", StringComparison.Ordinal))
                        { item.IsSelected = true; break; }
                if (AudioOutCombo != null)
                    foreach (ComboBoxItem item in AudioOutCombo.Items)
                        if (string.Equals(item.Tag as string, ps.OutputDevice ?? "", StringComparison.Ordinal))
                        { item.IsSelected = true; break; }
                if (AudioOutVolSlider != null)
                {
                    AudioOutVolSlider.Value = Math.Clamp(ps.OutputVolume * 100.0, 0, 125);
                    if (AudioOutVolText != null) AudioOutVolText.Text = $"{AudioOutVolSlider.Value:F0}%";
                }
                SetEqSlider(AudioEqLowSlider, AudioEqLowText, ps.EqLowDb);
                SetEqSlider(AudioEqMidSlider, AudioEqMidText, ps.EqMidDb);
                SetEqSlider(AudioEqHiSlider, AudioEqHiText, ps.EqHiDb);
            }
            finally { _syncingAudioUi = false; }
            ApplyAudioOutputSettings();
        }
    }

    private static void SetEqSlider(Slider? slider, TextBlock? text, double db)
    {
        if (slider == null) return;
        slider.Value = Math.Clamp(db, -15.0, 15.0);
        if (text != null) text.Text = $"{slider.Value:+0;-0;0}dB";
    }

    private void AudioPreset_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingAudioUi || _audio == null || AudioPresetCombo.SelectedItem is not ComboBoxItem item) return;
        var name = item.Tag as string ?? item.Content?.ToString() ?? "";
        if (name.Length > 0) _audio.ApplyPreset(name);
    }

}
