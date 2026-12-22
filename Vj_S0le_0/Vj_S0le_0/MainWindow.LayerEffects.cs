using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Vj_S0le_0.Generative;
using Vj_S0le_0.Project;
using Vj_S0le_0.Scenes;
using Button = System.Windows.Controls.Button;
using ComboBox = System.Windows.Controls.ComboBox;
using ListBox = System.Windows.Controls.ListBox;
using CheckBox = System.Windows.Controls.CheckBox;
using Slider = System.Windows.Controls.Slider;

namespace Vj_S0le_0;

public partial class MainWindow
{
    private void OpenLayerEffects(SceneLayer layer, LayerData? data)
    {
        if (_scenes == null || _project == null || data == null) return;
        var effects = LayerEffect.FromLegacy(data).ToList();
        var win = new Window { Owner = this, Title = "Efeitos da camada", Width = 480, Height = 610,
            MinWidth = 380, MinHeight = 400, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var root = new StackPanel { Margin = new Thickness(16) };
        win.Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        root.Children.Add(new TextBlock { Text = "Camada · " + data.Name, FontSize = 20, FontWeight = FontWeights.SemiBold });
        root.Children.Add(new TextBlock { Text = "Os efeitos são aplicados de cima para baixo sobre a mídia. Até quatro efeitos por camada. Itens \"fx:\" filtram a imagem acumulada (shader da biblioteca).",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 8) });
        var modes = new ComboBox { Margin = new Thickness(0, 4, 0, 4), MinHeight = 28 };
        var catalog = LayerEffectCatalog.Effects.Where(e => !GenerativeModule.ModeRequiresFeedback(e.Mode)).ToArray();
        var pickerModes = new List<string>();
        foreach (var effect in catalog)
        {
            modes.Items.Add(LayerEffectCatalog.DisplayName(effect.Mode));
            pickerModes.Add(effect.Mode);
        }
        if (_shader != null)
            foreach (var entry in _shader.Entries)
                if (entry.ParseError == null && !string.IsNullOrWhiteSpace(entry.Source))
                {
                    var mode = LayerEffect.ShaderPrefix + entry.FileName;
                    modes.Items.Add(LayerEffectCatalog.DisplayName(mode));
                    pickerModes.Add(mode);
                }
        if (pickerModes.Count > 0) modes.SelectedIndex = 0;
        root.Children.Add(modes);
        var list = new ListBox { MinHeight = 100, MaxHeight = 150 };
        root.Children.Add(list);
        var actions = new WrapPanel { Margin = new Thickness(0, 6, 0, 6) };
        root.Children.Add(actions);
        var settings = new StackPanel();
        root.Children.Add(settings);
        void Refresh(int selected)
        {
            list.Items.Clear();
            foreach (var e in effects)
                list.Items.Add((e.Enabled ? "" : "Pausado · ") + LayerEffectCatalog.DisplayName(e.Mode));
            list.SelectedIndex = effects.Count == 0 ? -1 : Math.Clamp(selected, 0, effects.Count-1);
        }
        void ActionButton(string label, Action action, System.Windows.Controls.Panel panel)
        {
            var b = new Button { Content = label, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 0, 4, 4) };
            b.Click += (_, _) => action(); panel.Children.Add(b);
        }
        ActionButton("Adicionar", () =>
        {
            if (effects.Count >= LayerEffect.MaximumCount || modes.SelectedIndex < 0
                || modes.SelectedIndex >= pickerModes.Count) return;
            var mode = pickerModes[modes.SelectedIndex];
            effects.Add(new LayerEffect { Mode = mode, Opacity = LayerEffect.IsShaderMode(mode) ? 1 : .7 });
            Refresh(effects.Count-1);
        }, actions);
        ActionButton("Remover", () => { var i = list.SelectedIndex; if (i < 0) return; effects.RemoveAt(i); Refresh(i); }, actions);
        void Move(int delta)
        {
            var i = list.SelectedIndex; var j = i + delta;
            if (i < 0 || j < 0 || j >= effects.Count) return;
            (effects[i], effects[j]) = (effects[j], effects[i]); Refresh(j);
        }
        ActionButton("Subir", () => Move(-1), actions);
        ActionButton("Descer", () => Move(1), actions);
        void ShowSettings()
        {
            settings.Children.Clear();
            var i = list.SelectedIndex;
            if (i < 0 || i >= effects.Count) return;
            var enabled = new CheckBox { Content = "Ligado", IsChecked = effects[i].Enabled, Margin = new Thickness(0, 4, 0, 4) };
            enabled.Click += (_, _) => { effects[i] = effects[i] with { Enabled = enabled.IsChecked == true }; Refresh(i); };
            settings.Children.Add(enabled);
            void SliderRow(string title, double min, double max, double value, Action<double> set)
            {
                var label = new TextBlock { Text = $"{title} · {value:F2}" };
                var slider = new Slider { Minimum = min, Maximum = max, Value = value, TickFrequency = .05 };
                slider.ValueChanged += (_, _) => { set(slider.Value); label.Text = $"{title} · {slider.Value:F2}"; };
                settings.Children.Add(label); settings.Children.Add(slider);
            }
            SliderRow("Escala", .1, 4, effects[i].Scale, v => effects[i] = effects[i] with { Scale = v });
            SliderRow("Opacidade", 0, 1, effects[i].Opacity, v => effects[i] = effects[i] with { Opacity = v });
            settings.Children.Add(new TextBlock { Text = "Mistura" });
            var blend = new ComboBox { ItemsSource = new[] { "Normal", "Aditiva" },
                SelectedIndex = effects[i].Blend == "add" ? 1 : 0 };
            blend.SelectionChanged += (_, _) => effects[i] = effects[i] with { Blend = blend.SelectedIndex == 1 ? "add" : "normal" };
            settings.Children.Add(blend);
        }
        list.SelectionChanged += (_, _) => ShowSettings();
        Refresh(0);
        var footer = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        root.Children.Add(footer);
        ActionButton("Aplicar", () =>
        {
            if (_scenes?.SetLayerEffects(layer, effects) == true)
            {
                _project?.MarkDirty("layer-effects"); _layerSig = ""; RefreshLayers();
            }
            win.Close();
        }, footer);
        ActionButton("Cancelar", win.Close, footer);
        win.ShowDialog();
    }
}
