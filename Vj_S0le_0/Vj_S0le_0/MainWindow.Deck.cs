using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Orientation = System.Windows.Controls.Orientation;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Vj_S0le_0.Project;
using Vj_S0le_0.Scenes;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 12 — DECK: transition mode/duracao, crossfader A/B manual,
/// faders de opacidade por layer e thumbnails de cena. Extraido de
/// MainWindow.xaml.cs sem mudanca de logica (partial class). Campos
/// _deckUiSuspend/_xfaderUiSuspend/_deckFaderSig/_deckThumbs/_sceneThumbs/
/// _deckFaders/_deckFaderVals migraram junto.
/// </summary>
public partial class MainWindow
{
    // ---- DECK strip: transition mode + duration (persisted via Settings.TransitionMs) ----

    private bool _deckUiSuspend;
    private readonly Dictionary<int, System.Windows.Controls.Image> _deckThumbs = new();
    private readonly Dictionary<int, System.Windows.Controls.Image> _sceneThumbs = new();

    // RenderModule fires this on the UI thread (CompositionTarget.Rendering).
    private void OnSceneThumbnailReady(int index, byte[] bgra, int w, int h)
    {
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, bgra, w * 4);
        bmp.Freeze();
        if (_deckThumbs.TryGetValue(index, out var deckImg)) deckImg.Source = bmp;
        if (_sceneThumbs.TryGetValue(index, out var sceneImg)) sceneImg.Source = bmp;
    }

    private void DeckCutBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null) return;
        _deckUiSuspend = true;
        _scenes.SetTransitionMs(0);
        if (DeckTransSlider != null) DeckTransSlider.Value = 0;
        _deckUiSuspend = false;
        RefreshDeckTransUi();
    }

    private void DeckFadeBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null) return;
        var ms = Math.Max(50, (int)Math.Round(DeckTransSlider?.Value ?? 200));
        _deckUiSuspend = true;
        _scenes.SetTransitionKind("fade");
        _scenes.SetTransitionMs(ms);
        if (DeckTransSlider != null) DeckTransSlider.Value = ms;
        _deckUiSuspend = false;
        RefreshDeckTransUi();
    }

    private void DeckWipeBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null) return;
        var ms = Math.Max(50, (int)Math.Round(DeckTransSlider?.Value ?? 200));
        _deckUiSuspend = true;
        _scenes.SetTransitionKind("wipe");
        _scenes.SetTransitionMs(ms);
        if (DeckTransSlider != null) DeckTransSlider.Value = ms;
        _deckUiSuspend = false;
        RefreshDeckTransUi();
    }

    private void DeckTransSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_deckUiSuspend || _scenes == null || DeckTransVal == null) return;
        _scenes.SetTransitionMs((int)Math.Round(e.NewValue));
        DeckTransVal.Text = $"{(int)Math.Round(e.NewValue)}ms";
        RefreshDeckTransUi();
    }

    private void DeckMasterSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_render == null || DeckMasterVal == null) return;
        _render.MasterDimmer = (float)e.NewValue;
        DeckMasterVal.Text = $"{(int)Math.Round(e.NewValue * 100)}%";
    }

    // ---- DECK row 2: A/B crossfader (manual blend between two scenes) ----

    private bool _xfaderUiSuspend;

    private void RefreshXfaderUi(IReadOnlyList<SceneData> scenes)
    {
        if (DeckXfaderA == null || _scenes == null) return;
        _xfaderUiSuspend = true;
        try
        {
            FillXfaderCombo(DeckXfaderA, scenes, _scenes.CrossfaderSceneA);
            FillXfaderCombo(DeckXfaderB, scenes, _scenes.CrossfaderSceneB);
            var pos = _scenes.CrossfaderPosition;
            if (DeckXfaderSlider != null) DeckXfaderSlider.Value = pos;
            if (DeckXfaderVal != null)
                DeckXfaderVal.Text = pos >= 0.999 ? "B" : pos <= 0.001 ? "A" : $"{pos * 100:F0}%";
        }
        finally { _xfaderUiSuspend = false; }
    }

    private static void FillXfaderCombo(System.Windows.Controls.ComboBox combo, IReadOnlyList<SceneData> scenes, int select)
    {
        combo.Items.Clear();
        for (var i = 0; i < scenes.Count; i++)
        {
            combo.Items.Add(new ComboBoxItem
            {
                Content = $"{i + 1:D2} {scenes[i].Name}",
                Tag = i
            });
        }
        combo.SelectedIndex = select >= 0 && select < scenes.Count ? select : 0;
    }

    private int XfaderSlotFromCombo(System.Windows.Controls.ComboBox combo)
    {
        if (combo.SelectedItem is ComboBoxItem { Tag: int idx }) return idx;
        return combo.SelectedIndex >= 0 ? combo.SelectedIndex : -1;
    }

    private void DeckXfaderA_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_xfaderUiSuspend || _scenes == null) return;
        _scenes.SetCrossfaderSlotA(XfaderSlotFromCombo(DeckXfaderA));
    }

    private void DeckXfaderB_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_xfaderUiSuspend || _scenes == null) return;
        _scenes.SetCrossfaderSlotB(XfaderSlotFromCombo(DeckXfaderB));
    }

    private void DeckXfaderSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_xfaderUiSuspend || _scenes == null) return;
        _scenes.SetCrossfaderPosition(e.NewValue);
        if (DeckXfaderVal != null)
            DeckXfaderVal.Text = e.NewValue >= 0.999 ? "B" : e.NewValue <= 0.001 ? "A" : $"{e.NewValue * 100:F0}%";
    }

    private void DeckXfaderOff_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null) return;
        _scenes.ClearCrossfader();
        if (_project?.Current.Scenes is { } scenes) RefreshXfaderUi(scenes);
    }

    // ---- DECK row 3: per-layer opacity faders (active scene) ----
    // Structure rebuilds only when the layer set changes; values sync every
    // RefreshLayers tick under _uiSync so external edits (inspector, MIDI,
    // cinema cues) are reflected without fighting an in-progress drag.

    private string _deckFaderSig = "";
    private readonly List<Slider> _deckFaders = new();
    private readonly List<TextBlock> _deckFaderVals = new();

    private void RefreshDeckFaders()
    {
        if (DeckLayerRow == null || DeckLayerPanel == null || _scenes == null) return;
        var layers = _scenes.EditingLayers;
        var sig = $"{_scenes.EditingSceneIndex}|{layers.Count}|" + string.Join(',',
            layers.Select(l => l.Data?.Name ?? l.Source.Uri));
        if (sig != _deckFaderSig)
        {
            _deckFaderSig = sig;
            DeckLayerPanel.Children.Clear();
            _deckFaders.Clear();
            _deckFaderVals.Clear();
            var i = 0;
            foreach (var layer in layers)
            {
                var li = i;
                var data = layer.Data;
                var uri = data?.MediaUri ?? layer.Source.Uri;
                var name = data?.Name ?? System.IO.Path.GetFileName(uri);
                if (name.Length > 14) name = name[..14];
                var strip = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(0, 0, 12, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                strip.Children.Add(new TextBlock
                {
                    Text = $"L{li + 1} {name}",
                    FontSize = 12,
                    Foreground = (Brush)FindResource("Muted"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 5, 0),
                    ToolTip = uri
                });
                var slider = new Slider
                {
                    Style = (Style)FindResource("ThinSlider"),
                    Width = 80,
                    Minimum = 0,
                    Maximum = 1,
                    Value = layer.Opacity,
                    VerticalAlignment = VerticalAlignment.Center,
                    Tag = li,
                    ToolTip = $"Opacidade da layer L{li + 1} no deck (mesmo controle do inspector)"
                };
                slider.ValueChanged += DeckLayerSlider_ValueChanged;
                slider.PreviewMouseLeftButtonDown += (_, _) =>
                {
                    _selectedLayerIndex = li;
                    RefreshMappingContext();
                    RefreshLayerOverlays();
                };
                var val = new TextBlock
                {
                    Text = $"{layer.Opacity * 100:F0}%",
                    Style = (Style)FindResource("Mono"),
                    FontSize = 12,
                    Foreground = (Brush)FindResource("Muted"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(4, 0, 0, 0),
                    Width = 30
                };
                strip.Children.Add(slider);
                strip.Children.Add(val);
                DeckLayerPanel.Children.Add(strip);
                _deckFaders.Add(slider);
                _deckFaderVals.Add(val);
                i++;
            }
            DeckLayerRow.Visibility = layers.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        _uiSync = true;
        try
        {
            for (var i = 0; i < _deckFaders.Count && i < layers.Count; i++)
            {
                var op = layers[i].Opacity;
                if (Math.Abs(_deckFaders[i].Value - op) > 0.001) _deckFaders[i].Value = op;
                _deckFaderVals[i].Text = $"{op * 100:F0}%";
            }
        }
        finally { _uiSync = false; }
    }

    private void DeckLayerSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _scenes == null || _project == null) return;
        if (sender is not Slider { Tag: int idx }) return;
        var sl = _scenes.EditingLayers.ElementAtOrDefault(idx);
        if (sl == null) return;
        if (_scenes.SetLayerOpacity(sl, e.NewValue))
        {
            _project.MarkDirty("layer-opacity");
            if (idx < _deckFaderVals.Count)
                _deckFaderVals[idx].Text = $"{e.NewValue * 100:F0}%";
        }
    }

    private void RefreshDeckTransUi()
    {
        if (DeckCutBtn == null || _scenes == null) return;
        var ms = _scenes.TransitionMs;
        var trans = ms > 0;
        var wipe = trans && _scenes.TransitionKind == "wipe";
        var seg = (Style)FindResource("SegBtn");
        var segOn = (Style)FindResource("SegBtnOn");
        DeckCutBtn.Style = trans ? seg : segOn;
        DeckFadeBtn.Style = trans && !wipe ? segOn : seg;
        if (DeckWipeBtn != null) DeckWipeBtn.Style = wipe ? segOn : seg;
        _deckUiSuspend = true;
        if (DeckTransSlider != null)
        {
            var shown = Math.Clamp(ms, 0, (int)DeckTransSlider.Maximum);
            if (Math.Abs(DeckTransSlider.Value - shown) > 0.5) DeckTransSlider.Value = shown;
        }
        if (DeckTransVal != null) DeckTransVal.Text = $"{ms}ms";
        _deckUiSuspend = false;
    }

}
