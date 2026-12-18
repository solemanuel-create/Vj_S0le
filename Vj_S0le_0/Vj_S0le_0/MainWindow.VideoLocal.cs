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

    private static bool IsVideoFileUri(string? uri) => SceneModule.IsVideoFile(uri);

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
            Filter = "Vídeo (todos os formatos MF)|*.mp4;*.mov;*.avi;*.webm;*.mkv;*.m4v;*.wmv;*.wtv;*.ts;*.m2ts;*.mts;*.mpg;*.mpeg;*.mp2;*.vob;*.flv;*.f4v;*.3gp;*.3g2;*.ogv;*.mxf;*.divx;*.rm;*.rmvb;*.asf;*.m1v;*.mj2|Todos (*.*)|*.*",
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

    // ---- PLAYLIST DE PASTA (schema v29, Auto Pilot Resolume) ----

    /// <summary>Status da playlist da layer selecionada — chamado por RefreshLayers.</summary>
    private void RefreshPlaylistStatus()
    {
        if (PlaylistStatusText == null) return;
        var dir = SelectedLayerData()?.PlaylistDir;
        PlaylistStatusText.Text = string.IsNullOrWhiteSpace(dir)
            ? ""
            : $"PL ▶ {Path.GetFileName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))}";
        PlaylistStatusText.ToolTip = dir;
    }

    private void PlaylistPick_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null || _scenes == null)
        {
            VideoHint.Text = "projeto ainda carregando";
            return;
        }
        var layer = SelectedSceneLayer();
        if (layer == null)
        {
            VideoHint.Text = "selecione uma layer na lista // LAYERS primeiro";
            return;
        }
        var dlg = new Forms.FolderBrowserDialog
        {
            Description = "Pasta com os clipes da playlist — tocam em sequência, um após o fim do anterior"
        };
        if (dlg.ShowDialog() != Forms.DialogResult.OK) return;
        if (!_scenes.SetLayerPlaylist(layer, dlg.SelectedPath))
        {
            VideoHint.Text = "pasta inválida ou sem vídeos — nada mudou";
            return;
        }
        _project.MarkDirty("playlist-set");
        var count = SceneModule.PlaylistVideoFiles(dlg.SelectedPath).Count;
        VideoHint.Text = $"playlist '{Path.GetFileName(dlg.SelectedPath)}' — {count} clipe(s) em sequência (× para parar)";
        RefreshLayers();
        RefreshPlaylistStatus();
    }

    private void PlaylistClear_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null || _scenes == null) return;
        var layer = SelectedSceneLayer();
        if (layer == null) return;
        if (!_scenes.SetLayerPlaylist(layer, null))
        {
            VideoHint.Text = "layer selecionada não tem playlist";
            return;
        }
        _project.MarkDirty("playlist-clear");
        VideoHint.Text = "playlist removida — layer volta ao clipe atual";
        RefreshLayers();
        RefreshPlaylistStatus();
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
            var addedDatas = new List<LayerData>();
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
                    // Aspect mode is local to imported media. The global
                    // mode also drives existing layers, so changing it here
                    // made adding a file crop/stretch unrelated layers.
                    FitMode = "fit",
                    AudioEnabled = true
                };
                scene.Layers.Add(lastAdded);
                addedDatas.Add(lastAdded);
                added++;
            }
            if (added == 0) return 0;
            _scenes.Reapply();
            // Orientação: vídeo vertical/quadrado ganha slot próprio centrado
            // (o cascade CameraSlotRect é pensado para feeds paisagem). As
            // dimensões já estão disponíveis — source.Open() é síncrono no
            // Resolve e lê o media type do MF.
            var adjusted = ApplyOrientationSlots(addedDatas);
            if (adjusted) _scenes.Reapply();
            if (lastAdded != null) SelectLayerByDataId(lastAdded.Id);
            // Each imported source keeps its own framing; do not mutate the
            // global video mode used by already configured layers.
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

    /// <summary>
    /// Vídeo vertical (9:16, Stories/Reels) ou quadrado ganha um slot centrado
    /// com a proporção certa em vez do cascade paisagem do CameraSlotRect.
    /// Assume palco ~16:9 (rw = rh × aspect × 9/16). Paisagem mantém o slot.
    /// Retorna true se algum rect mudou (chamador refaz Reapply).
    /// </summary>
    private bool ApplyOrientationSlots(List<LayerData> addedDatas)
    {
        if (_scenes == null) return false;
        var resolved = _scenes.LayersForScene(_scenes.ActiveSceneIndex);
        var changed = false;
        foreach (var data in addedDatas)
        {
            var layer = resolved.FirstOrDefault(l =>
                ReferenceEquals(l.Data, data) || (data.Id != null && l.Data?.Id == data.Id));
            var src = layer?.Source;
            var w = src?.Width ?? 0;
            var h = src?.Height ?? 0;
            if (w <= 0 || h <= 0) continue;
            var aspect = w / (double)h;
            if (aspect >= 0.85) continue; // paisagem: cascade já serve
            var rh = aspect < 0.7 ? 1.0 : 0.8;         // vertical ocupa a altura; quadrado ~80%
            var rw = Math.Clamp(rh * aspect * (9.0 / 16.0), 0.15, 0.95);
            var nx = (1.0 - rw) / 2.0;
            var ny = (1.0 - rh) / 2.0;
            if (Math.Abs(data.RectX - nx) > 0.001 || Math.Abs(data.RectY - ny) > 0.001 ||
                Math.Abs(data.RectW - rw) > 0.001 || Math.Abs(data.RectH - rh) > 0.001)
            {
                data.RectX = nx; data.RectY = ny; data.RectW = rw; data.RectH = rh;
                // "fit" (letterbox) dentro do rect: o slot calculado assume
                // palco ~16:9 — sem isso, viewports de outra proporção fariam
                // o cover cortar/distorcer o vídeo.
                data.FitMode = "fit";
                changed = true;
            }
        }
        return changed;
    }

    // ================= MEDIA BANK (I9) =================

    private void MediaBankAddBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null || _scenes == null) return;
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Adicionar mídia(s) ao banco",
            Filter = "Mídia (imagem/vídeo)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.ico;*.wdp;*.mp4;*.mov;*.m4v;*.mkv;*.webm;*.avi;*.wmv;*.wtv;*.ts;*.m2ts;*.mts;*.mpg;*.mpeg;*.mp2;*.vob;*.flv;*.f4v;*.3gp;*.3g2;*.ogv;*.mxf;*.divx;*.rm;*.rmvb;*.asf;*.m1v;*.mj2|Todos (*.*)|*.*",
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
                FontSize = 12,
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
                ToolTip = $"{entry.Name}\n{entry.Uri}\nclique envia à cena · × remove do banco"
            };
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition());
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var head = new TextBlock
            {
                Text = ext,
                Style = (Style)FindResource("Mono"),
                FontSize = 12,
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
                FontSize = 12,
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
                FontSize = 12,
                Foreground = (Brush)FindResource("Faint"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right
            };
            Grid.SetRow(foot, 2);
            grid.Children.Add(foot);
            // × remove do banco (só a paleta — layers na cena não são
            // afetadas, elas guardam o próprio MediaUri).
            var bankDel = new TextBlock
            {
                Text = "×",
                Style = (Style)FindResource("Mono"),
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = (Brush)FindResource("Faint"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Remover do banco — layers já na cena continuam tocando"
            };
            var bankDelIndex = i;
            bankDel.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                if (_scenes == null) return;
                if (_scenes.RemoveMediaBankEntry(bankDelIndex))
                {
                    RefreshMediaBank();
                    VideoHint.Text = $"'{entry.Name}' removido do banco (layers na cena intactas)";
                }
            };
            Grid.SetRow(bankDel, 2);
            grid.Children.Add(bankDel);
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

public partial class MainWindow
{
    // Drag&drop no MEDIA BANK: arquivos viram entradas do banco do projeto
    // (não criam layer — o clique no clipe envia à cena).
    private void BankDragOver(object sender, System.Windows.DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop) ? System.Windows.DragDropEffects.Copy : System.Windows.DragDropEffects.None;
        e.Handled = true;
    }

    private void BankDrop(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetData(System.Windows.DataFormats.FileDrop) is not string[] files || _scenes == null) return;
        var media = files.Where(Vj_S0le_0.Scenes.SceneModule.IsMediaFile).ToArray();
        if (media.Length == 0) return;
        var added = _scenes.AddMediaBankEntries(media);
        RefreshMediaBank();
        VideoHint.Text = added > 0 ? $"{added} clipe(s) no banco — clique p/ enviar à cena" : "já estavam no banco";
        e.Handled = true;
    }
}
