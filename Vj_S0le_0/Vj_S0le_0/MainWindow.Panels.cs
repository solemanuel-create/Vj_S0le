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
/// (surface/slice/screen), RefreshLayers/LayerMatrix/LayerChips. Os pads de
/// layers, transporte/generativo/cinema/audio e drag&drop foram extraidos
/// para MainWindow.LayerPads.cs e MainWindow.PlaybackPanels.cs (partial
/// class). _xyPadDragging permaneceu aqui.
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

    private string _activeMediaStatusSignature = "";

    /// <summary>Refreshes error badges only when the active scene source state changes.</summary>
    private void RefreshActiveMediaStatusIfChanged()
    {
        if (_scenes == null) return;
        var signature = string.Join("|", _scenes.EditingLayers.Select(layer =>
            $"{layer.Data?.Id}:{(int)layer.Source.State}:{layer.Source.LastError}"));
        if (signature == _activeMediaStatusSignature) return;
        _activeMediaStatusSignature = signature;
        _layerSig = "";
        _matrixSig = "";
        RefreshLayers();
        RefreshLayerMatrix();
    }
    private void RefreshLayerMatrix()
    {
        if (_scenes == null || _project == null) return;
        var scenes = _project.Current.Scenes;
        var maxLayers = scenes.Count == 0 ? 0 : scenes.Max(scene => scene.Layers.Count);
        var activeMediaStates = string.Join("|", _scenes.EditingLayers.Select(layer => $"{layer.Data?.Id}:{(int)layer.Source.State}:{layer.Source.LastError}"));
        var sig = $"{_scenes.ActiveSceneIndex}|{_scenes.EditingSceneIndex}|{_selectedLayerIndex}|{scenes.Count}|{maxLayers}|{activeMediaStates}|" +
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
                var activeResolvedIndex = sceneIndex == activeIdx && activeRawToResolved != null &&
                    layerIndex < activeRawToResolved.Length ? activeRawToResolved[layerIndex] : -1;
                var activeSource = activeResolvedIndex >= 0 && activeResolvedIndex < _scenes.EditingLayers.Count
                    ? _scenes.EditingLayers[activeResolvedIndex].Source : null;
                var mediaErrorLabel = activeSource?.State switch
                {
                    MediaSourceState.Missing => "MÍDIA AUSENTE",
                    MediaSourceState.Faulted => "FALHA AO ABRIR",
                    _ => ""
                };
                var cellContent = new StackPanel { Orientation = Orientation.Vertical, IsHitTestVisible = false };
                cellContent.Children.Add(new TextBlock
                {
                    Text = exists ? (mediaErrorLabel.Length > 0 ? "⚠ " + clipName : clipName) : "—",
                    Style = (Style)FindResource("Mono"),
                    Foreground = mediaErrorLabel.Length > 0 ? (Brush)FindResource("Red") : (Brush)FindResource("Text"),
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
                        ? $"{sceneName} · Layer {layerIndex + 1:D2}: {clipName} — clique coloca a cena em audição e seleciona a layer" + (mediaErrorLabel.Length > 0 ? $"{Environment.NewLine}{mediaErrorLabel}: {activeSource?.LastError}" : "")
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
            + $":{(int)l.Source.State}:{l.Source.LastError}"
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
            if (layer.Source.State is MediaSourceState.Missing or MediaSourceState.Faulted)
            {
                var failureLabel = layer.Source.State == MediaSourceState.Missing ? "MÍDIA AUSENTE" : "FALHA AO ABRIR";
                namePanel.Children.Add(new TextBlock
                {
                    Text = "⚠",
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = (Brush)FindResource("Red"),
                    Margin = new Thickness(4, 0, 0, 0),
                    VerticalAlignment = System.Windows.VerticalAlignment.Center,
                    ToolTip = $"{failureLabel}: {layer.Source.LastError ?? uri}"
                });
            }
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

}
