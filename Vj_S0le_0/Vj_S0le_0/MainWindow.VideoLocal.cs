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
        var added = AddVideoFilesToScene(dlg.FileNames);
        if (added == 0)
        {
            VideoHint.Text = "nada novo — arquivo(s) já estão na cena";
            return;
        }
        VideoHint.Text = $"{added} vídeo(s) na cena — áudio ON (botão AUDIO do transport desliga)";
    }

    /// <summary>
    /// Adds video/image files as layers to the editing scene (dedup against
    /// existing layer MediaUris, camera-slot cascade layout, Fit media mode).
    /// Shared by the file picker and the I9 media bank browser. Returns the
    /// number of layers actually added; performs Reapply/MarkDirty/refresh.
    /// </summary>
    private int AddVideoFilesToScene(IReadOnlyList<string> paths)
    {
        if (_project == null || _scenes == null) return 0;
        try
        {
            _scenes.EnsureScenes(1);
            var scene = _project.Current.Scenes[_scenes.ActiveSceneIndex];
            var added = 0;
            LayerData? lastAdded = null;
            foreach (var path in paths)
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
                lastAdded = new LayerData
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
                };
                scene.Layers.Add(lastAdded);
                added++;
            }
            if (added == 0) return 0;
            _scenes.Reapply();
            if (lastAdded != null) SelectLayerByDataId(lastAdded.Id);
            // Same rule as webcam/kinect adds: file video keeps its aspect
            // (Fit) instead of stretching to the slot under the default Fill.
            if (_render != null)
                _render.MediaMode = Vj_S0le_0.Render.MediaFillMode.Fit;
            _project.MarkDirty("video-add");
            _logger?.Info($"[Video] added {added} file(s) -> scene '{scene.Name}'");
            RefreshMappingContext();
            RefreshLayers();
            return added;
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Video] add failed: {ex.Message}");
            VideoHint.Text = "falha: " + ex.Message;
            return 0;
        }
    }

    // ================= MEDIA BANK (I9) =================

    private void MediaBankAddBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null || _scenes == null) return;
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Adicionar mídia(s) ao banco",
            Filter = "Mídia (*.png;*.jpg;*.jpeg;*.bmp;*.mp4;*.webm;*.mov;*.avi;*.mkv;*.m4v)|*.png;*.jpg;*.jpeg;*.bmp;*.mp4;*.webm;*.mov;*.avi;*.mkv;*.m4v|Todos (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = true
        };
        if (dlg.ShowDialog(this) != true) return;
        var added = _scenes.AddMediaBankEntries(dlg.FileNames);
        RefreshMediaBank();
        VideoHint.Text = added > 0
            ? $"{added} clipe(s) no banco — clique p/ enviar à cena"
            : "nada novo — já estavam no banco";
    }

    private void MediaBankRescanBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null) return;
        var count = _scenes.ScanMediaBank();
        RefreshMediaBank();
        VideoHint.Text = $"banco reindexado: {count} clipe(s)";
    }

    private void MediaBankItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not int index) return;
        var bank = _project?.Current.MediaBank;
        if (bank == null || index < 0 || index >= bank.Count) return;
        var uri = bank[index].Uri;
        var added = AddVideoFilesToScene(new[] { uri });
        VideoHint.Text = added > 0
            ? $"'{bank[index].Name}' na cena"
            : $"'{bank[index].Name}' já está na cena";
    }

    /// <summary>
    /// I9: renderiza o media bank do projeto como grade de clipes (nome +
    /// extensão). Clique envia o clipe à cena de edição via
    /// <see cref="AddVideoFilesToScene"/> — o banco é persistido no projeto
    /// (schema media_bank) e sobrevive a save/reopen.
    /// </summary>
    private void RefreshMediaBank()
    {
        if (MediaBankPanel == null || _project == null) return;
        MediaBankPanel.Children.Clear();
        var bank = _project.Current.MediaBank;
        if (MediaBankCountText != null)
            MediaBankCountText.Text = bank.Count > 0 ? $"{bank.Count} clipe(s)" : "";
        if (bank.Count == 0)
        {
            MediaBankPanel.Children.Add(new TextBlock
            {
                Text = "banco vazio — ＋ adiciona arquivos ou ⟳ indexa media/bank",
                Style = (Style)FindResource("Mono"),
                FontSize = 9,
                Foreground = (Brush)FindResource("Faint"),
                Margin = new Thickness(0, 4, 0, 4),
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 220
            });
            return;
        }
        for (var i = 0; i < bank.Count; i++)
        {
            var entry = bank[i];
            var ext = Path.GetExtension(entry.Uri).TrimStart('.').ToUpperInvariant();
            if (ext.Length == 0) ext = "?";
            var cell = new Border
            {
                Width = 104,
                Height = 46,
                Margin = new Thickness(0, 0, 5, 5),
                Padding = new Thickness(6, 3, 6, 3),
                CornerRadius = new CornerRadius(3),
                Cursor = System.Windows.Input.Cursors.Hand,
                Background = new SolidColorBrush(Color.FromArgb(0x10, 0x45, 0xC8, 0xF0)),
                BorderBrush = (Brush)FindResource("Hairline"),
                BorderThickness = new Thickness(1),
                ToolTip = $"{entry.Name}\n{entry.Uri}\nclique envia à cena"
            };
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition());
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var head = new TextBlock
            {
                Text = ext,
                Style = (Style)FindResource("Mono"),
                FontSize = 8,
                FontWeight = FontWeights.Bold,
                Foreground = (Brush)FindResource("Acc"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right
            };
            Grid.SetRow(head, 0);
            grid.Children.Add(head);
            var mid = new TextBlock
            {
                Text = entry.Name,
                Style = (Style)FindResource("Mono"),
                FontSize = 9,
                Foreground = (Brush)FindResource("Text"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetRow(mid, 1);
            grid.Children.Add(mid);
            var foot = new TextBlock
            {
                Text = "→ cena",
                Style = (Style)FindResource("Mono"),
                FontSize = 8,
                Foreground = (Brush)FindResource("Faint"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right
            };
            Grid.SetRow(foot, 2);
            grid.Children.Add(foot);
            cell.Child = grid;
            cell.Tag = i;
            cell.MouseLeftButtonDown += MediaBankItem_Click;
            MediaBankPanel.Children.Add(cell);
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
