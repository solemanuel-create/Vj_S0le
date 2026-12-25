using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MenuItem = System.Windows.Controls.MenuItem;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Vj_S0le_0.Render;
using Vj_S0le_0.Project;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 7 — chrome de menus: menu bar, devices overlay, ajuda guiada,
/// menu Saída (supersampling/media aspect/fullscreen/record/test card/
/// wall/program out/NDI out) e Dispositivos (drivers/hardware/protocolos).
/// Extraido de MainWindow.xaml.cs sem mudanca de logica
/// (partial class). _devicesPopulating migrou junto (uso exclusivo).
/// </summary>
public partial class MainWindow
{
    // ---- Menu bar + devices panel ----

    private void ExitMenu_Click(object sender, RoutedEventArgs e) => Close();

    private void EffectsMenu_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        if (FxShaderItem != null) FxShaderItem.IsChecked = _shader?.Enabled == true;
        if (FxGenItem != null) FxGenItem.IsChecked = _generative?.Enabled == true;
        SyncVideoOnlyButton();
    }

    private void FxToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem item) return;
        switch (item.Tag as string)
        {
            case "shader": _shader?.SetEnabled(_shader.Enabled != true); break;
            case "generative": _generative?.SetEnabled(_generative.Enabled != true); break;
            case "piano": _piano?.SetEnabled(_piano.Enabled != true); break;
            case "audio": _audio?.SetEnabled(_audio.Enabled != true); break;
            case "wall": WallShaders_Click(sender, e); break;
        }
        EffectsMenu_SubmenuOpened(sender, e);
    }

    private bool _devicesPopulating;

    private void DevicesMenu_Click(object sender, RoutedEventArgs e)
    {
        _devicesPopulating = true;
        try
        {
            MidiInCombo.ItemsSource = new[] { "(auto)" }.Concat(_midi?.InputDevices ?? Array.Empty<string>()).ToList();
            MidiOutCombo.ItemsSource = new[] { "(auto)" }.Concat(_midi?.OutputDevices ?? Array.Empty<string>()).ToList();
            AudioInCombo.ItemsSource = new[] { "(padrão)" }.Concat(_audio?.InputDeviceNames ?? (IReadOnlyList<string>)Array.Empty<string>()).ToList();
            MidiInCombo.SelectedItem = string.IsNullOrWhiteSpace(_midi?.Settings.InputDevice) ? "(auto)" : _midi.Settings.InputDevice;
            MidiOutCombo.SelectedItem = string.IsNullOrWhiteSpace(_midi?.Settings.OutputDevice) ? "(auto)" : _midi.Settings.OutputDevice;
            AudioInCombo.SelectedItem = string.IsNullOrWhiteSpace(_audio?.Settings.InputDevice) ? "(padrão)" : _audio.Settings.InputDevice;
            if (AudioInDriverCombo != null)
            {
                var drv = string.Equals(_audio?.Settings.InputDriver, "wasapi", StringComparison.OrdinalIgnoreCase) ? "wasapi" : "mme";
                foreach (var item in AudioInDriverCombo.Items.OfType<ComboBoxItem>())
                    if (string.Equals(item.Tag as string, drv, StringComparison.Ordinal)) { item.IsSelected = true; break; }
            }
        }
        finally { _devicesPopulating = false; }
        RefreshDeviceButtons();
        DevicesOverlay.Visibility = Visibility.Visible;
        _logger?.Info("[UI] devices panel opened");
    }

    private void DevicesClose_Click(object sender, RoutedEventArgs e) => DevicesOverlay.Visibility = Visibility.Collapsed;

    private void RefreshDeviceButtons()
    {
        DevPianoBtn.Content = $"PIANO {(_piano?.Enabled == true ? "ON" : "OFF")}";
        DevAudioBtn.Content = $"AUDIO {(_audio?.Enabled == true ? "ON" : "OFF")}";
        if (DevNdiOutBtn != null)
            DevNdiOutBtn.Content = new TextBlock
            {
                Text = $"NDI OUT {( _ndiSender?.Enabled == true ? "ON" : "OFF")} — '{_ndiSender?.SenderName}'",
                TextWrapping = TextWrapping.Wrap
            };
    }

    private void DevPiano_Click(object sender, RoutedEventArgs e)
    {
        _piano?.SetEnabled(_piano.Enabled != true);
        RefreshDeviceButtons();
    }

    private void DevAudio_Click(object sender, RoutedEventArgs e)
    {
        _audio?.SetEnabled(_audio.Enabled != true);
        RefreshDeviceButtons();
    }

    private void MidiInCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_devicesPopulating || MidiInCombo.SelectedItem is not string name) return;
        _midi?.SetInputDevice(name == "(auto)" ? "" : name);
    }

    private void MidiOutCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_devicesPopulating || MidiOutCombo.SelectedItem is not string name) return;
        _midi?.SetOutputDevice(name == "(auto)" ? "" : name);
    }

    private void AudioInCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_devicesPopulating || AudioInCombo.SelectedItem is not string name) return;
        _audio?.SetInputDevice(name == "(padrão)" ? "" : name);
    }

    // Driver de captura (schema v28): "mme" = waveIn validado, "wasapi" =
    // NAudio WasapiCapture shared mode na taxa nativa do endpoint.
    private void AudioInDriverCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_devicesPopulating || AudioInDriverCombo.SelectedItem is not ComboBoxItem item) return;
        var driver = item.Tag as string ?? "mme";
        _audio?.SetInputDriver(driver);
        // A lista de dispositivos muda de backend (nomes MME != endpoints WASAPI).
        _devicesPopulating = true;
        try
        {
            AudioInCombo.ItemsSource = new[] { "(padrão)" }.Concat(_audio?.InputDeviceNames ?? (IReadOnlyList<string>)Array.Empty<string>()).ToList();
            AudioInCombo.SelectedItem = "(padrão)";
        }
        finally { _devicesPopulating = false; }
        StatusText.Text = $"Status: captura {(driver == "wasapi" ? "WASAPI (taxa nativa)" : "MME / waveIn")}";
    }

    /// <summary>
    /// Abre o guia didático e salta para a seção pedida pelo menu. Antes os
    /// três itens (Ajuda/Atalhos/DMX) abriam o mesmo topo do overlay, então o
    /// usuário tinha de rolar ~600 px e não encontrava a explicação.
    /// </summary>
    private void ShowHelp(FrameworkElement? section = null)
    {
        if (HelpOverlay == null) return;
        HelpOverlay.Visibility = Visibility.Visible;
        if (section == null) return;
        HelpOverlay.UpdateLayout();
        section.BringIntoView();
    }

    private void WallHelpMenu_Click(object sender, RoutedEventArgs e) => ShowHelp(HelpSecWall);

    private void ShortcutsMenu_Click(object sender, RoutedEventArgs e) => ShowHelp(HelpSecShortcuts);

    private void HelpMenu_Click(object sender, RoutedEventArgs e) => ShowHelp(HelpSecIntro);

    private void DmxHelpMenu_Click(object sender, RoutedEventArgs e) => ShowHelp(HelpSecDmx);

    // ---- Menu Saída: supersampling, media aspect, fullscreen, record, test card, wall, program/NDI out ----

    private void OptionsMenu_SubmenuOpened(object sender, RoutedEventArgs e) => SyncOptionsMenu();

    private void SyncOptionsMenu()
    {
        if (MainMenuBar == null) return;
        var scale = _render?.RenderScale ?? 1f;
        var mode = _render?.MediaMode ?? Vj_S0le_0.Render.MediaFillMode.Fill;
        var fxScale = _project?.Current.Shader.LayerFxResolutionScale ?? 1.0;
        // Varre a barra inteira (não só um menu): os itens com Tag scale:/
        // media:/out: podem estar em qualquer menu depois da reorganização
        // Opções→Saída/Dispositivos — SyncOptionItem ignora os demais Tags.
        foreach (var item in MainMenuBar.Items.OfType<MenuItem>())
            SyncOptionItem(item, scale, mode, fxScale);
    }

    private void SyncOptionItem(MenuItem item, float scale, Vj_S0le_0.Render.MediaFillMode mode, double fxScale)
    {
        if (item.Tag is string tag)
        {
            if (tag.StartsWith("scale:", StringComparison.Ordinal)
                && float.TryParse(tag[6..], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var s))
                item.IsChecked = Math.Abs(scale - s) < 0.01f;
            else if (tag == "media:fill") item.IsChecked = mode == Vj_S0le_0.Render.MediaFillMode.Fill;
            else if (tag == "media:fit") item.IsChecked = mode == Vj_S0le_0.Render.MediaFillMode.Fit;
            else if (tag.StartsWith("fxres:", StringComparison.Ordinal) && double.TryParse(tag[6..], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var fxs)) item.IsChecked = Math.Abs(fxScale - fxs) < 0.01;
            else if (tag == "out:record") item.IsChecked = _recorder is { IsRecording: true };
            else if (tag == "out:testcard") item.IsChecked = _advancedOutput?.TestCardEnabled == true;
        }
        foreach (var sub in item.Items.OfType<MenuItem>()) SyncOptionItem(sub, scale, mode, fxScale);
    }

    private void OptScale_Click(object sender, RoutedEventArgs e)
    {
        if (_render == null || sender is not MenuItem { Tag: string tag } || !tag.StartsWith("scale:", StringComparison.Ordinal)) return;
        if (!float.TryParse(tag[6..], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var s)) return;
        _render.RenderScale = Math.Clamp(s, 1f, 4f);
        SyncOptionsMenu();
        StatusText.Text = $"Status: supersampling {_render.RenderScale:0.##}x";
    }

    private void OptLayerFxResolution_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: string tag } || !tag.StartsWith("fxres:", StringComparison.Ordinal)) return;
        if (!double.TryParse(tag[6..], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var scale)) return;
        var value = Math.Clamp(scale, 0.25, 2.0);
        if (_project?.Current.Shader == null) return;
        _project.Current.Shader.LayerFxResolutionScale = value;
        _project.MarkDirty("layer-fx-resolution");
        if (_render != null) _render.LayerFxResolutionScale = value;
        SyncOptionsMenu();
        StatusText.Text = $"Status: FX por layer {value:0.##}×";
    }
    private void OptMediaMode_Click(object sender, RoutedEventArgs e)
    {
        if (_render == null || sender is not MenuItem { Tag: string tag }) return;
        _render.MediaMode = tag == "media:fit"
            ? Vj_S0le_0.Render.MediaFillMode.Fit
            : Vj_S0le_0.Render.MediaFillMode.Fill;
        SyncOptionsMenu();
        StatusText.Text = $"Status: mídia {_render.MediaMode}";
    }

    private void OptFullscreen_Click(object sender, RoutedEventArgs e)
    {
        ToggleProjectorFullscreen();
    }

    private void OptRecord_Click(object sender, RoutedEventArgs e) => ToggleRecording();

    private void ToggleTestCard()
    {
        if (_advancedOutput == null) return;
        _advancedOutput.SetTestCard(!_advancedOutput.TestCardEnabled);
        StatusText.Text = $"Status: test card {(_advancedOutput.TestCardEnabled ? "on" : "off")}";
    }

    private void OptTestCard_Click(object sender, RoutedEventArgs e)
    {
        if (_advancedOutput != null) ToggleTestCard();
        SyncOptionsMenu();
    }

}
