using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Color = System.Windows.Media.Color;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using System.Windows.Media;
using Vj_S0le_0.Generative;
using Vj_S0le_0.Mapping;
using Vj_S0le_0.Project;
using Vj_S0le_0.Scenes;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 13 — MATRIX (clique na celula = audicao, clique no cabecalho de
/// coluna = TAKE) + inspector de mapping (contexto, slice source, shader/fit
/// de layer, sliders). Extraido de MainWindow.xaml.cs sem mudanca de logica
/// (partial class). _sliceSourceSig migrou junto.
/// </summary>
public partial class MainWindow
{
    private sealed class MatrixCellSelection
    {
        public int SceneIndex { get; init; }
        public int LayerIndex { get; init; }
    }

    private void MatrixCell_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: MatrixCellSelection selection } || _scenes == null) return;
        // Matrix click auditions the scene (preview + edit target); TAKE is
        // the separate gesture that activates it on the program.
        _scenes.SetEditingScene(selection.SceneIndex);
        // Matrix LayerIndex is a RAW SceneData.Layers slot; convert to the
        // resolved index via LayerData.Id (filtered layers shift positions).
        var rawLayer = _project?.Current.Scenes.ElementAtOrDefault(selection.SceneIndex)
            ?.Layers.ElementAtOrDefault(selection.LayerIndex);
        SelectLayerByDataId(rawLayer?.Id);
        _sceneSig = "";
        _layerSig = "";
        _matrixSig = "";
        _deckFaderSig = "";
        StatusText.Text = $"Status: cena {selection.SceneIndex + 1:D2} em audição — TAKE ativa";
        RefreshConsoleUi();
    }

    /// <summary>
    /// I2 — column trigger: clicking a matrix column header fires the whole
    /// "look" (all layers of that scene) straight to the program, same TAKE
    /// path as the number keys. Cell clicks still audition; scene list/deck
    /// keep audition semantics.
    /// </summary>
    private void MatrixColumnHeader_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: int idx } || _scenes == null) return;
        if (!_scenes.SwitchTo(idx)) return;
        _sceneSig = "";
        _layerSig = "";
        _matrixSig = "";
        _deckFaderSig = "";
        var scenes = _project?.Current.Scenes;
        var name = scenes != null && idx >= 0 && idx < scenes.Count ? scenes[idx].Name : $"#{idx + 1}";
        StatusText.Text = $"Status: TAKE — '{name}' agora no programa";
        RefreshConsoleUi();
    }

    private string _mappingContextSig = "";

    private void RefreshMappingContext()
    {
        if (_project == null || _scenes == null) return;
        var scenes = _project.Current.Scenes;
        var sceneIndex = _scenes.EditingSceneIndex;
        var scene = sceneIndex >= 0 && sceneIndex < scenes.Count ? scenes[sceneIndex] : null;
        if (scene == null)
        {
            _mappingContextSig = "";
            MappingSelectionText.Text = "Layer -- · Surface -- · Slice --";
            SurfaceSelectionPanel.Children.Clear();
            ScreenSelectionPanel.Children.Clear();
            SliceSelectionPanel.Children.Clear();
            if (LayerOpacitySlider != null) LayerOpacitySlider.IsEnabled = false;
            if (LayerOpacityText != null) LayerOpacityText.Text = "--";
            if (LayerRectXSlider != null) LayerRectXSlider.IsEnabled = false;
            if (LayerRectYSlider != null) LayerRectYSlider.IsEnabled = false;
            if (LayerRectWSlider != null) LayerRectWSlider.IsEnabled = false;
            if (LayerRectHSlider != null) LayerRectHSlider.IsEnabled = false;
            if (LayerRectText != null) LayerRectText.Text = "--";
            RefreshMappingRoute();
            return;
        }

        var resolvedLayers = _scenes.EditingLayers;
        if (resolvedLayers.Count == 0) _selectedLayerIndex = 0;
        else _selectedLayerIndex = Math.Clamp(_selectedLayerIndex, 0, resolvedLayers.Count - 1);
        var selectedLayer = resolvedLayers.ElementAtOrDefault(_selectedLayerIndex);
        RestorePersistedMappingRoute(selectedLayer?.Data);

        var layerName = selectedLayer?.Data?.Name ?? "--";
        var surfaceName = _mapping?.Surfaces.ElementAtOrDefault(_mapping.SelectedIndex)?.Name ?? "--";
        var sliceName = _advancedOutput?.SelectedSlice?.Name ?? "--";
        var noSurfaces = _mapping == null || _mapping.Surfaces.Count == 0;
        // Os três seletores (buttons) só mudam com a lista/seleção — o timer
        // chamava Clear()+new Button() a cada 500 ms sem necessidade. O
        // resto (texto/rota/inspector) segue sempre sincronizado.
        var ao = _advancedOutput;
        var surfaceSig = _mapping == null
            ? "-"
            : string.Join(",", _mapping.Surfaces.Select(s => s.Id + ":" + s.Name)) + "#" + _mapping.SelectedIndex;
        var screenSig = ao == null
            ? "-"
            : string.Join(",", ao.Settings.Screens.Select(s => s.Name + ":" + s.Width + "x" + s.Height + ":" + s.Slices.Count)) + "#" + ao.SelectedScreenIndex;
        var sliceSig = ao?.SelectedScreen?.Slices == null
            ? "-"
            : string.Join(",", ao.SelectedScreen.Slices.Select(s => s.Id + ":" + s.Name)) + "#" + ao.SelectedSliceIndex;
        var sig = $"{sceneIndex}|{_selectedLayerIndex}|{selectedLayer?.Data?.Id}|{layerName}|{surfaceName}|{sliceName}|{noSurfaces}|{surfaceSig}|{screenSig}|{sliceSig}";
        if (sig == _mappingContextSig)
        {
            RefreshMappingRoute();
            RefreshMappingInspector();
            return;
        }
        _mappingContextSig = sig;

        SurfaceSelectionPanel.Children.Clear();
        if (_mapping != null && _mapping.Surfaces.Count > 0)
        {
            for (var index = 0; index < _mapping.Surfaces.Count; index++)
            {
                var surface = _mapping.Surfaces[index];
                var button = new Button
                {
                    Content = (index + 1).ToString("D2"),
                    Width = 34,
                    Height = 20,
                    Padding = new Thickness(0),
                    Margin = new Thickness(1),
                    Tag = index,
                    ToolTip = surface.Name,
                    Style = (Style)FindResource(index == _mapping.SelectedIndex ? "SegBtnOn" : "SegBtn")
                };
                button.Click += SurfaceSelectionBtn_Click;
                SurfaceSelectionPanel.Children.Add(button);
            }
        }
        else
        {
            SurfaceSelectionPanel.Children.Add(new TextBlock
            {
                Text = "sem surfaces",
                Style = (Style)FindResource("Mono"),
                FontSize = 12,
                Foreground = (Brush)FindResource("Faint")
            });
        }

        ScreenSelectionPanel.Children.Clear();
        var screens = _advancedOutput?.Settings.Screens;
        if (screens is { Count: > 0 })
        {
            for (var index = 0; index < screens.Count; index++)
            {
                var button = new Button
                {
                    Content = (index + 1).ToString("D2"),
                    Width = 34,
                    Height = 20,
                    Padding = new Thickness(0),
                    Margin = new Thickness(1),
                    Tag = index,
                    ToolTip = $"{screens[index].Name} · {screens[index].Width}×{screens[index].Height} · {screens[index].Slices.Count} slice(s)",
                    Style = (Style)FindResource(index == _advancedOutput!.SelectedScreenIndex ? "SegBtnOn" : "SegBtn")
                };
                button.Click += ScreenSelectionBtn_Click;
                ScreenSelectionPanel.Children.Add(button);
            }
        }
        else
        {
            ScreenSelectionPanel.Children.Add(new TextBlock
            {
                Text = "sem telas",
                Style = (Style)FindResource("Mono"),
                FontSize = 12,
                Foreground = (Brush)FindResource("Faint")
            });
        }

        SliceSelectionPanel.Children.Clear();
        var slices = _advancedOutput?.SelectedScreen?.Slices;
        if (slices is { Count: > 0 })
        {
            for (var index = 0; index < slices.Count; index++)
            {
                var button = new Button
                {
                    Content = (index + 1).ToString("D2"),
                    Width = 34,
                    Height = 20,
                    Padding = new Thickness(0),
                    Margin = new Thickness(1),
                    Tag = index,
                    ToolTip = slices[index].Name,
                    Style = (Style)FindResource(index == _advancedOutput!.SelectedSliceIndex ? "SegBtnOn" : "SegBtn")
                };
                button.Click += SliceSelectionBtn_Click;
                SliceSelectionPanel.Children.Add(button);
            }
        }
        else
        {
            SliceSelectionPanel.Children.Add(new TextBlock
            {
                Text = "sem slices",
                Style = (Style)FindResource("Mono"),
                FontSize = 12,
                Foreground = (Brush)FindResource("Faint")
            });
        }

        MappingSelectionText.Text = $"L{_selectedLayerIndex + 1:D2} {layerName} · {surfaceName} · {sliceName}" +
            (noSurfaces ? "  ·  sem surfaces — M para mapear" : "");
        RefreshMappingRoute();
        RefreshMappingInspector();
    }

    private string _sliceSourceSig = "";

    /// <summary>
    /// Fills the SLICE SOURCE combo: PROGRAM (scene feed through the UV
    /// lookup) plus one entry per mapping surface (independent media source).
    /// Rebuilt only when the surface list or selected slice changes — this
    /// runs inside RefreshMappingInspector which fires on every slider tick.
    /// </summary>
    private void PopulateSliceSourceCombo(AdvancedSliceData? slice)
    {
        var surfaces = _mapping?.Surfaces ?? (IReadOnlyList<SurfaceData>)Array.Empty<SurfaceData>();
        var sig = string.Join("|", surfaces.Select(s => s.Id + ":" + s.Name)) +
                  "##" + (slice?.Id ?? "-") + "##" + (_advancedOutput?.SelectedSliceIndex.ToString() ?? "-");
        if (sig == _sliceSourceSig) return;
        _sliceSourceSig = sig;

        SliceSourceCombo.Items.Clear();
        SliceSourceCombo.Items.Add(new ComboBoxItem { Content = "PROGRAM — feed da cena", Tag = "program" });
        foreach (var surface in surfaces)
            SliceSourceCombo.Items.Add(new ComboBoxItem { Content = $"SURFACE — {surface.Name}", Tag = surface.Id });

        var selected = 0;
        if (AdvancedOutputModule.SliceUsesIndependentSource(slice) &&
            !string.IsNullOrEmpty(slice?.SourceSurfaceId))
        {
            for (var i = 0; i < surfaces.Count; i++)
            {
                if (surfaces[i].Id != slice!.SourceSurfaceId) continue;
                selected = i + 1;
                break;
            }
        }
        SliceSourceCombo.SelectedIndex = selected;
    }

    private void SliceSourceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_uiSync || _advancedOutput?.SelectedSlice is not { } slice) return;
        if (SliceSourceCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        _advancedOutput.SetSliceSource(slice,
            tag == "program" ? "program" : "surface",
            tag == "program" ? null : tag);
        RefreshMappingContext();
        if (AdvancedOutputOverlay.Visibility == Visibility.Visible) RefreshAdvancedOutputOverlay();
    }

    private void RefreshMappingInspector()
    {
        var surface = _mapping?.Surfaces.ElementAtOrDefault(_mapping.SelectedIndex);
        var slice = _advancedOutput?.SelectedSlice;
        var hasSurface = surface != null;
        var hasSlice = slice != null;

        // When the UV remap feed is the scene program, surface feeds are
        // bypassed entirely — disable their controls instead of letting the
        // user drag dead sliders.
        var remapFeedActive = _advancedOutput is { Enabled: true, UseUvRemap: true, HasRenderableSlices: true }
            && _mapping != null && (_scenes?.Layers.Count ?? 0) > 0;
        var surfaceEffective = hasSurface && !remapFeedActive;

        var layerData = _scenes?.EditingLayers.ElementAtOrDefault(_selectedLayerIndex)?.Data;
        var hasLayer = layerData != null;

        if (LayerShaderCombo.Items.Count == 0)
        {
            LayerShaderCombo.Items.Add(new ComboBoxItem { Content = "Mídia (sem shader)", Tag = "" });
            foreach (var m in GenerativeModule.Modes)
                LayerShaderCombo.Items.Add(new ComboBoxItem
                {
                    Content = GenerativeModule.ModeRequiresFeedback(m) ? $"gen: {m} (só global)" : $"gen: {m}",
                    Tag = m,
                    IsEnabled = !GenerativeModule.ModeRequiresFeedback(m)
                });
        }
        if (LayerFitCombo.Items.Count == 0)
        {
            LayerFitCombo.Items.Add(new ComboBoxItem { Content = "auto — global legado", Tag = "" });
            LayerFitCombo.Items.Add(new ComboBoxItem { Content = "mostrar inteiro — barras", Tag = "fit" });
            LayerFitCombo.Items.Add(new ComboBoxItem { Content = "preencher — corta bordas", Tag = "cover" });
            LayerFitCombo.Items.Add(new ComboBoxItem { Content = "esticar — distorce", Tag = "stretch" });
            LayerFitCombo.Items.Add(new ComboBoxItem { Content = "nativo — pixels da fonte", Tag = "native" });
        }

        _uiSync = true;
        try
        {
            LayerOpacitySlider.IsEnabled = hasLayer;
            LayerOpacitySlider.Value = layerData?.Opacity ?? 1.0;
            LayerOpacityText.Text = hasLayer ? $"{layerData!.Opacity:0%}" : "--";

            LayerShaderCombo.IsEnabled = hasLayer;
            var shaderIndex = 0;
            if (!string.IsNullOrEmpty(layerData?.GenMode))
            {
                var normalized = GenerativeModule.NormalizeModeName(layerData!.GenMode);
                for (var i = 1; i < LayerShaderCombo.Items.Count; i++)
                {
                    if (string.Equals((LayerShaderCombo.Items[i] as ComboBoxItem)?.Tag as string,
                            normalized, StringComparison.Ordinal))
                    {
                        shaderIndex = i;
                        break;
                    }
                }
            }
            LayerShaderCombo.SelectedIndex = shaderIndex;
            LayerGenScaleSlider.IsEnabled = hasLayer && !string.IsNullOrWhiteSpace(layerData?.GenMode);
            LayerGenScaleSlider.Value = Math.Clamp(layerData?.GenScale ?? 1.0, 0.1, 4.0);
            LayerGenScaleText.Text = $"{LayerGenScaleSlider.Value:0.00}×";
            LayerGenOpacitySlider.IsEnabled = hasLayer && !string.IsNullOrWhiteSpace(layerData?.GenMode);
            LayerGenOpacitySlider.Value = Math.Clamp(layerData?.GenOpacity ?? 0.7, 0.0, 1.0);
            LayerGenOpacityText.Text = $"{LayerGenOpacitySlider.Value:0%}";

            LayerFitCombo.IsEnabled = hasLayer;
            var fitTag = LayerData.NormalizeFitMode(layerData?.FitMode) ?? "";
            for (var i = 0; i < LayerFitCombo.Items.Count; i++)
                if (string.Equals((LayerFitCombo.Items[i] as ComboBoxItem)?.Tag as string,
                        fitTag, StringComparison.Ordinal))
                {
                    LayerFitCombo.SelectedIndex = i;
                    break;
                }

            var rectEnabled = hasLayer;
            LayerRectXSlider.IsEnabled = rectEnabled;
            LayerRectYSlider.IsEnabled = rectEnabled;
            LayerRectWSlider.IsEnabled = rectEnabled;
            LayerRectHSlider.IsEnabled = rectEnabled;
            LayerScaleXSlider.IsEnabled = rectEnabled;
            LayerScaleYSlider.IsEnabled = rectEnabled;
            LayerRotationSlider.IsEnabled = rectEnabled;
            if (hasLayer)
            {
                LayerRectXSlider.Value = layerData!.RectX;
                LayerRectYSlider.Value = layerData.RectY;
                LayerRectWSlider.Value = layerData.RectW;
                LayerRectHSlider.Value = layerData.RectH;
                LayerScaleXSlider.Value = layerData.TransformScaleX;
                LayerScaleYSlider.Value = layerData.TransformScaleY;
                LayerRotationSlider.Value = layerData.TransformRotation;
                LayerRectText.Text = $"x{layerData.RectX:0%} y{layerData.RectY:0%} · {layerData.RectW:0%}×{layerData.RectH:0%} · S{layerData.TransformScaleX:0%}×{layerData.TransformScaleY:0%} · {layerData.TransformRotation:0}°";
                var source = _scenes?.EditingLayers.ElementAtOrDefault(_selectedLayerIndex)?.Source;
                var srcW = source?.Width ?? 0; var srcH = source?.Height ?? 0;
                var settings = _project?.Current.Settings;
                LayerResolutionText.Text = $"SRC {srcW}×{srcH} · OUT {settings?.OutputWidth ?? 0}×{settings?.OutputHeight ?? 0} · RENDER {_render?.RenderScale ?? 1:0.##}×";
            }
            else LayerRectText.Text = "--";
            PositionLayerXYDot();

            SurfaceOpacitySlider.IsEnabled = surfaceEffective;
            SurfaceVisibleBtn.IsEnabled = surfaceEffective;
            SurfaceMaskBtn.IsEnabled = surfaceEffective;
            SurfaceOpacitySlider.Value = surface?.Opacity ?? 0;
            SurfaceOpacityText.Text = hasSurface ? $"{surface!.Opacity:0%}" : "--";
            SurfaceVisibleBtn.Style = (Style)FindResource(hasSurface && surface!.Visible ? "SegBtnOn" : "SegBtn");
            SurfaceMaskBtn.Style = (Style)FindResource(hasSurface && !string.Equals(surface!.MaskMode, "none", StringComparison.OrdinalIgnoreCase)
                ? "SegBtnOn" : "SegBtn");

            SliceOpacitySlider.IsEnabled = hasSlice;
            SliceVisibleBtn.IsEnabled = hasSlice;
            SliceMaskBtn.IsEnabled = hasSlice;
            InputModeBtn.IsEnabled = hasSlice;
            OutputModeBtn.IsEnabled = hasSlice;
            GridColumnsSlider.IsEnabled = hasSlice;
            GridRowsSlider.IsEnabled = hasSlice;
            MeshSmoothBtn.IsEnabled = hasSlice;
            var maskOn = hasSlice && slice!.Mask?.Enabled == true && slice.Mask.Polygon is { Count: >= 3 };
            var maskCount = slice?.Mask?.Polygon?.Count ?? 0;
            MaskAddBtn.IsEnabled = maskOn;
            MaskDelBtn.IsEnabled = maskOn && maskCount > 3;
            MaskFeatherSlider.IsEnabled = hasSlice;
            MaskFeatherSlider.Value = slice?.Mask?.Feather ?? 0.02;
            MaskFeatherText.Text = hasSlice ? $"{slice!.Mask?.Feather ?? 0.02:0%}" : "--";
            SliceSourceCombo.IsEnabled = hasSlice;
            PopulateSliceSourceCombo(slice);
            SliceOpacitySlider.Value = slice?.Opacity ?? 0;
            SliceOpacityText.Text = hasSlice ? $"{slice!.Opacity:0%}" : "--";
            GridColumnsSlider.Value = slice?.OutputMesh?.Columns ?? 2;
            GridRowsSlider.Value = slice?.OutputMesh?.Rows ?? 2;
            GridMeshText.Text = hasSlice ? $"{slice!.OutputMesh?.Columns ?? 2} × {slice.OutputMesh?.Rows ?? 2}" : "-- × --";
            SliceVisibleBtn.Style = (Style)FindResource(hasSlice && slice!.Visible ? "SegBtnOn" : "SegBtn");
            SliceMaskBtn.Style = (Style)FindResource(hasSlice && slice!.Mask?.Enabled == true ? "SegBtnOn" : "SegBtn");
            InputModeBtn.Style = (Style)FindResource(hasSlice && _advancedOutput!.EditorMode == AdvancedOutputEditorMode.InputSelection
                ? "SegBtnOn" : "SegBtn");
            OutputModeBtn.Style = (Style)FindResource(hasSlice && _advancedOutput!.EditorMode == AdvancedOutputEditorMode.OutputTransformation
                ? "SegBtnOn" : "SegBtn");
            MeshSmoothBtn.Style = (Style)FindResource(hasSlice && slice!.OutputMesh?.Smooth == true
                ? "SegBtnOn" : "SegBtn");

            ScreenAddBtn.IsEnabled = _advancedOutput != null;
            ScreenDelBtn.IsEnabled = (_advancedOutput?.Settings.Screens.Count ?? 0) > 0;
            SliceAddBtn.IsEnabled = _advancedOutput != null;
            SliceDelBtn.IsEnabled = hasSlice;

            var cc = slice?.ColorCorrection;
            CcBrightnessSlider.IsEnabled = hasSlice;
            CcContrastSlider.IsEnabled = hasSlice;
            CcRedSlider.IsEnabled = hasSlice;
            CcGreenSlider.IsEnabled = hasSlice;
            CcBlueSlider.IsEnabled = hasSlice;
            CcBrightnessSlider.Value = cc?.Brightness ?? 1.0;
            CcContrastSlider.Value = cc?.Contrast ?? 1.0;
            CcRedSlider.Value = cc?.Red ?? 1.0;
            CcGreenSlider.Value = cc?.Green ?? 1.0;
            CcBlueSlider.Value = cc?.Blue ?? 1.0;
        }
        finally
        {
            _uiSync = false;
        }
    }

    private void LayerShaderCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_uiSync || _scenes == null || _project == null) return;
        var sl = _scenes.EditingLayers.ElementAtOrDefault(_selectedLayerIndex);
        if (sl == null) return;
        var mode = (LayerShaderCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        if (!_scenes.SetLayerGenMode(sl, string.IsNullOrEmpty(mode) ? null : mode)) return;
        _project.MarkDirty("layer-gen-mode");
        _layerSig = "";
        RefreshLayers();
        StatusText.Text = string.IsNullOrEmpty(mode)
            ? "Status: shader da layer removido — volta a exibir a mídia"
            : $"Status: layer com shader '{GenerativeModule.NormalizeModeName(mode)}'";
    }

    private void LayerGenScaleSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _scenes == null || _project == null) return;
        var layer = _scenes.EditingLayers.ElementAtOrDefault(_selectedLayerIndex);
        if (layer?.Data == null || string.IsNullOrWhiteSpace(layer.Data.GenMode)) return;
        if (!_scenes.SetLayerGenScale(layer, e.NewValue)) return;
        LayerGenScaleText.Text = $"{e.NewValue:0.00}×";
        _project.MarkDirty("layer-gen-scale");
    }

    private void LayerGenOpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _scenes == null || _project == null) return;
        var layer = _scenes.EditingLayers.ElementAtOrDefault(_selectedLayerIndex);
        if (layer?.Data == null || string.IsNullOrWhiteSpace(layer.Data.GenMode)) return;
        if (!_scenes.SetLayerGenOpacity(layer, e.NewValue)) return;
        LayerGenOpacityText.Text = $"{e.NewValue:0%}";
        _project.MarkDirty("layer-gen-opacity");
    }

    private void LayerTransformResetBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null || _project == null) return;
        var layer = _scenes.EditingLayers.ElementAtOrDefault(_selectedLayerIndex);
        if (layer == null) return;
        _uiSync = true;
        LayerRectXSlider.Value = 0; LayerRectYSlider.Value = 0; LayerRectWSlider.Value = 1; LayerRectHSlider.Value = 1;
        LayerScaleXSlider.Value = 1; LayerScaleYSlider.Value = 1; LayerRotationSlider.Value = 0;
        _uiSync = false;
        _scenes.SetLayerRect(layer, 0, 0, 1, 1);
        _scenes.SetLayerTransform(layer, 1, 1, 0);
        _project.MarkDirty("layer-transform-reset");
        RefreshLayerOverlays(); RefreshLayers();
    }

    private void LayerFitCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_uiSync || _scenes == null || _project == null) return;
        var sl = _scenes.EditingLayers.ElementAtOrDefault(_selectedLayerIndex);
        if (sl == null) return;
        var mode = (LayerFitCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        if (!_scenes.SetLayerFitMode(sl, string.IsNullOrEmpty(mode) ? null : mode)) return;
        _project.MarkDirty("layer-fit-mode");
        _layerSig = "";
        RefreshLayers();
        StatusText.Text = string.IsNullOrEmpty(mode)
            ? "Status: layer fit = auto (herda o modo global)"
            : $"Status: layer fit = {mode}";
    }

    private void MappingInspectorSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _project == null || sender is not Slider { Tag: string target }) return;
        if (target == "layer-opacity" && _scenes != null && _project != null)
        {
            var sl = _scenes.EditingLayers.ElementAtOrDefault(_selectedLayerIndex);
            if (sl != null && _scenes.SetLayerOpacity(sl, e.NewValue))
                _project.MarkDirty("layer-opacity");
        }
        else if (target is "layer-rect-x" or "layer-rect-y" or "layer-rect-w" or "layer-rect-h" && _scenes != null)
        {
            var sl = _scenes.EditingLayers.ElementAtOrDefault(_selectedLayerIndex);
            var layer = sl?.Data;
            if (sl != null && layer != null)
            {
                var x = target == "layer-rect-x" ? e.NewValue : layer.RectX;
                var y = target == "layer-rect-y" ? e.NewValue : layer.RectY;
                var w = target == "layer-rect-w" ? e.NewValue : layer.RectW;
                var h = target == "layer-rect-h" ? e.NewValue : layer.RectH;
                if (_scenes.SetLayerRect(sl, x, y, w, h))
                {
                    _project!.MarkDirty("layer-rect");
                    RefreshLayerOverlays();
                }
            }
        }
        else if (target is "layer-scale-x" or "layer-scale-y" or "layer-rotation" && _scenes != null)
        {
            var sl = _scenes.EditingLayers.ElementAtOrDefault(_selectedLayerIndex);
            var layer = sl?.Data;
            if (sl != null && layer != null)
            {
                var sx = target == "layer-scale-x" ? e.NewValue : layer.TransformScaleX;
                var sy = target == "layer-scale-y" ? e.NewValue : layer.TransformScaleY;
                if (LayerScaleLockCheck.IsChecked == true && target is ("layer-scale-x" or "layer-scale-y"))
                {
                    sx = sy = e.NewValue;
                    _uiSync = true;
                    if (target == "layer-scale-x") LayerScaleYSlider.Value = e.NewValue; else LayerScaleXSlider.Value = e.NewValue;
                    _uiSync = false;
                }
                var rotation = target == "layer-rotation" ? e.NewValue : layer.TransformRotation;
                if (_scenes.SetLayerTransform(sl, sx, sy, rotation))
                {
                    _project!.MarkDirty("layer-transform");
                    RefreshLayerOverlays();
                }
            }
        }
        else if (target == "surface-opacity" && _mapping != null)
            _mapping.SetOpacity(_mapping.SelectedIndex, e.NewValue);
        else if (target == "slice-opacity" && _advancedOutput?.SelectedSlice is { } slice)
            _advancedOutput.SetSliceOpacity(slice, e.NewValue);
        else if (target == "mask-feather" && _advancedOutput?.SelectedSlice is { Mask: not null } maskSlice)
            _advancedOutput.SetSliceMaskFeather(maskSlice, e.NewValue);
        else if (target.StartsWith("cc-", StringComparison.Ordinal) && _advancedOutput?.SelectedSlice is { } ccSlice)
            _advancedOutput.SetSliceColorCorrection(ccSlice, target[3..], e.NewValue);
        else if (target is "grid-columns" or "grid-rows" && _advancedOutput?.SelectedSlice is { } meshSlice)
        {
            var columns = target == "grid-columns"
                ? (int)Math.Round(e.NewValue)
                : meshSlice.OutputMesh?.Columns ?? 2;
            var rows = target == "grid-rows"
                ? (int)Math.Round(e.NewValue)
                : meshSlice.OutputMesh?.Rows ?? 2;
            _advancedOutput.SetMeshGrid(meshSlice, columns, rows);
        }
        RefreshMappingContext();
    }

}
