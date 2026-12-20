using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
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
/// I7 fatia 14 — paineis vivos do inspector: LAYER XY pad, rota de mapping
/// (surface/slice/screen), RefreshLayers/LayerMatrix/LayerChips, video
/// transport, painel generativo, painel cinema + timeline de cues, painel
/// de audio e readouts do topo. Extraido de MainWindow.xaml.cs sem mudanca
/// de logica (partial class). _xyPadDragging/_vtStripVisible migraram junto.
/// </summary>
public partial class MainWindow
{
    // ---- LAYER XY pad: 2D position of the selected layer's rect (center-mapped) ----

    private bool _xyPadDragging;

    private SceneLayer? SelectedSceneLayer() =>
        _scenes?.EditingLayers.ElementAtOrDefault(_selectedLayerIndex);

    private LayerData? SelectedLayerData() => SelectedSceneLayer()?.Data;

    /// <summary>
    /// MIDI "layer.select": o alvo do mapping é o índice RAW na lista de
    /// layers da cena em edição (inclui layers ocultas, que não aparecem em
    /// EditingLayers). Converte para o índice resolvido — layers ocultas não
    /// têm chip/fader no inspector, então o pedido é ignorado para elas.
    /// </summary>
    private void OnMidiSelectLayer(int rawIndex) => SelectLayerByRawIndex(rawIndex);

    private void PositionLayerXYDot()
    {
        if (LayerXYDot == null || LayerXYPad == null) return;
        var layer = SelectedLayerData();
        if (layer == null || LayerXYPad.ActualWidth <= 0 || LayerXYPad.ActualHeight <= 0)
        {
            LayerXYDot.Opacity = 0;
            return;
        }
        LayerXYDot.Opacity = 1;
        var cx = (layer.RectX + layer.RectW * 0.5) * LayerXYPad.ActualWidth;
        var cy = (layer.RectY + layer.RectH * 0.5) * LayerXYPad.ActualHeight;
        LayerXYDot.Margin = new Thickness(cx - 4.5, cy - 4.5, 0, 0);
    }

    private void LayerXYPad_Down(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _xyPadDragging = true;
        LayerXYPad.CaptureMouse();
        ApplyLayerXYPad(e.GetPosition(LayerXYPad));
    }

