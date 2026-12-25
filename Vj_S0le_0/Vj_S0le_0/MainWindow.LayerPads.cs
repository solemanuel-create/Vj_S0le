using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;
using Color = System.Windows.Media.Color;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using FontFamily = System.Windows.Media.FontFamily;
using Orientation = System.Windows.Controls.Orientation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vj_S0le_0.Audio;
using Vj_S0le_0.Cinema;
using Vj_S0le_0.Core;
using Vj_S0le_0.Generative;
using Vj_S0le_0.Mapping;
using Vj_S0le_0.Media;
using Vj_S0le_0.Project;
using Vj_S0le_0.Render;
using Vj_S0le_0.Scenes;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 14b — grade de PADS das layers (thumbnails, accent, chips por
/// indice RAW, strip de transporte de video). Extraido de
/// MainWindow.Panels.cs sem mudanca de logica (partial class).
/// </summary>
public partial class MainWindow
{
    /// <summary>
    /// PADS (Fase B): grade de pads das layers da cena em edição, endereçadas
    /// pelo índice RAW (o mesmo dos mappings MIDI layer.*) — diferente dos
    /// chips/lista que só mostram layers visíveis, aqui as ocultas aparecem
    /// apagadas e o clique as religa. Clique = toggle de visibilidade (gesto
    /// de pad/clip launch); Shift+clique = seleciona para editar. Badge "M"
    /// quando a layer tem mapping MIDI.
    /// </summary>
    // Cache de thumbnails do deck: chave = path resolvido + ticks do arquivo
    // (recarrega se a imagem for substituida em disco). null = falhou/nao imagem.
    private readonly Dictionary<string, ImageSource?> _padThumbCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Thumbnail da layer para o slot do deck — só imagens WPF por ora
    /// (vídeo exigiria decoder de frame; fica no backlog).</summary>
    private ImageSource? TryPadThumb(string? mediaUri)
    {
        if (string.IsNullOrEmpty(mediaUri) || !SceneModule.IsImageFile(mediaUri)) return null;
        var path = ProjectStore.ResolveMediaPath(mediaUri);
        if (!File.Exists(path)) return null;
        var key = $"{path}|{File.GetLastWriteTimeUtc(path).Ticks}";
        if (_padThumbCache.TryGetValue(key, out var cached)) return cached;
        ImageSource? bmp = null;
        try
        {
            var b = new BitmapImage();
            b.BeginInit();
            b.UriSource = new Uri(path, UriKind.Absolute);
            b.DecodePixelWidth = 220;
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.EndInit();
            b.Freeze();
            bmp = b;
        }
        catch { /* thumbnail é best-effort — cai no thumb colorido */ }
        _padThumbCache[key] = bmp;
        // evita crescimento ilimitado: mantém as 64 entradas mais recentes
        if (_padThumbCache.Count > 64)
        {
            var first = _padThumbCache.Keys.First();
            _padThumbCache.Remove(first);
        }
        return bmp;
    }

    /// <summary>Paleta de cores de clipe estilo Arena (botão direito no pad).</summary>
    private static readonly (string? Hex, string Label)[] PadAccentPalette =
    {
        ("#45D2FF", "ciano"), ("#FF5FD0", "magenta"), ("#FFB340", "âmbar"),
        ("#7DFF9A", "verde"), ("#FF6B6B", "vermelho"), ("#B78CFF", "violeta"),
        ("#FF8C42", "laranja"), ("#E8ECF2", "branco"), (null, "padrão")
    };

    private static Color? ParsePadAccent(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return null;
        try { return (Color)System.Windows.Media.ColorConverter.ConvertFromString(hex.Trim()); }
        catch { return null; }
    }

    private void RefreshLayerPads()
    {
        if (LayerPadsPanel == null || _scenes == null || _project == null) return;
        LayerPadsPanel.Children.Clear();

        var editIndex = _scenes.EditingSceneIndex;
        var scenes = _project.Current.Scenes;
        if (editIndex < 0 || editIndex >= scenes.Count)
        {
            LayerPadsPanel.Children.Add(new TextBlock
            {
                Text = "sem cena",
                Style = (Style)FindResource("Mono"),
                FontSize = 12,
                Foreground = (Brush)FindResource("Faint"),
                Margin = new Thickness(0, 4, 0, 4)
            });
            return;
        }

        var raw = scenes[editIndex].Layers;
        if (raw.Count == 0)
        {
            LayerPadsPanel.Children.Add(new TextBlock
            {
                Text = "sem layers — + adiciona",
                Style = (Style)FindResource("Mono"),
                FontSize = 12,
                Foreground = (Brush)FindResource("Faint"),
                Margin = new Thickness(0, 4, 0, 4)
            });
            return;
        }

        // Posição resolvida de cada layer (para o estado "selecionada"):
        // resolved[i].Data.Id == raw[j].Id. Layers ocultas não resolvem.
        var resolved = _scenes.EditingLayers;
        var resolvedPos = new Dictionary<string, int>();
        for (var i = 0; i < resolved.Count; i++)
            if (resolved[i].Data?.Id is { } id && !resolvedPos.ContainsKey(id))
                resolvedPos[id] = i;

        for (var i = 0; i < raw.Count; i++)
        {
            var data = raw[i];
            var visible = data.Visible;
            var selected = data.Id != null && resolvedPos.TryGetValue(data.Id, out var rp) && rp == _selectedLayerIndex;
            var drafted = _scenes.HasLayerDraft(data.Id);
            var genMode = data.GenMode;
            var midiMapped = _midi != null &&
                (_midi.MappingsFor("layer.visible", i).Count > 0 ||
                 _midi.MappingsFor("layer.select", i).Count > 0 ||
                 _midi.MappingsFor("layer.genmode.cycle", i).Count > 0 ||
                 _midi.MappingsFor("layer.opacity", i).Count > 0);

            var name = data.Name;
            if (string.IsNullOrEmpty(name))
                name = Path.GetFileName(data.MediaUri ?? "");
            if (string.IsNullOrEmpty(name)) name = "layer";

            var opacity = Math.Clamp(data.Opacity, 0.0, 1.0);
            var padImg = TryPadThumb(data.MediaUri);
            var accent = ParsePadAccent(data.AccentColor);
            var accentBrush = accent != null
                ? new SolidColorBrush(Color.FromArgb(0x66, accent.Value.R, accent.Value.G, accent.Value.B))
                : null;
            var thumbBrush = genMode != null
                ? new SolidColorBrush(Color.FromArgb(0x55, 0xFF, 0xB3, 0x40))
                : data.MediaUri != null
                    ? new SolidColorBrush(Color.FromArgb(0x40, 0x45, 0xC8, 0xF0))
                    : new SolidColorBrush(Color.FromArgb(0x20, 0x7E, 0x93, 0xA8));
            var extGlyph = "";
            if (!string.IsNullOrEmpty(genMode)) extGlyph = genMode.Substring(0, 1).ToUpperInvariant();
            else if (!string.IsNullOrEmpty(data.MediaUri))
            {
                var ext = Path.GetExtension(data.MediaUri).TrimStart('.').ToUpperInvariant();
                extGlyph = ext.Length > 0 ? ext.Substring(0, Math.Min(4, ext.Length)) : "M";
            }
            else extGlyph = "·";

            var pad = new Border
            {
                Width = 108,
                Height = 84,
                Margin = new Thickness(0, 0, 5, 5),
                Padding = new Thickness(6, 3, 6, 2),
                CornerRadius = new CornerRadius(3),
                Cursor = System.Windows.Input.Cursors.Hand,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Background = selected
                    ? new SolidColorBrush(Color.FromArgb(0x33, 0x45, 0xC8, 0xF0))
                    : visible
                        ? new SolidColorBrush(Color.FromArgb(0x1E, 0x45, 0xC8, 0xF0))
                        : new SolidColorBrush(Color.FromArgb(0x08, 0x45, 0xC8, 0xF0)),
                BorderBrush = selected ? (Brush)FindResource("Acc") : drafted ? (Brush)FindResource("Amber") : visible ? (Brush)FindResource("Acc") : (Brush)FindResource("Hairline"),
                BorderThickness = new Thickness(selected || drafted ? 2 : 1),
                Opacity = visible ? 1.0 : 0.38,
                ToolTip = $"L{i + 1:D2} {name} — {(visible ? "ON" : "off")}" +
                          (genMode != null ? $" · shader {genMode}" : "") +
                          $" · opacidade {opacity:P0}" +
                          (drafted ? " · rascunho" : "") +
                          (midiMapped ? " · MIDI" : "") +
                          "\nclique dispara+seleciona · shift+clique seleciona" +
                          "\nbotão direito = cor do clipe"
            };

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });
            grid.RowDefinitions.Add(new RowDefinition());
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(4) });

            var head = new DockPanel { LastChildFill = false };
            head.Children.Add(new TextBlock
            {
                Text = $"L{i + 1:D2}",
                Style = (Style)FindResource("Mono"),
                FontSize = 12,
                Foreground = accentBrush ?? (visible ? (Brush)FindResource("Acc") : (Brush)FindResource("Faint")),
                VerticalAlignment = VerticalAlignment.Center
            });
            if (genMode != null)
            {
                head.Children.Add(new TextBlock
                {
                    Text = "SH",
                    Style = (Style)FindResource("Mono"),
                    FontSize = 7,
                    FontWeight = FontWeights.Bold,
                    Foreground = (Brush)FindResource("Amber"),
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    ToolTip = $"Shader generativo: {genMode}"
                });
                DockPanel.SetDock(head.Children[1], Dock.Right);
            }
            if (midiMapped)
            {
                head.Children.Add(new TextBlock
                {
                    Text = "M",
                    Style = (Style)FindResource("Mono"),
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = (Brush)FindResource("Mag"),
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(3, 0, 0, 0),
                    ToolTip = "Layer com mapping MIDI (veja MIDI MAP)"
                });
                DockPanel.SetDock(head.Children[^1], Dock.Right);
            }
            Grid.SetRow(head, 0);
            grid.Children.Add(head);

            var thumb = new Border
            {
                Height = 30,
                Margin = new Thickness(0, 2, 0, 3),
                CornerRadius = new CornerRadius(2),
                Background = padImg != null
                    ? new ImageBrush(padImg) { Stretch = Stretch.UniformToFill }
                    : accentBrush ?? thumbBrush,
                Child = padImg != null ? null : new TextBlock
                {
                    Text = extGlyph,
                    Style = (Style)FindResource("Mono"),
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = visible ? (Brush)FindResource("Text") : (Brush)FindResource("Faint"),
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            Grid.SetRow(thumb, 1);
            grid.Children.Add(thumb);

            var mid = new TextBlock
            {
                Text = name,
                Style = (Style)FindResource("Mono"),
                FontSize = 12,
                Foreground = visible ? (Brush)FindResource("Text") : (Brush)FindResource("Faint"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetRow(mid, 2);
            grid.Children.Add(mid);

            var foot = new DockPanel { LastChildFill = false };
            foot.Children.Add(new TextBlock
            {
                Text = visible ? "ON" : "off",
                Style = (Style)FindResource("Mono"),
                FontSize = 12,
                Foreground = visible ? (Brush)FindResource("Acc") : (Brush)FindResource("Faint"),
                VerticalAlignment = VerticalAlignment.Center
            });
            if (drafted)
            {
                foot.Children.Add(new TextBlock
                {
                    Text = "✎",
                    Style = (Style)FindResource("Mono"),
                    FontSize = 12,
                    Foreground = (Brush)FindResource("Acc"),
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    ToolTip = "Edições em rascunho (audition) — TAKE confirma"
                });
                DockPanel.SetDock(foot.Children[1], Dock.Right);
            }
            Grid.SetRow(foot, 3);
            grid.Children.Add(foot);

            var opacTrack = new Border
            {
                Height = 3,
                Margin = new Thickness(0, 2, 0, 0),
                CornerRadius = new CornerRadius(1),
                Background = new SolidColorBrush(Color.FromArgb(0x20, 0x7E, 0x93, 0xA8)),
                Child = new Border
                {
                    Height = 3,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                    CornerRadius = new CornerRadius(1),
                    Background = new SolidColorBrush(Color.FromRgb(0x45, 0xD2, 0xFF)),
                    Width = Math.Max(2, (108 - 12) * opacity)
                }
            };
            Grid.SetRow(opacTrack, 4);
            grid.Children.Add(opacTrack);

            pad.Child = grid;
            var padIndex = i;
            pad.MouseLeftButtonDown += (_, e) =>
            {
                if (System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift))
                {
                    SelectLayerByRawIndex(padIndex);
                }
                else
                {
                    // Resolume-style: o pad disparado tambem vira a layer
                    // selecionada — 1 clique = tocar + apontar.
                    SelectLayerByRawIndex(padIndex);
                    if (_scenes != null && _project != null &&
                        _scenes.ToggleLayerVisible(padIndex, out var vis))
                    {
                        _project.MarkDirty("layer-visible");
                        _layerSig = "";
                        StatusText.Text = $"Status: layer L{padIndex + 1} {(vis ? "ON" : "off")}";
                    }
                }
                RefreshLayers();
                e.Handled = true;
            };
            // Botão direito = cor do clipe (estilo Arena): tingi o thumb e o
            // rótulo L##. "padrão" limpa o accent_color do LayerData.
            pad.MouseRightButtonDown += (_, e) =>
            {
                var menu = new ContextMenu();
                foreach (var (hex, label) in PadAccentPalette)
                {
                    var mi = new MenuItem { Header = $"cor: {label}" };
                    var picked = hex;
                    mi.Click += (_, _) =>
                    {
                        if (_scenes != null && _scenes.SetLayerAccent(padIndex, picked))
                        {
                            _project?.MarkDirty("layer-accent");
                            _layerSig = "";
                            RefreshLayerPads();
                            RefreshLayers();
                        }
                    };
                    menu.Items.Add(mi);
                }
                menu.PlacementTarget = pad;
                menu.IsOpen = true;
                e.Handled = true;
            };
            LayerPadsPanel.Children.Add(pad);
        }

        // Slot "+" estilo Resolume: proximo clipe vazio — abre o picker de
        // midia que cria a layer na cena (mesmo caminho do botao VIDEO).
        var addPad = new Border
        {
            Width = 108,
            Height = 84,
            Margin = new Thickness(0, 0, 5, 5),
            CornerRadius = new CornerRadius(3),
            Cursor = System.Windows.Input.Cursors.Hand,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            BorderThickness = new Thickness(1),
            ToolTip = "Adicionar mídia como nova layer (vídeo/imagem)",
            Child = new TextBlock
            {
                Text = "＋",
                Style = (Style)FindResource("Mono"),
                FontSize = 22,
                Foreground = (Brush)FindResource("Faint"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        // borda tracejada nao existe em BorderBrush — usa estilo solido faint
        addPad.BorderBrush = (Brush)FindResource("Faint");
        addPad.MouseLeftButtonDown += (_, e) =>
        {
            VideoPick_Click(addPad, e);
            e.Handled = true;
        };
        LayerPadsPanel.Children.Add(addPad);
    }

    /// <summary>Seleciona a layer pelo índice RAW (mesmo do MIDI/mappings):
    /// converte para o índice resolvido de EditingLayers por LayerData.Id.
    /// Layers ocultas não resolvem — retorno false.</summary>
    private bool SelectLayerByRawIndex(int rawIndex)
    {
        if (_scenes == null || _project == null) return false;
        var editIndex = _scenes.EditingSceneIndex;
        var scenes = _project.Current.Scenes;
        if (editIndex < 0 || editIndex >= scenes.Count) return false;
        var raw = scenes[editIndex].Layers;
        if (rawIndex < 0 || rawIndex >= raw.Count) return false;
        var id = raw[rawIndex].Id;
        var resolved = _scenes.EditingLayers;
        for (var i = 0; i < resolved.Count; i++)
        {
            if (resolved[i].Data?.Id != id) continue;
            _selectedLayerIndex = i;
            RefreshLayers();
            RefreshMappingContext();
            RefreshLayerOverlays();
            return true;
        }
        return false;
    }

    /// <summary>
    /// LAYER CHIPS sobre o PREVIEW (deck estilo Resolume): uma chip por layer
    /// da cena em edição — clique seleciona, × remove (com confirmação), +
    /// adiciona. Espelha a lista // LAYERS mas no alcance do monitor.
    /// </summary>
    private void RefreshLayerChips(IReadOnlyList<SceneLayer> resolved)
    {
        if (LayerChipsPanel == null) return;
        LayerChipsPanel.Children.Clear();
        for (var i = 0; i < resolved.Count; i++)
        {
            var layer = resolved[i];
            var data = layer.Data;
            var name = data?.Name
                ?? Path.GetFileName(data?.MediaUri ?? layer.Source.Uri);
            if (string.IsNullOrEmpty(name)) name = "layer";
            var drafted = _scenes?.HasLayerDraft(data?.Id) == true;
            var selected = i == _selectedLayerIndex;
            var chipIndex = i;

            var chip = new Border
            {
                Background = selected
                    ? new SolidColorBrush(Color.FromArgb(0x33, 0x45, 0xC8, 0xF0))
                    : new SolidColorBrush(Color.FromArgb(0x14, 0x45, 0xC8, 0xF0)),
                BorderBrush = selected ? (Brush)FindResource("Acc") : (Brush)FindResource("Hairline"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(6, 1, 3, 1),
                Margin = new Thickness(0, 0, 4, 3),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = $"Layer {i + 1}: {name} — clique para selecionar; use os contornos no PREVIEW para mover/redimensionar"
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock
            {
                Text = $"{(drafted ? "✎ " : "")}L{i + 1:D2} {name}",
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Foreground = drafted ? (Brush)FindResource("Acc") : (Brush)FindResource("Text"),
                VerticalAlignment = System.Windows.VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 140
            });
            var del = new TextBlock
            {
                Text = " ×",
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = (Brush)FindResource("Faint"),
                VerticalAlignment = System.Windows.VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 0, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Remover esta layer (pede confirmação)"
            };
            del.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                _selectedLayerIndex = chipIndex;
                DeleteSelectedLayer();
            };
            sp.Children.Add(del);
            chip.Child = sp;
            chip.MouseLeftButtonDown += (_, _) =>
            {
                _selectedLayerIndex = chipIndex;
                RefreshMappingContext();
                RefreshLayers();
            };
            LayerChipsPanel.Children.Add(chip);
        }
    }

    private static string UriPrefix(string uri)
    {
        if (uri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase)) return "CAM";
        var ext = Path.GetExtension(uri).ToLowerInvariant();
        return ext is ".mp4" or ".mov" or ".avi" or ".webm" or ".mkv" or ".m4v" ? "VID"
            : ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".webp" ? "IMG"
            : "GEN";
    }

    // Finds the first video-transport layer of the audition/edit scene.
    private (int DataIndex, LayerData Data, SceneLayer Layer)? FindVideoLayer()
    {
        if (_scenes == null || _project == null) return null;
        var scenes = _project.Current.Scenes;
        var editIndex = _scenes.EditingSceneIndex;
        if (editIndex < 0 || editIndex >= scenes.Count) return null;
        var dataLayers = scenes[editIndex].Layers;
        foreach (var sl in _scenes.EditingLayers)
        {
            if (sl.Source is not IVideoTransport || sl.Data == null) continue;
            var di = dataLayers.IndexOf(sl.Data);
            if (di >= 0) return (di, sl.Data, sl);
        }
        return null;
    }

    private bool _vtStripVisible;

    private void RefreshTransport()
    {
        var found = FindVideoLayer();
        // A faixa de transporte so existe para clips de video — sem nenhum,
        // ela some e devolve ~70px de altura para o canvas.
        var wantVisible = found != null;
        if (ChromeVt != null && ChromeVt.Visibility != (wantVisible ? Visibility.Visible : Visibility.Collapsed))
            ChromeVt.Visibility = wantVisible ? Visibility.Visible : Visibility.Collapsed;
        _vtStripVisible = wantVisible;
        if (found == null)
        {
            VtStateText.Text = "sem video";
            VtLabel.Text = "L? · MEDIA";
            if (VtAudioBtn != null)
            {
                VtAudioBtn.IsEnabled = false;
                VtAudioBtn.Style = (Style)VtAudioBtn.FindResource("SegBtn");
            }
            return;
        }
        var (di, data, sl) = found.Value;
        VtStateText.Text = sl.Source.State.ToString();
        VtLabel.Text = $"L{di + 1} · {data.Name}";
        VtNameText.Text = Path.GetFileName(data.MediaUri);
        VtInText.Text = FmtTc(data.InPoint);
        VtOutText.Text = data.OutPoint > 0 ? FmtTc(data.OutPoint) : "--:--";
        var pos = sl.Source is IVideoTransport t ? t.PositionSeconds : 0;
        VtPosText.Text = FmtTc(pos);
        SetSegMode(VtOnceBtn, VtLoopBtn, VtPingBtn, data.Loop);
        if (VtAudioBtn != null)
        {
            VtAudioBtn.IsEnabled = true;
            VtAudioBtn.Style = (Style)VtAudioBtn.FindResource(data.AudioEnabled ? "SegBtnOn" : "SegBtn");
            var audioStatus = data.AudioEnabled ? VideoAudioBus.StatusOf(data.MediaUri) : "";
            VtAudioBtn.ToolTip = (data.AudioEnabled
                ? $"áudio do clipe ON — {audioStatus} (clique para desligar)"
                : "áudio do clipe OFF — clique para ligar na mix")
                + " — por layer: botão 'A' na lista // LAYERS";
        }
        _uiSync = true;
        VtSpeedSlider.Value = Math.Clamp(data.Speed, 0.25, 4);
        VtSpeedText.Text = $"{data.Speed:F2}x";
        VtSyncSlider.Value = Math.Clamp(data.SyncOffset, -2, 2);
        VtSyncText.Text = $"{data.SyncOffset:+0.00;-0.00;0.00}s";
        _uiSync = false;
    }

}
