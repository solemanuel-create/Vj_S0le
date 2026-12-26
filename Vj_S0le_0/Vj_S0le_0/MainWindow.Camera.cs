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
/// I7 — seleção de câmera por clique: lista de devices, refresh async e
/// UseCamera. Extraido de MainWindow.xaml.cs sem mudanca de logica
/// (partial class).
/// </summary>
public partial class MainWindow
{
    // A camera is chosen by clicking a device, not by remembering a command
    // line. The old --webcam argument needed the exact device name and a
    // restart to change it; here the devices are enumerated and switching is
    // one click, which is also the only way to tell which camera is live.
    private bool _cameraListBusy;

    // Session-level pick mode: when ON, UseCamera/UseNdiSource append the
    // ":pointcloud" suffix so the next clicked source renders as a GPU
    // point cloud (luminance-as-depth) instead of a video texture.
    private bool _pointCloudPick;

    private void PointCloudPick_Click(object sender, RoutedEventArgs e)
    {
        _pointCloudPick = !_pointCloudPick;
        if (PointCloudPickBtn != null)
            PointCloudPickBtn.Content = _pointCloudPick
                ? "◆ nuvem de pontos: ON"
                : "◆ nuvem de pontos: OFF";
        StatusText.Text = _pointCloudPick
            ? "Status: próxima câmera/NDI entra como NUVEM DE PONTOS"
            : "Status: fontes entram como vídeo normal";
    }

    private async void CameraRefresh_Click(object sender, RoutedEventArgs e)
    {
        await RefreshCameraListAsync();
    }

    // OFF: takes the webcam layer(s) out of the active scene AND truly stops
    // the device (MediaModule.Release closes the capture, so the camera light
    // goes off and other apps can use it). The rest of the composition is
    // untouched. Naming the device again in the list above reopens it
    // (UseCamera -> Resolve creates a fresh source).
    private void CameraOff_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null || _scenes == null)
        {
            CameraHint.Text = "projeto ainda carregando";
            return;
        }
        try
        {
            var scenes = _project.Current.Scenes;
            var index = _scenes.ActiveSceneIndex;
            var uris = new List<string>();
            var wallSources = _project.Current.Wall.Sources;
            for (var i = 0; i < wallSources.Count; i++)
                if (wallSources[i]?.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase) == true)
                {
                    uris.Add(wallSources[i]);
                    wallSources[i] = WallSettings.EmptySource;
                }

            if (index >= 0 && index < scenes.Count)
            {
                uris.AddRange(scenes[index].Layers
                    .Where(l => !string.IsNullOrWhiteSpace(l.MediaUri)
                        && (l.MediaUri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase)
                            || l.MediaUri.StartsWith("ndi:", StringComparison.OrdinalIgnoreCase)
                            || l.MediaUri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase)))
                    .Select(l => l.MediaUri));
                scenes[index].Layers.RemoveAll(l => uris.Contains(l.MediaUri));
            }
            if (!string.IsNullOrWhiteSpace(_webcamUri)) uris.Add(_webcamUri);
            _piano?.RetargetCamera(null);
            _tracking?.RetargetCamera(null);
            _scenes.Reapply();
            _project.MarkDirty("camera-off");
            var released = 0;
            if (_media != null)
            {
                foreach (var uri in uris.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (_media.Release(uri)) released++;
                }
            }
            if (CameraActive != null) CameraActive.Text = "nenhuma";
            _kinect?.ResumeAfterVisual();
            if (CameraLed != null) CameraLed.Fill = (Brush)FindResource("Faint");
            CameraHint.Text = released > 0
                ? "camera/Kinect desligado (OFF) - aparelho liberado"
                : "nenhuma camera ligada";
            _logger?.Info($"[Camera] off: layers_removed_uris={uris.Count} released={released} scene={index}");
            StatusText.Text = "Status: câmera OFF (aparelho desligado)";
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Camera] off failed: {ex.Message}");
            CameraHint.Text = "falha: " + ex.Message;
        }
    }

    private async System.Threading.Tasks.Task RefreshCameraListAsync()
    {
        if (_cameraListBusy) return;
        _cameraListBusy = true;
        try
        {
            var panel = CameraListPanel;
            if (panel == null) return;
            panel.Children.Clear();
            CameraHint.Text = "procurando...";
            string[] devices;
            try { devices = await Media.WebcamMediaSource.ListDevicesAsync(); }
            catch (Exception ex)
            {
                CameraHint.Text = "falha ao listar: " + ex.Message;
                return;
            }
            if (devices.Length == 0)
            {
                CameraHint.Text = "nenhuma camera encontrada";
                return;
            }
            foreach (var entry in devices)
            {
                // ListDevicesAsync returns "index:name" for logging. Showing the
                // index here would read as part of the device name, and the index
                // shifts when a device is plugged in, so only the name is kept.
                var colon = entry.IndexOf(':');
                var name = colon >= 0 ? entry.Substring(colon + 1) : entry;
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
                btn.Click += (_, __) => UseCamera(captured);
                panel.Children.Add(btn);
            }
            CameraHint.Text = $"{devices.Length} camera(s)";
        }
        finally
        {
            _cameraListBusy = false;
        }
    }

    // Adding a camera ADDS a layer — it never removes the others, so the EOS
    // and the HD cam can run side by side. Each new camera layer gets the
    // next slot rect (full frame, then halves, then quarters) so two live
    // feeds do not stack; the // LAYER RECT sliders fine-tune afterwards.
    private void UseCamera(string name)
    {
        if (_project == null || _scenes == null || _media == null)
        {
            CameraHint.Text = "projeto ainda carregando";
            return;
        }
        try
        {
            _webcamUri = "webcam:" + name;
            _scenes.EnsureScenes(1);
            var scene = _project.Current.Scenes[_scenes.ActiveSceneIndex];
            var uri = _pointCloudPick ? "webcam:" + name + ":pointcloud" : "webcam:" + name;
            var existing = scene.Layers.FindIndex(
                l => string.Equals(l.MediaUri, uri, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0)
            {
                _scenes.Reapply();
                SelectLayerByDataId(scene.Layers[existing].Id);
                if (CameraActive != null) CameraActive.Text = name;
                CameraHint.Text = "já na cena: " + name;
                RefreshMappingContext();
                RefreshLayers();
                return;
            }
            var slot = scene.Layers.Count(l =>
                l.MediaUri != null && l.MediaUri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase));
            var (rx, ry, rw, rh) = CameraSlotRect(slot);
            scene.Layers.Add(new LayerData
            {
                Name = "cam:" + name,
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
            // The piano watches the same camera the operator just picked —
            // otherwise it analyzes the default device and never fires.
            _piano?.RetargetCamera(uri);
            _tracking?.RetargetCamera(uri);
            if (_render != null)
                _render.MediaMode = Vj_S0le_0.Render.MediaFillMode.Fit;
            if (CameraActive != null) CameraActive.Text = name;
            if (CameraLed != null) CameraLed.Fill = (Brush)FindResource("Green");
            _project.MarkDirty("camera-add");
            _logger?.Info($"[Camera] added '{name}' -> scene '{scene.Name}' slot={slot} rect=({rx:0.##},{ry:0.##},{rw:0.##}x{rh:0.##}) layers={_scenes.Layers.Count}");
            CameraHint.Text = "ao vivo: " + name + (slot > 0 ? $" (slot {slot + 1})" : "");
            RefreshMappingContext();
            RefreshLayers();
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Camera] select '{name}' failed: {ex.Message}");
            CameraHint.Text = "falha: " + ex.Message;
        }
    }
}
