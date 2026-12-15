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
/// I7 fatia 19 — VIDEO LOCAL: picker de arquivos, NDI out dev, CameraSlotRect. Extraido de MainWindow.xaml.cs sem mudanca de logica
/// (partial class — I7).
/// </summary>
public partial class MainWindow
{
    // ---- VIDEO LOCAL (arquivos de pasta) ----

    private static readonly HashSet<string> VideoExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mov", ".avi", ".webm", ".mkv", ".m4v", ".wmv", ".ts", ".mpg", ".mpeg"
    };

    private static bool IsVideoFileUri(string? uri) =>
        uri != null && VideoExts.Contains(Path.GetExtension(uri));

    private void VideoPick_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null || _scenes == null)
        {
            VideoHint.Text = "projeto ainda carregando";
            return;
        }
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Abrir vídeo(s) locais",
            Filter = "Vídeo (*.mp4;*.mov;*.avi;*.webm;*.mkv;*.m4v;*.wmv;*.ts)|*.mp4;*.mov;*.avi;*.webm;*.mkv;*.m4v;*.wmv;*.ts|Todos (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = true
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            _scenes.EnsureScenes(1);
            var scene = _project.Current.Scenes[_scenes.ActiveSceneIndex];
            var added = 0;
            foreach (var path in dlg.FileNames)
            {
                var full = Path.GetFullPath(path);
                var dup = scene.Layers.Any(l =>
                    string.Equals(ProjectStore.ResolveMediaPath(l.MediaUri), full, StringComparison.OrdinalIgnoreCase));
                if (dup) continue;
                var slot = scene.Layers.Count(l => l.MediaUri != null &&
                    (l.MediaUri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase) ||
                     l.MediaUri.StartsWith("ndi:", StringComparison.OrdinalIgnoreCase) ||
                     IsVideoFileUri(l.MediaUri)));
                var (rx, ry, rw, rh) = CameraSlotRect(slot);
                scene.Layers.Add(new LayerData
                {
                    Name = Path.GetFileNameWithoutExtension(full),
                    MediaUri = full,
                    Opacity = 1.0,
                    Visible = true,
                    Loop = "loop",
                    Speed = 1.0,
                    RectX = rx,
                    RectY = ry,
                    RectW = rw,
                    RectH = rh,
                    AudioEnabled = true
                });
                added++;
            }
            if (added == 0)
            {
                VideoHint.Text = "nada novo — arquivo(s) já estão na cena";
                return;
            }
            _scenes.Reapply();
            SelectLayerByDataId(scene.Layers[^1].Id);
            // Same rule as webcam/kinect adds: file video keeps its aspect
            // (Fit) instead of stretching to the slot under the default Fill.
            if (_render != null)
                _render.MediaMode = Vj_S0le_0.Render.MediaFillMode.Fit;
            _project.MarkDirty("video-add");
            _logger?.Info($"[Video] added {added} file(s) -> scene '{scene.Name}'");
            VideoHint.Text = $"{added} vídeo(s) na cena — áudio ON (botão AUDIO do transport desliga)";
            RefreshMappingContext();
            RefreshLayers();
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Video] add failed: {ex.Message}");
            VideoHint.Text = "falha: " + ex.Message;
        }
    }

    private void DevNdiOut_Click(object sender, RoutedEventArgs e)
    {
        if (_ndiSender == null) return;
        _ndiSender.SetEnabled(!_ndiSender.Enabled);
        RefreshDeviceButtons();
        StatusText.Text = _ndiSender.Enabled
            ? $"Status: NDI OUT ON — '{_ndiSender.SenderName}' visível na rede"
            : "Status: NDI OUT OFF";
    }

    // Normalized slot presets (origin top-left): first camera keeps the
    // historical full frame; later cameras cascade into halves, then
    // quarters, so simultaneous feeds are immediately distinguishable.
    private static (double X, double Y, double W, double H) CameraSlotRect(int slot) => slot switch
    {
        0 => (0.0, 0.0, 1.0, 1.0),
        1 => (0.5, 0.0, 0.5, 1.0),
        2 => (0.0, 0.0, 0.5, 1.0),
        3 => (0.0, 0.0, 0.5, 0.5),
        4 => (0.5, 0.0, 0.5, 0.5),
        5 => (0.0, 0.5, 0.5, 0.5),
        _ => (0.5, 0.5, 0.5, 0.5)
    };

}
