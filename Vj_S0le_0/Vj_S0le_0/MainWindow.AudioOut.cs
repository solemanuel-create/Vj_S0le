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
        // Sem EQ no monitor: saida e' bit-transparent. Os sliders LOW/MID/HI
        // sao ganho visual de banda (Audio.Band*Db) — aplicados no AudioModule.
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
        if (_uiSyncGuards.IsActive(UiSyncArea.Audio) || _project == null || AudioDriverCombo.SelectedItem is not ComboBoxItem item) return;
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
        if (_uiSyncGuards.IsActive(UiSyncArea.Audio) || _project == null || AudioOutCombo.SelectedItem is not ComboBoxItem item) return;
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
        if (_uiSyncGuards.IsActive(UiSyncArea.Audio) || _project == null || AudioOutVolSlider == null) return;
        _project.Current.Audio.OutputVolume = AudioOutVolSlider.Value / 100.0;
        if (AudioOutVolText != null) AudioOutVolText.Text = $"{AudioOutVolSlider.Value:F0}%";
        _project.MarkDirty("audio-out");
        AudioOut.Volume = (float)(AudioOutVolSlider.Value / 100.0);
    }

    private void AudioBandLow_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        => AudioBandChanged("band_low_db", AudioBandLowSlider, AudioBandLowText);
    private void AudioBandMid_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        => AudioBandChanged("band_mid_db", AudioBandMidSlider, AudioBandMidText);
    private void AudioBandHi_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        => AudioBandChanged("band_high_db", AudioBandHiSlider, AudioBandHiText);

    /// <summary>Sliders de ganho visual por banda: persistem em
    /// Audio.Band*Db e o AudioModule aplica no nivel das bandas a cada
    /// frame — a saida de audio nao e' tocada.</summary>
    private void AudioBandChanged(string field, Slider slider, TextBlock? text)
    {
        if (_uiSyncGuards.IsActive(UiSyncArea.Audio) || _project == null || slider == null) return;
        var v = (float)slider.Value;
        var s = _project.Current.Audio;
        if (field == "band_low_db") s.BandLowDb = v;
        else if (field == "band_mid_db") s.BandMidDb = v;
        else s.BandHighDb = v;
        if (text != null) text.Text = $"{v:+0;-0;0}dB";
        _project.MarkDirty("audio-band");
    }

    private void AudioReact_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_uiSyncGuards.IsActive(UiSyncArea.Audio) || _audio == null || AudioReactCombo.SelectedItem is not ComboBoxItem item) return;
        if (double.TryParse(item.Tag as string, NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
            _audio.SetReactivity(v);
    }

    private void SyncAudioUi()
    {
        var s = _audio?.Settings;
        if (s == null) return;
        using (_uiSyncGuards.Begin(UiSyncArea.Audio))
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

        // Monitor OUT: devices + sliders do projeto.
        var ps = _project?.Current?.Audio;
        if (ps != null)
        {
            if (!_audioOutDevicesLoaded || _audioOutDevicesBackend != CurrentAudioBackend)
                RefreshAudioOutDevices();
            using (_uiSyncGuards.Begin(UiSyncArea.Audio))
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
                SetEqSlider(AudioBandLowSlider, AudioBandLowText, ps.BandLowDb);
                SetEqSlider(AudioBandMidSlider, AudioBandMidText, ps.BandMidDb);
                SetEqSlider(AudioBandHiSlider, AudioBandHiText, ps.BandHighDb);
            }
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
        if (_uiSyncGuards.IsActive(UiSyncArea.Audio) || _audio == null || AudioPresetCombo.SelectedItem is not ComboBoxItem item) return;
        var name = item.Tag as string ?? item.Content?.ToString() ?? "";
        if (name.Length > 0) _audio.ApplyPreset(name);
    }

}
