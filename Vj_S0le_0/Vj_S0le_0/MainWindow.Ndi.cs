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
/// I7 fatia 19 — NDI: lista de fontes, refresh, UseNdiSource. Extraido de MainWindow.xaml.cs sem mudanca de logica
/// (partial class — I7).
/// </summary>
public partial class MainWindow
{
    // ---- NDI ----

    private bool _ndiListBusy;

    private async void NdiRefresh_Click(object sender, RoutedEventArgs e)
    {
        await RefreshNdiListAsync();
    }

    private async System.Threading.Tasks.Task RefreshNdiListAsync()
    {
        if (_ndiListBusy || NdiListPanel == null) return;
        _ndiListBusy = true;
        try
        {
            NdiListPanel.Children.Clear();
            NdiHint.Text = "procurando fontes NDI...";
            var sources = await System.Threading.Tasks.Task.Run(
                () => Media.NdiInterop.FindSources(3000));
            if (sources.Count == 0)
            {
                NdiHint.Text = "nenhuma fonte NDI (abra o NDI Test Patterns ou Studio Monitor)";
                return;
            }
            if (NdiSectionExp is { IsExpanded: false })
                NdiSectionExp.IsExpanded = true;
            foreach (var (name, url) in sources)
            {
                var btn = new Button
                {
                    Content = name,
                    Style = (Style)FindResource("PanelBtn"),
                    Padding = new Thickness(6, 3, 6, 3),
                    Margin = new Thickness(0, 0, 0, 2),
                    HorizontalContentAlignment = System.Windows.HorizontalAlignment.Left,
                    ToolTip = "colocar " + name + " na cena"
                };
                var captured = name;
                btn.Click += (_, __) => UseNdiSource(captured);
                NdiListPanel.Children.Add(btn);
            }
            NdiHint.Text = $"{sources.Count} fonte(s) NDI";
        }
        catch (Exception ex)
        {
            NdiHint.Text = "falha: " + ex.Message;
        }
        finally
        {
            _ndiListBusy = false;
        }
    }

    // Same add-a-layer semantics as UseCamera, but the uri is ndi:// so the
    // MediaModule routes it to NdiMediaSource instead of a webcam.
    private void UseNdiSource(string name)
    {
        if (_project == null || _scenes == null || _media == null)
        {
            NdiHint.Text = "projeto ainda carregando";
            return;
        }
        try
        {
            _scenes.EnsureScenes(1);
            var scene = _project.Current.Scenes[_scenes.ActiveSceneIndex];
            var uri = "ndi://" + Uri.EscapeDataString(name) + (_pointCloudPick ? ":pointcloud" : "");
            var existing = scene.Layers.FindIndex(
                l => string.Equals(l.MediaUri, uri, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0)
            {
                _scenes.Reapply();
                SelectLayerByDataId(scene.Layers[existing].Id);
                NdiHint.Text = "já na cena: " + name;
                RefreshLayers();
                return;
            }
            var slot = scene.Layers.Count(l =>
                l.MediaUri != null &&
                (l.MediaUri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase) ||
                 l.MediaUri.StartsWith("ndi:", StringComparison.OrdinalIgnoreCase)));
            var (rx, ry, rw, rh) = CameraSlotRect(slot);
            scene.Layers.Add(new LayerData
            {
                Name = "ndi:" + name,
                MediaUri = uri,
                Opacity = 1.0,
                Visible = true,
                Loop = "loop",
                Speed = 1.0,
                RectX = rx,
                RectY = ry,
                RectW = rw,
                RectH = rh
            });
            _scenes.Reapply();
            SelectLayerByDataId(scene.Layers[^1].Id);
            _project.MarkDirty("ndi-add");
            _logger?.Info($"[NDI] added '{name}' -> scene '{scene.Name}' slot={slot}");
            NdiHint.Text = "ao vivo: " + name + (slot > 0 ? $" (slot {slot + 1})" : "");
            if (CameraActive != null) CameraActive.Text = "NDI: " + name;
            RefreshMappingContext();
            RefreshLayers();
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[NDI] select '{name}' failed: {ex.Message}");
            NdiHint.Text = "falha: " + ex.Message;
        }
    }

}