    private void LayerXYPad_Move(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_xyPadDragging) ApplyLayerXYPad(e.GetPosition(LayerXYPad));
    }

    private void LayerXYPad_Up(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _xyPadDragging = false;
        LayerXYPad.ReleaseMouseCapture();
    }

    private void ApplyLayerXYPad(System.Windows.Point pos)
    {
        if (_scenes == null || _project == null || LayerXYPad.ActualWidth <= 0 || LayerXYPad.ActualHeight <= 0) return;
        var sl = SelectedSceneLayer();
        var layer = sl?.Data;
        if (sl == null || layer == null) return;
        var px = Math.Clamp(pos.X / LayerXYPad.ActualWidth, 0.0, 1.0);
        var py = Math.Clamp(pos.Y / LayerXYPad.ActualHeight, 0.0, 1.0);
        double x, y, w, h;
        if (System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift))
        {
            // Shift+drag = resize a partir do centro atual (funciona p/ shader
            // generativo e mídia — SetLayerRect não distingue o tipo da layer).
            var cx = layer.RectX + layer.RectW * 0.5;
            var cy = layer.RectY + layer.RectH * 0.5;
            w = Math.Clamp(Math.Abs(px - cx) * 2.0, 0.02, 1.0);
            h = Math.Clamp(Math.Abs(py - cy) * 2.0, 0.02, 1.0);
            x = Math.Clamp(cx - w * 0.5, 0.0, 1.0 - w);
            y = Math.Clamp(cy - h * 0.5, 0.0, 1.0 - h);
        }
        else
        {
            w = layer.RectW;
            h = layer.RectH;
            x = Math.Clamp(px - w * 0.5, 0.0, 1.0 - w);
            y = Math.Clamp(py - h * 0.5, 0.0, 1.0 - h);
        }
        if (_scenes.SetLayerRect(sl, x, y, w, h))
        {
            _project.MarkDirty("layer-rect");
            PositionLayerXYDot();
            RefreshMappingContext();
        }
    }

    private void MappingInspectorBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string target }) return;
        var surface = _mapping?.Surfaces.ElementAtOrDefault(_mapping.SelectedIndex);
        var slice = _advancedOutput?.SelectedSlice;
        switch (target)
        {
            case "surface-visible" when surface != null && _mapping != null:
                _mapping.SetVisible(_mapping.SelectedIndex, !surface.Visible);
                break;
            case "surface-mask" when surface != null && _mapping != null:
                var nextMask = surface.MaskMode switch
                {
                    "none" => "rect",
                    "rect" => "ellipse",
                    "ellipse" => "none",
                    _ => "rect"
                };
                _mapping.SetMaskMode(_mapping.SelectedIndex, nextMask);
                break;
            case "slice-visible" when slice != null && _advancedOutput != null:
                _advancedOutput.SetSliceVisible(slice, !slice.Visible);
                break;
            case "slice-mask" when slice != null && _advancedOutput != null:
                _advancedOutput.SetSliceMaskEnabled(slice, !(slice.Mask?.Enabled == true));
                break;
            case "input-mode" when _advancedOutput != null:
                _advancedOutput.EditorMode = AdvancedOutputEditorMode.InputSelection;
                ToggleAdvancedOutputOverlay(true);
                break;
            case "output-mode" when _advancedOutput != null:
                _advancedOutput.EditorMode = AdvancedOutputEditorMode.OutputTransformation;
                ToggleAdvancedOutputOverlay(true);
                break;
            case "mesh-smooth" when slice != null && _advancedOutput != null:
                _advancedOutput.SetMeshSmooth(slice, !(slice.OutputMesh?.Smooth == true));
                ToggleAdvancedOutputOverlay(true);
                break;
            case "mask-add" when slice?.Mask?.Polygon is { Count: >= 3 } poly && _advancedOutput != null:
            {
                // Insert the midpoint of the longest edge — deterministic and
                // usually exactly where the operator wants more resolution.
                var bestLen = -1.0;
                var bestIndex = 0;
                for (var i = 0; i < poly.Count; i++)
                {
                    var a = poly[i];
                    var b = poly[(i + 1) % poly.Count];
                    var len = (b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y);
                    if (len > bestLen) { bestLen = len; bestIndex = i; }
                }
                var a2 = poly[bestIndex];
                var b2 = poly[(bestIndex + 1) % poly.Count];
                _advancedOutput.InsertSliceMaskPoint(slice, bestIndex + 1,
                    (a2.X + b2.X) * 0.5, (a2.Y + b2.Y) * 0.5);
                break;
            }
            case "mask-del" when slice?.Mask?.Polygon is { Count: > 3 } && _advancedOutput != null:
            {
                var index = _selectedMaskPoint >= 0 && _selectedMaskPoint < slice.Mask.Polygon.Count
                    ? _selectedMaskPoint
                    : slice.Mask.Polygon.Count - 1;
                _advancedOutput.RemoveSliceMaskPoint(slice, index);
                _selectedMaskPoint = -1;
                break;
            }
        }
        RefreshMappingContext();
    }

    private void RestorePersistedMappingRoute(LayerData? layer)
    {
        if (layer == null || _project == null) return;
        var route = _project.Current.MappingRoutes.FirstOrDefault(item => item.LayerId == layer.Id);
        if (route == null) return;

        if (_mapping != null && !string.IsNullOrWhiteSpace(route.SurfaceId))
        {
            var surfaceIndex = -1;
            for (var index = 0; index < _mapping.Surfaces.Count; index++)
            {
                if (_mapping.Surfaces[index].Id != route.SurfaceId) continue;
                surfaceIndex = index;
                break;
            }
            if (surfaceIndex >= 0) _mapping.SelectedIndex = surfaceIndex;
        }

        if (_advancedOutput != null && !string.IsNullOrWhiteSpace(route.SliceId))
        {
            for (var screenIndex = 0; screenIndex < _advancedOutput.Settings.Screens.Count; screenIndex++)
            {
                var sliceIndex = _advancedOutput.Settings.Screens[screenIndex].Slices
                    .FindIndex(slice => slice.Id == route.SliceId);
                if (sliceIndex < 0) continue;
                _advancedOutput.SelectedScreenIndex = screenIndex;
                _advancedOutput.SelectedSliceIndex = sliceIndex;
                break;
            }
        }
    }

    private void PersistMappingRoute()
    {
        if (_project == null || _scenes == null) return;
        var layer = _scenes?.EditingLayers.ElementAtOrDefault(_selectedLayerIndex)?.Data;
        if (layer == null) return;

        var route = _project.Current.MappingRoutes.FirstOrDefault(item => item.LayerId == layer.Id);
        if (route == null)
        {
            route = new MappingRouteData { LayerId = layer.Id };
            _project.Current.MappingRoutes.Add(route);
        }

        route.SurfaceId = _mapping?.Surfaces.ElementAtOrDefault(_mapping.SelectedIndex)?.Id ?? "";
        route.ScreenId = _advancedOutput?.SelectedScreen?.Id ?? "";
        route.SliceId = _advancedOutput?.SelectedSlice?.Id ?? "";
        _project.MarkDirty("mapping-route");
    }

    private void SurfaceSelectionBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_mapping == null || sender is not Button { Tag: int index }) return;
        _mapping.SelectedIndex = Math.Clamp(index, 0, Math.Max(0, _mapping.Surfaces.Count - 1));
        PersistMappingRoute();
        if (_mapping.Editing) RefreshMappingOverlay();
        RefreshMappingContext();
    }

    private void SliceSelectionBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_advancedOutput == null || sender is not Button { Tag: int index }) return;
        _advancedOutput.SelectedSliceIndex = Math.Clamp(index, 0,
            Math.Max(0, _advancedOutput.SelectedScreen?.Slices.Count - 1 ?? 0));
        PersistMappingRoute();
        ToggleAdvancedOutputOverlay(true);
        RefreshMappingContext();
    }

    private void ScreenSelectionBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_advancedOutput == null || sender is not Button { Tag: int index }) return;
        _advancedOutput.SelectScreen(index);
        PersistMappingRoute();
        ToggleAdvancedOutputOverlay(true);
        RefreshMappingContext();
    }

    private void ScreenAddBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_advancedOutput == null) return;
        var count = _advancedOutput.Settings.Screens.Count;
        _advancedOutput.AddScreen($"Screen {count + 1}", "", 1920, 1080);
        ToggleAdvancedOutputOverlay(true);
        RefreshMappingContext();
        StatusText.Text = $"Status: tela {count + 1} adicionada ({_advancedOutput.Settings.Screens.Count} total)";
    }

    private void ScreenDelBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_advancedOutput == null) return;
        var index = _advancedOutput.SelectedScreenIndex;
        if (!_advancedOutput.RemoveScreen(index)) return;
        ToggleAdvancedOutputOverlay(true);
        RefreshMappingContext();
        StatusText.Text = $"Status: tela {index + 1} removida ({_advancedOutput.Settings.Screens.Count} restantes)";
    }

    private void SliceAddBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_advancedOutput == null) return;
        if (_advancedOutput.SelectedScreen == null)
        {
            _advancedOutput.AddScreen("Screen", "", 1920, 1080);
        }
        var screen = _advancedOutput.SelectedScreen!;
        var slice = _advancedOutput.AddSlice($"Slice {screen.Slices.Count + 1}");
        ToggleAdvancedOutputOverlay(true);
        RefreshMappingContext();
        StatusText.Text = $"Status: slice {slice.Name} adicionado (tela {_advancedOutput.SelectedScreenIndex + 1})";
    }

    private void SliceDelBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_advancedOutput == null) return;
        var screenIndex = _advancedOutput.SelectedScreenIndex;
        var sliceIndex = _advancedOutput.SelectedSliceIndex;
        if (!_advancedOutput.RemoveSlice(screenIndex, sliceIndex)) return;
        ToggleAdvancedOutputOverlay(true);
        RefreshMappingContext();
        StatusText.Text = $"Status: slice {sliceIndex + 1} removido";
    }

    private void RefreshLayerMatrix()
    {
        if (_scenes == null || _project == null) return;
        var scenes = _project.Current.Scenes;
        var maxLayers = scenes.Count == 0 ? 0 : scenes.Max(scene => scene.Layers.Count);
        var sig = $"{_scenes.ActiveSceneIndex}|{_scenes.EditingSceneIndex}|{_selectedLayerIndex}|{scenes.Count}|{maxLayers}|" +
            string.Join('|', scenes.Select(scene => string.Join(',', scene.Layers.Select(layer =>
                $"{layer.Name}:{layer.MediaUri}:{layer.GenMode}:{layer.Opacity:F2}:{layer.Visible}"))));
        MatrixInfoText.Text = $"{scenes.Count}×{maxLayers}";
        if (sig == _matrixSig) return;
        _matrixSig = sig;
        LayerMatrixPanel.Children.Clear();
        if (scenes.Count == 0 || maxLayers == 0)
        {
            LayerMatrixPanel.Children.Add(new TextBlock
            {
                Text = "sem cenas ou layers",
                Style = (Style)FindResource("Mono"),
                FontSize = 12,
                Foreground = (Brush)FindResource("Faint")
            });
            RefreshMappingRoute();
            return;
        }

        var header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(new TextBlock
        {
            Text = "LAYER ↓",
            Width = 42,
            Style = (Style)FindResource("Mono"),
            FontSize = 12,
            Foreground = (Brush)FindResource("Faint"),
            VerticalAlignment = VerticalAlignment.Center
        });
        for (var sceneIndex = 0; sceneIndex < scenes.Count; sceneIndex++)
        {
            var sceneName = string.IsNullOrWhiteSpace(scenes[sceneIndex].Name)
                ? $"Cena {sceneIndex + 1:D2}"
                : scenes[sceneIndex].Name;
            var sceneLabel = new StackPanel { Orientation = Orientation.Vertical, IsHitTestVisible = false };
            sceneLabel.Children.Add(new TextBlock
            {
                Text = (sceneIndex + 1).ToString("D2"),
                Style = (Style)FindResource("Mono"),
                FontSize = 12,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center
            });
            sceneLabel.Children.Add(new TextBlock
            {
                Text = sceneName,
                Style = (Style)FindResource("Mono"),
                FontSize = 12,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 110,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center
            });
            sceneLabel.Children.Add(new TextBlock
            {
                Text = "TAKE",
                Style = (Style)FindResource("Mono"),
                FontSize = 6,
                Foreground = (Brush)FindResource("Acc"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center
            });
            var sceneButton = new Button
            {
                Content = sceneLabel,
                Width = 120,
                Height = 48,
                Padding = new Thickness(3),
                Margin = new Thickness(2, 0, 2, 4),
                Tag = sceneIndex,
                Style = (Style)FindResource(sceneIndex == _scenes.ActiveSceneIndex ? "SegBtnOn" : "SegBtn"),
                ToolTip = $"Coluna {sceneIndex + 1:D2} · {sceneName} — clique dispara o look inteiro no programa; pads abaixo são as layers"
            };
            sceneButton.Click += MatrixColumnHeader_Click;
            header.Children.Add(sceneButton);
        }
        LayerMatrixPanel.Children.Add(header);

        // Cells carry RAW SceneData.Layers indices; _selectedLayerIndex is a
        // RESOLVED index — map raw->resolved for the audition scene so the
        // highlight lands on the right cell when layers are filtered.
        int[]? activeRawToResolved = null;
        var activeIdx = _scenes.EditingSceneIndex;
        if (activeIdx >= 0 && activeIdx < scenes.Count)
        {
            var rawLayers = scenes[activeIdx].Layers;
            var resolved = _scenes.EditingLayers;
            activeRawToResolved = new int[rawLayers.Count];
            for (var r = 0; r < rawLayers.Count; r++)
            {
                activeRawToResolved[r] = -1;
                for (var q = 0; q < resolved.Count; q++)
                {
                    if (resolved[q].Data?.Id == rawLayers[r].Id)
                    {
                        activeRawToResolved[r] = q;
                        break;
                    }
                }
            }
        }

        for (var layerIndex = 0; layerIndex < maxLayers; layerIndex++)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock
            {
                Text = $"L{layerIndex + 1:D2}",
                Width = 42,
                Style = (Style)FindResource("Mono"),
                FontSize = 12,
                Foreground = (Brush)FindResource("Muted"),
                VerticalAlignment = VerticalAlignment.Center
            });
            for (var sceneIndex = 0; sceneIndex < scenes.Count; sceneIndex++)
            {
                var sceneName = string.IsNullOrWhiteSpace(scenes[sceneIndex].Name)
                    ? $"Cena {sceneIndex + 1:D2}"
                    : scenes[sceneIndex].Name;
                var exists = layerIndex < scenes[sceneIndex].Layers.Count;
                var layerData = exists ? scenes[sceneIndex].Layers[layerIndex] : null;
                var mediaName = Path.GetFileNameWithoutExtension(layerData?.MediaUri ?? "");
                var clipName = layerData == null
                    ? ""
                    : !string.IsNullOrWhiteSpace(layerData.GenMode) ? layerData.GenMode
                    : !string.IsNullOrWhiteSpace(mediaName) ? mediaName
                    : string.IsNullOrWhiteSpace(layerData.Name) ? $"Layer {layerIndex + 1:D2}" : layerData.Name;
                var cellContent = new StackPanel { Orientation = Orientation.Vertical, IsHitTestVisible = false };
                cellContent.Children.Add(new TextBlock
                {
                    Text = exists ? clipName : "—",
                    Style = (Style)FindResource("Mono"),
                    FontSize = 7,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = 110,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center
                });
                cellContent.Children.Add(new TextBlock
                {
                    Text = exists ? $"L{layerIndex + 1:D2} · {(layerData!.Visible ? "ON" : "OFF")}" : $"L{layerIndex + 1:D2} · vazio",
                    Style = (Style)FindResource("Mono"),
                    FontSize = 6,
                    Foreground = (Brush)FindResource("Faint"),
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center
                });
                var cell = new Button
                {
                    Content = cellContent,
                    Width = 120,
                    Height = 56,
                    Padding = new Thickness(4),
                    Margin = new Thickness(2),
                    Tag = new MatrixCellSelection { SceneIndex = sceneIndex, LayerIndex = layerIndex },
                    IsEnabled = exists,
                    Opacity = layerData?.Visible == false ? 0.48 : 1.0,
                    Style = (Style)FindResource(sceneIndex == _scenes.EditingSceneIndex && exists &&
                        activeRawToResolved != null && layerIndex < activeRawToResolved.Length &&
                        activeRawToResolved[layerIndex] == _selectedLayerIndex ? "ClipPadBtnOn" : "ClipPadBtn"),
                    BorderBrush = layerData?.Visible == false
                        ? (Brush)FindResource("Hairline")
                        : layerData?.GenMode is { Length: > 0 }
                            ? (Brush)FindResource("Mag")
                            : layerData != null ? (Brush)FindResource("Acc") : (Brush)FindResource("Hairline"),
                    BorderThickness = new Thickness(1),
                    ToolTip = exists
                        ? $"{sceneName} · Layer {layerIndex + 1:D2}: {clipName} — clique coloca a cena em audição e seleciona a layer"
                        : $"{sceneName} · Layer {layerIndex + 1:D2}: slot vazio"
                };
                cell.Click += MatrixCell_Click;
                row.Children.Add(cell);
            }
            LayerMatrixPanel.Children.Add(row);
        }
        RefreshMappingRoute();
    }

    private void RefreshMappingRoute()
    {
        if (_scenes == null || _project == null || _scenes.EditingSceneIndex < 0 ||
            _scenes.EditingSceneIndex >= _project.Current.Scenes.Count)
        {
            MappingRouteText.Text = "Layer → Surface → Slice: --";
            return;
        }

        var editLayers = _scenes.EditingLayers;
        var layerName = editLayers.Count > 0
            ? (editLayers[0].Data?.Name ?? Path.GetFileName(editLayers[0].Data?.MediaUri ?? ""))
            : "sem layer";
        var slice = _advancedOutput?.SelectedSlice;
        var sliceName = slice?.Name ?? "sem slice";
        var surface = string.IsNullOrWhiteSpace(slice?.SourceSurfaceId) ? "surface --" : slice.SourceSurfaceId;
        MappingRouteText.Text = $"{layerName} → {surface} → {sliceName}";
    }

    private void RefreshLayers()
    {
        if (_scenes == null || _project == null) return;
        var scenes = _project.Current.Scenes;
        var active = _scenes.EditingSceneIndex;
        var sig = $"{active}|{_scenes.ActiveSceneIndex}|{_selectedLayerIndex}|{_scenes.PendingDraftCount}|" + string.Join(',', _scenes.EditingLayers.Select(l =>
            (l.Data?.Name ?? l.Source.Uri) + ":" + l.Opacity.ToString("F2")
            + (l.Data?.AudioEnabled == true ? ":A" : "")
            + ":" + (LayerData.NormalizeFitMode(l.Data?.FitMode) ?? "auto")
            + (!string.IsNullOrEmpty(l.Data?.PlaylistDir) ? ":PL" : "")
            + (!string.IsNullOrEmpty(l.Data?.GenMode) ? ":G" + l.Data!.GenMode : "")));
        LayerSceneText.Text = active >= 0 && active < scenes.Count ? $"scene {active + 1:D2}" : "scene --";
        RefreshDeckFaders();
        UpdateKinectMicButton();
        RefreshLayerOverlays();
        RefreshPlaylistStatus();
        // While an opacity-bar drag is captured, rebuilding rows would kill the
        // mouse capture — skip the rebuild; drag-end calls RefreshLayers.
        if (_layerOpDrag != null) return;
        if (sig == _layerSig) return;
        _layerSig = sig;
        LayerListPanel.Children.Clear();
        var resolved = _scenes.EditingLayers;
        var i = 0;
        // Display top-of-stack first: the LAST resolved layer draws on top,
        // so iterating backwards shows the front layer at the top of the list.
        for (var layerIndex = resolved.Count - 1; layerIndex >= 0; layerIndex--)
        {
            var layer = resolved[layerIndex];
            var data = layer.Data;
            var uri = data?.MediaUri ?? layer.Source.Uri;
            var name = data?.Name ?? Path.GetFileName(uri);
            var tag = string.IsNullOrEmpty(uri) ? "VAZIA" : UriPrefix(uri);
            if (!string.IsNullOrWhiteSpace(data?.PlaylistDir)) tag = "PL";
            var selected = layerIndex == _selectedLayerIndex;
            var row = new Grid
            {
                Margin = new Thickness(0, 3, 0, 3),
                Background = selected
                    ? new SolidColorBrush(Color.FromArgb(0x26, 0x45, 0xC8, 0xF0))
                    : Brushes.Transparent,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.MouseLeftButtonDown += (_, e) =>
            {
                var source = e.OriginalSource as DependencyObject;
                while (source != null && !ReferenceEquals(source, row))
                {
                    if (source is System.Windows.Controls.ComboBox) return;
                    source = VisualTreeHelper.GetParent(source);
                }
                _selectedLayerIndex = layerIndex;
                RefreshMappingContext();
                RefreshLayers();
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            var tagBlock = new Border
            {
                BorderBrush = (Brush)FindResource("Hairline"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(0, 1, 0, 1),
                Child = new TextBlock
                {
                    Text = tag,
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 12,
                    Foreground = (Brush)FindResource("AccDim"),
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center
                }
            };
            var drafted = _scenes.HasLayerDraft(data?.Id);
            var nameText = new TextBlock
            {
                Text = (drafted ? "✎ " : "") + name,
                FontSize = 12,
                Foreground = drafted ? (Brush)FindResource("Acc") : (Brush)FindResource("Text"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = System.Windows.VerticalAlignment.Center
            };
            // Chip FIT na linha: ciclo AUTO→FIT→COVER→STRETCH. FIT = letterbox
            // sem distorcer (recomendado p/ vídeo vertical), COVER = preenche
            // cortando, STRETCH = deforma, AUTO = herda o modo global. Antes
            // o controle só existia no inspector de mapping — invisível.
            var fitMode = LayerData.NormalizeFitMode(data?.FitMode);
            var fitChip = new TextBlock
            {
                Text = fitMode?.ToUpperInvariant() ?? "AUTO",
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = fitMode == null ? (Brush)FindResource("Faint") : (Brush)FindResource("AccDim"),
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = System.Windows.VerticalAlignment.Center,
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Aspecto da mídia nesta layer — clique cicla: AUTO (herda global) → FIT (letterbox, sem distorcer) → COVER (preenche, corta bordas) → STRETCH (estica)"
            };
            var fitLayer = layer;
            fitChip.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                var next = fitMode switch
                {
                    null => "fit",
                    "fit" => "cover",
                    "cover" => "stretch",
                    _ => null
                };
                if (!_scenes!.SetLayerFitMode(fitLayer, next)) return;
                _project?.MarkDirty("layer-fit-mode");
                _layerSig = "";
                RefreshLayers();
                StatusText.Text = next == null
                    ? "Status: layer fit = AUTO (herda o modo global)"
                    : $"Status: layer fit = {next}";
            };
            var namePanel = new StackPanel { Orientation = Orientation.Horizontal };
            namePanel.Children.Add(nameText);
            namePanel.Children.Add(fitChip);
            // O FX aparece dentro da própria linha da fonte, sem depender do inspector.
            var shaderPicker = new System.Windows.Controls.ComboBox
            {
                FontSize = 12,
                Height = 22,
                Margin = new Thickness(2, 2, 2, 0),
                Padding = new Thickness(3, 0, 2, 0),
                ToolTip = "Shader desta layer. Mídia mantém a fonte original; os modos gen: compõem sobre ela."
            };
            if (data?.Effects is { Length: > 0 } chain)
                shaderPicker.Items.Add(new ComboBoxItem { Content = $"FX DA LAYER · Cadeia ({chain.Length})", Tag = "__chain" });
            shaderPicker.Items.Add(new ComboBoxItem { Content = "FX DA LAYER · Mídia (sem shader)", Tag = "" });
            string? category = null;
            foreach (var effect in Generative.LayerEffectCatalog.Effects)
            {
                if (category != effect.Category)
                {
                    category = effect.Category;
                    shaderPicker.Items.Add(new ComboBoxItem
                    {
                        Content = category, IsEnabled = false, FontWeight = FontWeights.Bold
                    });
                }
                var globalOnly = GenerativeModule.ModeRequiresFeedback(effect.Mode);
                shaderPicker.Items.Add(new ComboBoxItem
                {
                    Content = globalOnly ? $"FX DA LAYER · gen: {LayerEffectCatalog.DisplayName(effect.Mode)} (só global)" : $"FX DA LAYER · gen: {LayerEffectCatalog.DisplayName(effect.Mode)}",
                    Tag = effect.Mode,
                    ToolTip = effect.Description,
                    IsEnabled = !globalOnly
                });
            }
            var selectedShaderIndex = 0;
            if (!string.IsNullOrWhiteSpace(data?.GenMode))
            {
                var normalizedMode = GenerativeModule.NormalizeModeName(data!.GenMode);
                for (var shaderIndex = 1; shaderIndex < shaderPicker.Items.Count; shaderIndex++)
                {
                    if (string.Equals((shaderPicker.Items[shaderIndex] as ComboBoxItem)?.Tag as string,
                            normalizedMode, StringComparison.Ordinal))
                    {
                        selectedShaderIndex = shaderIndex;
                        break;
                    }
                }
            }
            shaderPicker.SelectedIndex = selectedShaderIndex;
            var pickerLayer = layer;
            var pickerIndex = layerIndex;
            shaderPicker.PreviewMouseLeftButtonDown += (_, _) =>
            {
                if (_selectedLayerIndex == pickerIndex) return;
                _selectedLayerIndex = pickerIndex;
                row.Background = new SolidColorBrush(Color.FromArgb(0x26, 0x45, 0xC8, 0xF0));
                RefreshMappingContext();
            };
            shaderPicker.SelectionChanged += (_, _) =>
            {
                if (_scenes == null || _project == null || shaderPicker.SelectedItem is not ComboBoxItem item)
                    return;
                var mode = item.Tag as string;
                if (mode == "__chain") return;
                if (!_scenes.SetLayerGenMode(pickerLayer, string.IsNullOrEmpty(mode) ? null : mode)) return;
                _selectedLayerIndex = pickerIndex;
                _project.MarkDirty("layer-gen-mode");
                _layerSig = "";
                RefreshMappingContext();
                RefreshLayers();
                StatusText.Text = string.IsNullOrEmpty(mode)
                    ? "Status: shader removido desta layer — mídia original"
                    : $"Status: FX '{GenerativeModule.NormalizeModeName(mode)}' aplicado à layer";
            };
            const double opTrackW = 42;
            var opFill = new Border
            {
                HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                Width = opTrackW * layer.Opacity,
                Height = 3,
                Background = (Brush)FindResource("AccDim"),
                CornerRadius = new CornerRadius(1)
            };
            var opTrack = new Border
            {
                Width = opTrackW,
                Height = 8,
                Background = new SolidColorBrush(Color.FromRgb(0x24, 0x2E, 0x3D)),
                CornerRadius = new CornerRadius(1),
                VerticalAlignment = System.Windows.VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0),
                Cursor = System.Windows.Input.Cursors.SizeWE,
                ToolTip = "Arraste para ajustar a opacidade desta layer",
                Child = opFill
            };
            var opVal = new TextBlock
            {
                Text = ((int)Math.Round(layer.Opacity * 100)).ToString(),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Foreground = (Brush)FindResource("Muted"),
                VerticalAlignment = System.Windows.VerticalAlignment.Center
            };
            var dragLayer = layer;
            var dragFill = opFill;
            var dragVal = opVal;
            opTrack.PreviewMouseLeftButtonDown += (_, e) =>
            {
                opTrack.CaptureMouse();
                _layerOpDrag = (dragLayer, dragLayer.Opacity, e.GetPosition(opTrack).X,
                    opTrack, dragFill, dragVal);
                e.Handled = true;
            };
            opTrack.MouseMove += (_, e) =>
            {
                if (_layerOpDrag is not { } d || !ReferenceEquals(d.Track, opTrack)) return;
                var dx = e.GetPosition(opTrack).X - d.StartX;
                var op = Math.Clamp(d.StartOpacity + dx / opTrackW, 0.0, 1.0);
                if (_scenes != null && _project != null && _scenes.SetLayerOpacity(d.Layer, op))
                {
                    _project.MarkDirty("layer-opacity");
                    dragFill.Width = opTrackW * op;
                    dragVal.Text = ((int)Math.Round(op * 100)).ToString();
                }
            };
            opTrack.MouseLeftButtonUp += (_, _) =>
            {
                if (_layerOpDrag != null)
                {
                    _layerOpDrag = null;
                    RefreshLayers();
                }
                opTrack.ReleaseMouseCapture();
            };
            var opPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = System.Windows.VerticalAlignment.Center };
            opPanel.Children.Add(opTrack);
            opPanel.Children.Add(opVal);
            var zPanel = new StackPanel { VerticalAlignment = System.Windows.VerticalAlignment.Center };
            var zUp = new TextBlock
            {
                Text = "↑ Frente",
                FontSize = 7,
                Foreground = (Brush)FindResource("AccDim"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Trazer pra frente (desenha por cima)"
            };
            var zDown = new TextBlock
            {
                Text = "↓ Fundo",
                FontSize = 7,
                Foreground = (Brush)FindResource("Muted"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Mandar pra trás"
            };
            zUp.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                if (_scenes != null && _project != null && _scenes.MoveLayer(layer, +1))
                {
                    _project.MarkDirty("layer-order");
                    if (layer.Data?.Id != null) SelectLayerByDataId(layer.Data.Id);
                    RefreshLayers();
                }
            };
            zDown.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                if (_scenes != null && _project != null && _scenes.MoveLayer(layer, -1))
                {
                    _project.MarkDirty("layer-order");
                    if (layer.Data?.Id != null) SelectLayerByDataId(layer.Data.Id);
                    RefreshLayers();
                }
            };
            zPanel.Children.Add(zUp);
            zPanel.Children.Add(zDown);
            // × por linha: remove a layer direto da lista (mesma confirmação
            // do botão − / Delete — cobre "tirar layers" sem caçar o painel).
            var rowDel = new TextBlock
            {
                Text = "×",
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = (Brush)FindResource("Faint"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = System.Windows.VerticalAlignment.Center,
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Remover esta layer (pede confirmação)"
            };
            var rowDelIndex = layerIndex;
            rowDel.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                _selectedLayerIndex = rowDelIndex;
                DeleteSelectedLayer();
            };
            // Per-layer audio toggle: so' em layers de video com transporte
            // (arquivo local). "A" aceso = trilha entra na mix (VideoAudioBus).
            var audioPanel = new StackPanel { VerticalAlignment = System.Windows.VerticalAlignment.Center };
            if (layer.Source is IVideoTransport && data?.MediaUri.Length > 0)
            {
                var audioOn = data.AudioEnabled;
                var audioToggle = new TextBlock
                {
                    Text = "A",
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = (Brush)FindResource(audioOn ? "Acc" : "Faint"),
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = audioOn
                        ? "Audio do clipe: ON — entra na mix e alimenta os shaders. Clique para mutar."
                        : "Audio do clipe: OFF — clique para ligar na mix"
                };
                var toggleData = data;
                audioToggle.MouseLeftButtonDown += (_, e) =>
                {
                    e.Handled = true;
                    toggleData.AudioEnabled = !toggleData.AudioEnabled;
                    _project?.MarkDirty("ui-layer-audio");
                    _layerSig = "";
                    RefreshLayers();
                    RefreshTransport();
                    StatusText.Text = toggleData.AudioEnabled
                        ? $"Status: audio ON — {Path.GetFileName(toggleData.MediaUri)}"
                        : "Status: audio OFF";
                };
                audioPanel.Children.Add(audioToggle);
            }
            var previewButton = new System.Windows.Controls.Button
            {
                Content = "Prévia", FontSize = 12, Height = 22, Padding = new Thickness(5, 0, 5, 0),
                ToolTip = "Abrir biblioteca de prévias de FX"
            };
            previewButton.Click += (_, e) =>
            {
                e.Handled = true;
                OpenEffectBrowser(mode => shaderPicker.SelectedItem = shaderPicker.Items
                    .Cast<ComboBoxItem>().FirstOrDefault(item => (item.Tag as string) == mode),
                    shaderPicker.SelectedItem is ComboBoxItem selected ? selected.Tag as string : null);
            };
            var fxControls = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(previewButton, Dock.Right);
            var chainButton = new System.Windows.Controls.Button { Content = "Cadeia", FontSize = 12, Height = 22,
                Padding = new Thickness(5, 0, 5, 0), ToolTip = "Ordenar e ajustar efeitos desta camada" };
            chainButton.Click += (_, e) => { e.Handled = true; OpenLayerEffects(layer, data); };
            DockPanel.SetDock(chainButton, Dock.Right);
            fxControls.Children.Add(chainButton);
            fxControls.Children.Add(previewButton);
            fxControls.Children.Add(shaderPicker);
            Grid.SetColumn(tagBlock, 0);
            Grid.SetColumn(namePanel, 1);
            Grid.SetRow(namePanel, 0);
            Grid.SetColumn(fxControls, 0);
            Grid.SetRow(fxControls, 1);
            Grid.SetColumnSpan(fxControls, 6);
            Grid.SetColumn(opPanel, 2);
            Grid.SetColumn(audioPanel, 3);
            Grid.SetColumn(zPanel, 4);
            Grid.SetColumn(rowDel, 5);
            row.Children.Add(tagBlock);
            row.Children.Add(namePanel);
            row.Children.Add(fxControls);
            row.Children.Add(opPanel);
            row.Children.Add(audioPanel);
            row.Children.Add(zPanel);
            row.Children.Add(rowDel);
            LayerListPanel.Children.Add(row);
            i++;
        }
        if (i == 0)
        {
            LayerListPanel.Children.Add(new TextBlock
            {
                Text = "sem layers — cena vazia",
                Style = (Style)FindResource("Mono"),
                FontSize = 12,
                Foreground = (Brush)FindResource("Faint"),
                Margin = new Thickness(0, 4, 0, 4)
            });
        }
        RefreshLayerChips(resolved);
        RefreshLayerPads();
        RefreshMediaBank();
    }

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

    private static void SetSegMode(params object[] args)
    {
        // args: btnOnce, btnLoop, btnPing, currentMode
        var once = (Button)args[0]; var loop = (Button)args[1]; var ping = (Button)args[2];
        var mode = (string)args[3];
        once.Style = (Style)once.FindResource(mode.Equals("once", StringComparison.OrdinalIgnoreCase) ? "SegBtnOn" : "SegBtn");
        loop.Style = (Style)loop.FindResource(mode.Equals("loop", StringComparison.OrdinalIgnoreCase) || mode.Length == 0 ? "SegBtnOn" : "SegBtn");
        ping.Style = (Style)ping.FindResource(mode.Equals("pingpong", StringComparison.OrdinalIgnoreCase) ? "SegBtnOn" : "SegBtn");
    }

    private static string EffectDisplayName(string mode) => mode switch
    {
        "noise" => "Ruído", "geometry" => "Geometria", "particles" => "Partículas",
        "feedback" => "Feedback", "precolombian" => "Pré-colombiano", "rotoscope" => "Rotoscopia",
        "signals" => "Sinais", "acid" => "Ácido", "pointcloud" => "Nuvem de pontos", _ => mode
    };

    private void RefreshGenerativePanel()
    {
        var g = _generative;
        if (g == null) { GenStateText.Text = "--"; return; }
        // Os sliders de parametros valem para o generativo E para os shaders
        // da biblioteca (u_time/u_scale/u_symmetry/u_color/u_detail chegam ao
        // passe do shader) — a faixa aparece se QUALQUER um dos dois estiver
        // ativo; desligados os dois, ela encolhe e devolve espaco ao canvas.
        var shaderOn = _shader?.Enabled == true;
        if (GenParamsBox != null)
            GenParamsBox.Visibility = (g.Enabled || shaderOn) ? Visibility.Visible : Visibility.Collapsed;
        var s = g.Settings;
        var description = Generative.LayerEffectCatalog.Effects.FirstOrDefault(e => e.Mode == g.Mode)?.Description;
        GenModeDescription.Text = g.Enabled
            ? $"{EffectDisplayName(g.Mode)} · {description ?? "Efeito generativo"}"
            : "Selecione um efeito para ativá-lo.";
        GenStateText.Text = g.Enabled ? $"{g.Mode} · {(g.ActiveCompiled ? "ok" : "...")}" : "off";
        if (!_genModesBuilt)
        {
            _genModesBuilt = true;
            _genModeButtons.Clear();
            // Chips aparecem em DOIS lugares: strip EFEITOS VISUAIS (com os
            // parâmetros) e o card // GENERATIVE MODE do inspector — os dois
            // conjuntos compartilham _genModeButtons para o highlight de modo.
            var panels = new List<WrapPanel>();
            if (GenModePanel != null) panels.Add(GenModePanel);
            if (InspectorGenPanel != null) panels.Add(InspectorGenPanel);
            foreach (var panel in panels)
            {
                panel.Children.Clear();
                foreach (var mode in GenerativeModule.Modes)
                {
                    var m = mode;
                    var btn = new Button
                    {
                        Content = new TextBlock { Text = EffectDisplayName(mode), FontSize = 13, FontWeight = FontWeights.SemiBold },
                        Style = (Style)FindResource("SegBtn"),
                        Margin = new Thickness(0, 0, 3, 3),
                        Tag = m,
                        ToolTip = $"{mode} — FX global (frame inteiro). Para uma layer só, use LAYER SHADER."
                    };
                    btn.Click += GenModeBtn_Click;
                    panel.Children.Add(btn);
                    _genModeButtons.Add(btn);
                }
            }
        }
        foreach (var b in _genModeButtons)
        {
            var on = g.Enabled && string.Equals((string)b.Tag!, g.Mode, StringComparison.OrdinalIgnoreCase);
            b.Style = (Style)FindResource(on ? "SegBtnOn" : "SegBtn");
        }
        _uiSync = true;
        GenSpeedSlider.Value = Math.Clamp(s.Speed, 0.05, 4);
        GenScaleSlider.Value = Math.Clamp(s.Scale, 0.1, 4);
        GenTrailSlider.Value = Math.Clamp(s.Trail, 0.8, 0.985);
        GenSeedSlider.Value = Math.Clamp(s.Seed, 0, 999);
        GenAlphaSlider.Value = Math.Clamp(s.Alpha, 0, 1);
        GenDetailSlider.Value = Math.Clamp(s.Detail <= 0 ? 1.0 : s.Detail, 0.1, 4);
        GenColorSlider.Value = Math.Clamp((s.Detail == 0 && s.Color == 0 && s.React == 0 && s.Symmetry == 0) ? 0.5 : s.Color, 0, 1);
        GenReactSlider.Value = Math.Clamp((s.Detail == 0 && s.Color == 0 && s.React == 0 && s.Symmetry == 0) ? 1.0 : s.React, 0, 2);
        GenSymmetrySlider.Value = Math.Clamp(s.Symmetry <= 0 ? 1 : s.Symmetry, 1, 8);
        // Rastro so' existe no modo feedback (buffer u_prev); nos demais
        // modos e nos shaders da biblioteca o fader nao teria efeito.
        GenTrailSlider.IsEnabled = g.Enabled
            && string.Equals(g.Mode, "feedback", StringComparison.OrdinalIgnoreCase);
        GenSpeedVal.Text = $"{s.Speed:F2}";
        GenScaleVal.Text = $"{s.Scale:F2}";
        GenTrailVal.Text = $"{s.Trail:F2}";
        GenSeedVal.Text = s.Seed.ToString();
        GenAlphaVal.Text = $"{s.Alpha:F2}";
        GenDetailVal.Text = $"{GenDetailSlider.Value:F2}";
        GenColorVal.Text = $"{GenColorSlider.Value:F2}";
        GenReactVal.Text = $"{GenReactSlider.Value:F2}";
        GenSymVal.Text = $"{(int)Math.Round(GenSymmetrySlider.Value)}";
        _uiSync = false;
    }

    private void RefreshCinemaPanel()
    {
        var c = _cinema;
        if (c == null) return;
        var cues = c.Settings.Cues;
        var setName = string.IsNullOrWhiteSpace(c.Settings.ActiveSetlist) ? "live" : c.Settings.ActiveSetlist;
        var mtc = c.LastMtcSeconds >= 0 ? $" @{c.LastMtcSeconds:F1}s" : "";
        var ltc = c.LastLtcSeconds >= 0 ? $" LTC {c.LastLtcText}" : "";
        var sync = (c.Settings.ClockSync ? " CLK" : "") + (c.Settings.MtcSync ? $" MTC{mtc}" : "")
            + (c.Settings.LtcSync ? $" LTC{ltc}" : "");
        CinemaInfoText.Text = cues.Count == 0
            ? $"sem cues{sync}"
            : $"{cues.Count} cues | {setName} | {c.Settings.Speed:0.##}x{sync}";
        if (CinemaSetlistText != null)
        {
            if (c.Settings.Setlists.Count > 0)
            {
                var active = c.Settings.ActiveSetlist ?? "";
                var activeEntry = c.Settings.Setlists.FirstOrDefault(s => string.Equals(s.Name, active, StringComparison.OrdinalIgnoreCase));
                var detail = activeEntry != null ? $" '{activeEntry.Name}' ({activeEntry.Cues.Count} cues)" : "";
                CinemaSetlistText.Text = $"{c.Settings.Setlists.Count} setlists{detail}{(c.Settings.AutoNext ? " AUTO" : "")}";
            }
            else CinemaSetlistText.Text = "";
        }
        if (CinemaSetlistCombo != null)
        {
            _uiSync = true;
            var names = c.Settings.Setlists.Select(s => s.Name).ToList();
            var existing = CinemaSetlistCombo.Items.Cast<object>().Select(x => x?.ToString() ?? "").ToList();
            if (!names.SequenceEqual(existing))
            {
                CinemaSetlistCombo.Items.Clear();
                foreach (var n in names) CinemaSetlistCombo.Items.Add(n);
            }
            var active = c.Settings.ActiveSetlist ?? "";
            CinemaSetlistCombo.SelectedItem = names.FirstOrDefault(n => string.Equals(n, active, StringComparison.OrdinalIgnoreCase));
            _uiSync = false;
        }
        if (CinemaSetlistNameBox != null && !CinemaSetlistNameBox.IsKeyboardFocusWithin
            && !string.IsNullOrWhiteSpace(c.Settings.ActiveSetlist))
            CinemaSetlistNameBox.Text = c.Settings.ActiveSetlist;
        var next = c.NextCue();
        CinemaNextText.Text = next != null
            ? $"{next.Action}:{next.Target} @{CinemaModule.FireTime(next):F1}s"
            : "—";
        CinemaPosText.Text = $"{c.Position:F1} / {c.Duration:F1}s";
        var pct = c.Duration > 0 ? Math.Clamp(c.Position / c.Duration, 0, 1) : 0;
        var trackW = (CinemaFill.Parent as FrameworkElement)?.ActualWidth ?? 0;
        CinemaFill.Width = Math.Max(0, trackW * pct);
        if (CinemaSpeedSlider != null)
        {
            _uiSync = true;
            CinemaSpeedSlider.Value = Math.Clamp(c.Settings.Speed <= 0 ? 1.0 : c.Settings.Speed, 0.25, 4);
            if (CinemaSpeedText != null) CinemaSpeedText.Text = $"{(c.Settings.Speed <= 0 ? 1.0 : c.Settings.Speed):0.##}x";
            _uiSync = false;
        }
        var playing = c.Playing;
        CinemaPlayGlyph.Text = playing ? "❚❚" : "▶";
        CinemaPlayBtn.ToolTip = playing ? "Pause [C]" : "Play [C]";
        var on = (Style)FindResource("SegBtnOn");
        var off = (Style)FindResource("SegBtn");
        CueActSceneBtn.Style = _cueAction == "scene.switch" ? on : off;
        CueActLayerBtn.Style = _cueAction == "layer.opacity" ? on : off;
        CueActGenBtn.Style = _cueAction == "generative.mode" ? on : off;
        SyncSelectedCueEditor();
        RefreshCinemaTimeline();
    }

    private void SyncSelectedCueEditor()
    {
        if (_cinema == null) return;
        var cue = _cinemaSelectedCueId == null ? null : _cinema.FindCue(_cinemaSelectedCueId);
        if (cue == null) return;
        if (CueTimeBox != null && !CueTimeBox.IsKeyboardFocusWithin)
            CueTimeBox.Text = cue.Time.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        if (CueTargetBox != null && !CueTargetBox.IsKeyboardFocusWithin)
            CueTargetBox.Text = cue.Target ?? "";
        if (CueValueBox != null && !CueValueBox.IsKeyboardFocusWithin)
            CueValueBox.Text = cue.Value?.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) ?? "";
    }

    // Visual cue editor: markers on a 0..Duration strip. Drag retimes a cue
    // live (resort+dirty on drop), click on empty track seeks the playhead,
    // right-click on a marker deletes it. Rebuilt each UI tick (~8 Hz) —
    // cheap at cue-list sizes and keeps the playhead line honest.
    private void RefreshCinemaTimeline()
    {
        var canvas = CinemaTimeline;
        var c = _cinema;
        if (canvas == null || c == null) return;
        canvas.Children.Clear();
        _cinemaCueRects.Clear();
        var w = canvas.ActualWidth;
        var h = canvas.ActualHeight;
        if (w <= 0 || h <= 0) return;
        var duration = c.Duration;

        double TimeToX(double t) => duration > 0 ? Math.Clamp(t / duration, 0, 1) * w : 0;

        foreach (var cue in c.Settings.Cues)
        {
            var x = TimeToX(cue.Time);
            var key = cue.Action switch
            {
                "scene.switch" => "Acc",
                "layer.opacity" => "Green",
                "generative.mode" => "Muted",
                _ => "Faint"
            };
            var brush = (Brush)(TryFindResource(key) as Brush ?? Brushes.DimGray);
            var selected = cue.Id == _cinemaSelectedCueId;
            var marker = new Border
            {
                Width = selected ? 7 : 5,
                Height = h - 4,
                Background = brush,
                Opacity = selected ? 1.0 : 0.85,
                ToolTip = $"{cue.Action}:{cue.Target} @{cue.Time:F1}s"
            };
            Canvas.SetLeft(marker, x - marker.Width / 2);
            Canvas.SetTop(marker, 2);
            canvas.Children.Add(marker);
            _cinemaCueRects.Add((cue.Id, x - 4, x + 4));
        }

        if (duration > 0)
        {
            var playhead = new Border
            {
                Width = 1,
                Height = h,
                Background = (Brush)(TryFindResource("White") as Brush ?? Brushes.White)
            };
            Canvas.SetLeft(playhead, TimeToX(c.Position) - 0.5);
            canvas.Children.Add(playhead);
        }
    }

    private double CinemaTimelineTime(System.Windows.Input.MouseEventArgs e)
    {
        var canvas = CinemaTimeline;
        var c = _cinema;
        if (canvas == null || c == null) return 0;
        var w = canvas.ActualWidth;
        if (w <= 0 || c.Duration <= 0) return 0;
        var x = e.GetPosition(canvas).X;
        return Math.Clamp(x / w, 0, 1) * c.Duration;
    }

    private void CinemaTimeline_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_cinema == null) return;
        var pos = e.GetPosition(CinemaTimeline);
        var hit = _cinemaCueRects.FirstOrDefault(r => pos.X >= r.X0 && pos.X <= r.X1);
        if (hit.Id != null)
        {
            _cinemaDragCueId = hit.Id;
            _cinemaSelectedCueId = hit.Id;
            CinemaTimeline.CaptureMouse();
            e.Handled = true;
            return;
        }
        if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
        {
            var t = CinemaTimelineTime(e);
            if (System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift))
            {
                var target = CueTargetBox?.Text?.Trim() ?? "";
                double? value = null;
                if (_cueAction == "layer.opacity"
                    && double.TryParse(CueValueBox?.Text,
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var v))
                    value = Math.Clamp(v, 0, 1);
                var cue = _cinema.AddCue(t, _cueAction,
                    string.IsNullOrEmpty(target) ? "0" : target, value);
                _cinemaSelectedCueId = cue.Id;
                StatusText.Text = $"Status: cue {_cueAction}:{cue.Target} @{cue.Time:F1}s";
            }
            else
            {
                _cinema.Seek(t);
            }
            RefreshCinemaPanel();
            e.Handled = true;
        }
    }

    private void CinemaTimeline_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_cinemaDragCueId == null || _cinema == null || e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) return;
        var cue = _cinema.FindCue(_cinemaDragCueId);
        if (cue == null) { _cinemaDragCueId = null; return; }
        cue.Time = Math.Max(0, CinemaTimelineTime(e));
        RefreshCinemaTimeline();
    }

    private void CinemaTimeline_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_cinemaDragCueId == null) return;
        _cinemaDragCueId = null;
        CinemaTimeline.ReleaseMouseCapture();
        _cinema?.ResortCues();
        RefreshCinemaPanel();
    }

    private void CinemaTimeline_MouseRightDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_cinema == null) return;
        var pos = e.GetPosition(CinemaTimeline);
        var hit = _cinemaCueRects.FirstOrDefault(r => pos.X >= r.X0 && pos.X <= r.X1);
        if (hit.Id == null) return;
        if (_cinema.RemoveCue(hit.Id))
        {
            if (_cinemaSelectedCueId == hit.Id) _cinemaSelectedCueId = null;
            StatusText.Text = "Status: cue removido";
            RefreshCinemaPanel();
        }
        e.Handled = true;
    }

    private void RefreshAudioPanel()
    {
        var a = _audio;
        if (a == null || !a.Active)
        {
            AudioLed.Fill = (Brush)FindResource("Faint");
            return;
        }
        AudioLed.Fill = (Brush)FindResource(a.Enabled ? "Green" : "Acc");
        SetBand(BandLowFill, BandLowVal, a.LowBand);
        SetBand(BandMidFill, BandMidVal, a.MidBand);
        SetBand(BandHighFill, BandHighVal, a.HighBand);
        AudioBpmText.Text = a.Bpm > 0 ? a.Bpm.ToString("F1") : "-";
        AudioOnsetText.Text = a.OnsetCount.ToString();
        AudioRmsText.Text = a.Rms.ToString("F2");
    }

    private void SetBand(Border fill, TextBlock val, float v)
    {
        var level = Math.Clamp(v * 1.6f, 0f, 1f);
        var w = (fill.Parent as FrameworkElement)?.ActualWidth ?? 0;
        fill.Width = Math.Max(0, w * level);
        val.Text = $"{v * 100:F0}";
    }

    private void RefreshTopReadouts()
    {
        var c = _cinema;
        if (c != null)
        {
            TcText.Text = FmtTc(c.Position);
            var pct = c.Duration > 0 ? Math.Clamp(c.Position / c.Duration * 100, 0, 100) : 0;
            TcPosText.Text = $"{pct:F1}%";
            BpmText.Text = c.Settings.Bpm > 0 ? c.Settings.Bpm.ToString("F1") : "--";
        }
        VpHudText.Text = $"OUT·AUX1  {_lastFpsLog:F0}FPS";
        VpResText.Text = $"{_project?.Current.Settings.OutputWidth ?? 0}x{_project?.Current.Settings.OutputHeight ?? 0}";

        var wall = _output?.WallActive == true || _project?.Current.Wall.Enabled == true;
        WallLed.Background = (Brush)FindResource(wall ? "Green" : "Faint");
        OutInfoText.Text = wall
            ? $"OUT → wall {_output!.WallCells.Count} cells"
            : _output?.IsFullscreen == true
                ? $"OUT → {_output.CurrentScreen} fullscreen"
                : $"OUT → {_output?.CurrentScreen ?? "preview"}";

        LedGl.Fill = (Brush)FindResource(_render?.Health == ModuleHealth.Healthy ? "Green" : "Red");
        LedProj.Fill = (Brush)FindResource(_output?.Health == ModuleHealth.Healthy ? "Green" : "Red");
        LedWall.Fill = WallLed.Background;
        var anyBad = _modules?.Modules.Any(m => m.Health != ModuleHealth.Healthy) == true;
        LedMid.Fill = (Brush)FindResource(anyBad ? "Amber" : "Green");
        StatusLed.Fill = LedMid.Fill;
    }

    private static string FmtTc(double seconds)
    {
        if (seconds < 0 || double.IsNaN(seconds) || double.IsInfinity(seconds)) seconds = 0;
        var t = TimeSpan.FromSeconds(seconds);
        var frames = (int)Math.Round((seconds - t.TotalSeconds) * 25.0);
        if (frames >= 25) { t = t.Add(TimeSpan.FromSeconds(1)); frames -= 25; }
        return $"{(int)t.TotalHours:D2}:{t.Minutes:D2}:{t.Seconds:D2}:{frames:D2}";
    }

}

public partial class MainWindow
{
    // Drag&drop estilo Sonomika/Arena: arquivos do Explorer caem direto na
    // grade de pads e viram layers na cena (mesmo caminho do picker).
    private void PadsDragOver(object sender, System.Windows.DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop) ? System.Windows.DragDropEffects.Copy : System.Windows.DragDropEffects.None;
        e.Handled = true;
    }

    private void PadsDrop(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetData(System.Windows.DataFormats.FileDrop) is not string[] files) return;
        var media = files.Where(Vj_S0le_0.Scenes.SceneModule.IsMediaFile).ToArray();
        if (media.Length == 0)
        {
            StatusText.Text = "Status: arraste apenas arquivos de mídia (vídeo/imagem)";
            return;
        }
        var added = AddVideoFilesToScene(media);
        StatusText.Text = added > 0
            ? $"Status: {added} clipe(s) adicionados aos pads"
            : "Status: arquivo(s) já estavam na cena";
        e.Handled = true;
    }
}
