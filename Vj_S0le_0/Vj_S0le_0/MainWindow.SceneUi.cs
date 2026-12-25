using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Orientation = System.Windows.Controls.Orientation;
using Color = System.Windows.Media.Color;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Vj_S0le_0.Output;
using Vj_S0le_0.Project;
using Vj_S0le_0.Render;
using Vj_S0le_0.Scenes;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 10 — manipulacao direta de bounds no PREVIEW (drag/resize de
/// layers), bitmap dos monitores, SyncChromeBounds, lista de cenas
/// (RefreshSceneList, SceneBtn/TakeScene/DiscardDraft) e selecao por id.
/// Extraido de MainWindow.xaml.cs sem mudanca de logica (partial class).
/// </summary>
public partial class MainWindow
{
    // ---- Direct manipulation: drag/resize layer bounds on the PREVIEW ----

    private sealed class LayerBoundsDrag
    {
        public required Grid Group;
        public required int LayerIndex;
        public required string Kind;
        public bool FitLocked;          // "fit" letterbox → resize keeps aspect
        public double StartX, StartY;   // pointer, control px
        public double OrigX, OrigY, OrigW, OrigH; // normalized rect at drag start
    }

    private LayerBoundsDrag? _layerBoundsDrag;
    private bool _layerBoundsDragging;

    private void LayerBoundsHit_Down(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_scenes == null || PreviewLayerOverlay == null) return;
        if (sender is not FrameworkElement el) return;
        var kind = el.Tag as string ?? "move";
        if (kind == "move" && el is System.Windows.Shapes.Rectangle { Tag: int idx })
        {
            // Non-selected outline hit: click selects that layer (OBS-style).
            if (idx != _selectedLayerIndex)
            {
                _selectedLayerIndex = idx;
                RefreshMappingContext();
                RefreshLayers();
                e.Handled = true;
            }
            return;
        }
        if (_layerBoundsDragging) return;
        var layerIndex = el.Tag is int ti ? ti : (el.Parent as FrameworkElement)?.Tag is int pi ? pi : -1;
        // The selected group carries Tag=i on the Grid; handles/hit carry the kind.
        if (el.Parent is Grid g && g.Tag is int gi) layerIndex = gi;
        if (layerIndex < 0 || layerIndex != _selectedLayerIndex) return;
        var sl = _scenes.EditingLayers.ElementAtOrDefault(layerIndex);
        var d = sl?.Data;
        if (d == null) return;

        _layerBoundsDragging = true;
        var pos = e.GetPosition(PreviewLayerOverlay);
        _layerBoundsDrag = new LayerBoundsDrag
        {
            Group = el.Parent as Grid ?? new Grid(),
            LayerIndex = layerIndex,
            Kind = kind,
            StartX = pos.X,
            StartY = pos.Y,
            OrigX = Math.Clamp(d.RectX, 0.0, 1.0),
            OrigY = Math.Clamp(d.RectY, 0.0, 1.0),
            OrigW = Math.Clamp(d.RectW, 0.001, 1.0),
            OrigH = Math.Clamp(d.RectH, 0.001, 1.0),
            FitLocked = sl != null && string.IsNullOrEmpty(d.GenMode)
                && OverlayFitLocksAspect(sl)
                && (sl.Source?.Width ?? 0) > 0 && (sl.Source?.Height ?? 0) > 0
        };
        PreviewLayerOverlay.CaptureMouse();
        _project?.MarkDirty("layer-rect-drag");
        e.Handled = true;
    }

    private void PreviewLayerOverlay_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        var drag = _layerBoundsDrag;
        if (drag == null || _scenes == null || PreviewLayerOverlay == null) return;
        if (!TryGetOverlayTransform(PreviewLayerOverlay, out var scale, out var ox, out var oy)) return;
        var dispW = _monitorFrameW * scale;
        var dispH = _monitorFrameH * scale;
        var pos = e.GetPosition(PreviewLayerOverlay);
        var sl = _scenes.EditingLayers.ElementAtOrDefault(drag.LayerIndex);
        var rawDx = pos.X - drag.StartX;
        var rawDy = pos.Y - drag.StartY;
        var dx = rawDx / dispW;
        var dy = rawDy / dispH;
        if (sl?.Data is { } transform && (Math.Abs(transform.TransformRotation) > 0.001 || transform.TransformScaleX != 1 || transform.TransformScaleY != 1))
        {
            var angle = -transform.TransformRotation * Math.PI / 180.0;
            var px = rawDx * Math.Cos(angle) + rawDy * Math.Sin(angle);
            var py = -rawDx * Math.Sin(angle) + rawDy * Math.Cos(angle);
            dx = px / Math.Max(0.1, transform.TransformScaleX) / dispW;
            dy = py / Math.Max(0.1, transform.TransformScaleY) / dispH;
        }
        double nx = drag.OrigX, ny = drag.OrigY, nw = drag.OrigW, nh = drag.OrigH;
        // "fit" letterbox: o aspecto do quad é travado na fonte — resize livre
        // por eixo não faria sentido (a letra muda, não o vídeo). Escala
        // uniforme sobre o centro; Shift+drag libera o resize livre do rect.
        var freeResize = (System.Windows.Input.Keyboard.Modifiers
            & System.Windows.Input.ModifierKeys.Shift) != 0;
        if (drag.FitLocked && drag.Kind != "move" && !freeResize)
        {
            var cfx = drag.OrigX + drag.OrigW / 2.0;
            var cfy = drag.OrigY + drag.OrigH / 2.0;
            var ccx = ox + cfx * dispW;
            var ccy = oy + cfy * dispH;
            var d0x = drag.StartX - ccx;
            var d0y = drag.StartY - ccy;
            var d0 = Math.Sqrt(d0x * d0x + d0y * d0y);
            if (d0 > 4)
            {
                var d1x = pos.X - ccx;
                var d1y = pos.Y - ccy;
                var k = Math.Clamp(Math.Sqrt(d1x * d1x + d1y * d1y) / d0, 0.02, 10.0);
                nw = Math.Clamp(drag.OrigW * k, 0.02, 1.0);
                nh = Math.Clamp(drag.OrigH * k, 0.02, 1.0);
                nx = Math.Clamp(cfx - nw / 2.0, 0.0, Math.Max(0.0, 1.0 - nw));
                ny = Math.Clamp(cfy - nh / 2.0, 0.0, Math.Max(0.0, 1.0 - nh));
            }
        }
        else switch (drag.Kind)
        {
            case "move":
                nx = Math.Clamp(drag.OrigX + dx, 0.0, 1.0 - drag.OrigW);
                ny = Math.Clamp(drag.OrigY + dy, 0.0, 1.0 - drag.OrigH);
                break;
            default:
                var left = drag.Kind.Contains('w') ? drag.OrigX + dx : drag.OrigX;
                var right = drag.Kind.Contains('e') ? drag.OrigX + drag.OrigW + dx : drag.OrigX + drag.OrigW;
                var top = drag.Kind.Contains('n') ? drag.OrigY + dy : drag.OrigY;
                var bottom = drag.Kind.Contains('s') ? drag.OrigY + drag.OrigH + dy : drag.OrigY + drag.OrigH;
                left = Math.Clamp(left, 0.0, right - 0.02);
                top = Math.Clamp(top, 0.0, bottom - 0.02);
                right = Math.Clamp(right, left + 0.02, 1.0);
                bottom = Math.Clamp(bottom, top + 0.02, 1.0);
                nx = left; ny = top; nw = right - left; nh = bottom - top;
                break;
        }

        if (sl != null) _scenes.SetLayerRect(sl, nx, ny, nw, nh);
        // Track the video live: move/resize the overlay group manually —
        // RefreshLayerOverlays stays suppressed until MouseUp. O grupo segue
        // o QUAD visível (letterbox), não o rect cru.
        if (sl != null)
        {
            GetOverlayQuadPx(sl, nx, ny, nw, nh, dispW, dispH,
                out var gqx, out var gqy, out var gqw, out var gqh);
            Canvas.SetLeft(drag.Group, ox + gqx);
            Canvas.SetTop(drag.Group, oy + gqy);
            drag.Group.Width = Math.Max(2, gqw);
            drag.Group.Height = Math.Max(2, gqh);
        }
        else
        {
            Canvas.SetLeft(drag.Group, ox + nx * dispW);
            Canvas.SetTop(drag.Group, oy + ny * dispH);
            drag.Group.Width = Math.Max(2, nw * dispW);
            drag.Group.Height = Math.Max(2, nh * dispH);
        }
        e.Handled = true;
    }

    private void PreviewLayerOverlay_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_layerBoundsDrag == null) return;
        _layerBoundsDragging = false;
        _layerBoundsDrag = null;
        PreviewLayerOverlay.ReleaseMouseCapture();
        _project?.MarkDirty("layer-rect");
        RefreshLayerOverlays();
        RefreshLayers();
        e.Handled = true;
    }

    private static BitmapSource CreateMonitorBitmap(byte[] bottomUpBgra, int width, int height)
    {
        var stride = width * 4;
        var topDown = new byte[bottomUpBgra.Length];
        for (var y = 0; y < height; y++)
            Buffer.BlockCopy(bottomUpBgra, (height - 1 - y) * stride, topDown, y * stride, stride);

        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, topDown, stride);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>
    /// Resolume-style console screen: when wall.ConsoleScreen is set, the
    /// chrome (top bar, scene/inspector columns, strips, footer) is confined
    /// to that screen's rect inside the window — the other wall screens show
    /// clean fullscreen output while the operator keeps full control.
    /// </summary>
    private void SyncChromeBounds()
    {
        var wall = _project?.Current.Wall;
        OutputModule.WallCellRect? rect = null;
        if (wall != null && wall.ConsoleScreen >= 0 && _output?.WallCells != null)
            foreach (var c in _output.WallCells)
                if (c.ScreenIndex == wall.ConsoleScreen) { rect = c; break; }
        var has = rect != null;
        var x = has ? rect!.X : 0;
        var w = has ? (double)rect!.Width : double.NaN;

        foreach (var el in new FrameworkElement?[] { ChromeTop, ChromeApp, ChromeFooter })
        {
            if (el == null) continue;
            el.Margin = has ? new Thickness(x, 0, 0, 0) : new Thickness(0);
            el.Width = has ? w : double.NaN;
            el.HorizontalAlignment = has ? System.Windows.HorizontalAlignment.Left : System.Windows.HorizontalAlignment.Stretch;
        }
        SyncOverlayHitRects();
    }

    private void RefreshSceneList()
    {
        if (_scenes == null || _project == null) return;
        var scenes = _project.Current.Scenes;
        var sig = $"{scenes.Count}|{_scenes.ActiveSceneIndex}|{_scenes.EditingSceneIndex}|{(int)_scenes.Phase}|"
            + string.Join(',', scenes.Select(s => s.Name + ":" + s.Layers.Count));
        if (sig == _sceneSig) return;
        _sceneSig = sig;
        SceneListPanel.Children.Clear();
        _sceneThumbs.Clear();
        for (var i = 0; i < scenes.Count && i < 9; i++)
        {
            var idx = i;
            var scene = scenes[i];
            var active = idx == _scenes.ActiveSceneIndex;
            var audition = _scenes.PreviewDiverges && idx == _scenes.EditingSceneIndex;
            var xf = _scenes.Transitioning;
            var bar = new Border
            {
                Width = 2,
                Background = active ? (Brush)FindResource("Acc")
                    : audition ? (Brush)FindResource("AccDim") : Brushes.Transparent,
                CornerRadius = new CornerRadius(1),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = System.Windows.VerticalAlignment.Stretch
            };
            var nameBlock = new TextBlock
            {
                Text = (audition ? "▸ " : "") + scene.Name,
                FontSize = 12,
                FontWeight = active || audition ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = active ? (Brush)FindResource("Acc") : (Brush)FindResource("Text"),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            var countBlock = new TextBlock
            {
                Text = $"{scene.Layers.Count}L" + (audition ? " · PV" : "") + (xf && active ? " · xf" : ""),
                Style = (Style)FindResource("Mono"),
                FontSize = 12,
                Foreground = (Brush)FindResource("Faint"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.SetValue(Grid.RowSpanProperty, 1);
            Grid.SetColumn(bar, 0);
            var idxText = new TextBlock
            {
                Text = (idx + 1).ToString("D2"),
                Style = (Style)FindResource("Mono"),
                FontSize = 12,
                Foreground = (Brush)FindResource("Muted"),
                VerticalAlignment = System.Windows.VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(idxText, 1);
            var thumb = new System.Windows.Controls.Image
            {
                Width = 42,
                Height = 24,
                Stretch = Stretch.UniformToFill,
                VerticalAlignment = System.Windows.VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            _sceneThumbs[idx] = thumb;
            Grid.SetColumn(thumb, 2);
            Grid.SetColumn(nameBlock, 3);
            Grid.SetColumn(countBlock, 4);
            grid.Children.Add(bar);
            grid.Children.Add(idxText);
            grid.Children.Add(thumb);
            grid.Children.Add(nameBlock);
            grid.Children.Add(countBlock);
            var btn = new Button { Style = (Style)FindResource("SceneBtn"), Content = grid, Tag = idx };
            btn.Click += SceneBtn_Click;
            btn.MouseDoubleClick += SceneCell_MouseDoubleClick;
            btn.ContextMenu = BuildSceneContextMenu(idx);
            btn.ToolTip = audition
                ? $"{scene.Name} — em audição no PREVIEW (clique mantém; TAKE ativa)"
                : scene.Name;
            SceneListPanel.Children.Add(btn);
        }
        // Deck cells: compact fire buttons mirroring the scene list — same
        // SceneBtn_Click handler (Tag carries the index). Each cell carries a
        // live thumbnail fed by RenderModule.SceneThumbnailReady.
        _deckThumbs.Clear();
        if (DeckScenePanel != null)
        {
            DeckScenePanel.Children.Clear();
            for (var i = 0; i < scenes.Count && i < 9; i++)
            {
                var idx = i;
                var active = idx == _scenes.ActiveSceneIndex;
                var audition = _scenes.PreviewDiverges && idx == _scenes.EditingSceneIndex;
                var cell = new Button
                {
                    Style = (Style)FindResource("PanelBtn"),
                    Padding = new Thickness(4, 3, 8, 3),
                    Margin = new Thickness(0, 0, 4, 0),
                    Tag = idx,
                    Background = active
                        ? new SolidColorBrush(Color.FromArgb(0x26, 0x45, 0xC8, 0xF0))
                        : audition
                            ? new SolidColorBrush(Color.FromArgb(0x1E, 0x8A, 0x9A, 0xB5))
                            : Brushes.Transparent,
                    ToolTip = audition
                        ? scenes[i].Name + $"  [{idx + 1}]  ·  em audição — TAKE ativa"
                        : scenes[i].Name + "  [" + (idx + 1) + "]"
                };
                var thumb = new System.Windows.Controls.Image
                {
                    Width = 34,
                    Height = 20,
                    Stretch = Stretch.UniformToFill,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 6, 0)
                };
                _deckThumbs[idx] = thumb;
                var label = new TextBlock
                {
                    Text = $"{idx + 1:D2} {(audition ? "▸ " : "")}{scenes[i].Name}",
                    FontSize = 12,
                    FontWeight = active || audition ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = active ? (Brush)FindResource("Acc") : (Brush)FindResource("Text"),
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cellGrid = new StackPanel { Orientation = Orientation.Horizontal };
                cellGrid.Children.Add(thumb);
                cellGrid.Children.Add(label);
                cell.Content = cellGrid;
                cell.Click += SceneBtn_Click;
                DeckScenePanel.Children.Add(cell);
            }
        }
        RefreshDeckTransUi();
        RefreshXfaderUi(scenes);
        SceneBankText.Text = $"{scenes.Count} scenes · bank {_project.Current.MediaBank.Count}";
        if (_scenes.ActiveSceneIndex >= 0 && _scenes.ActiveSceneIndex < scenes.Count)
        {
            var sc = scenes[_scenes.ActiveSceneIndex];
            VpTagText.Text = $"SCENE {_scenes.ActiveSceneIndex + 1:D2} · {sc.Name.ToUpperInvariant()}";
        }
    }

    private void SceneBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int idx } && _scenes != null)
        {
            // Arena model: click selects the scene for PREVIEW + edit (audição).
            // The program keeps the active scene until an explicit TAKE.
            _scenes.SetEditingScene(idx);
            _selectedLayerIndex = 0;
            _sceneSig = "";
            _layerSig = "";
            _matrixSig = "";
            _deckFaderSig = "";
            var scenes = _project?.Current.Scenes;
            var name = scenes != null && idx >= 0 && idx < scenes.Count ? scenes[idx].Name : $"#{idx + 1}";
            StatusText.Text = _scenes.PreviewDiverges
                ? $"Status: '{name}' em audição no PREVIEW — TAKE ativa no programa"
                : $"Status: '{name}' no programa";
            RefreshConsoleUi();
        }
    }

    /// <summary>TAKE: activate the auditioned scene on the program output.</summary>
    private void TakeSceneBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null) return;
        var idx = _scenes.EditingSceneIndex;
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

    /// <summary>DESCARTAR: drop staged layer drafts; stay in audition.</summary>
    private void DiscardDraftBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null) return;
        if (_scenes.DiscardLayerDrafts())
        {
            _layerSig = "";
            _matrixSig = "";
            _deckFaderSig = "";
            StatusText.Text = "Status: rascunhos de layer descartados — cena voltou ao estado commitado";
            RefreshConsoleUi();
        }
    }

    // _selectedLayerIndex indexes the RESOLVED audition/edit list
    // (_scenes.EditingLayers — the scene shown in PREVIEW), which filters
    // invisible layers. Raw SceneData.Layers indices (matrix, transport
    // DataIndex) must be converted through LayerData.Id.
    private void SelectLayerByDataId(string? layerId)
    {
        if (_scenes == null) return;
        if (!string.IsNullOrEmpty(layerId))
        {
            var layers = _scenes.EditingLayers;
            for (var i = 0; i < layers.Count; i++)
            {
                if (layers[i].Data?.Id == layerId)
                {
                    _selectedLayerIndex = i;
                    RefreshLayerOverlays();
                    return;
                }
            }
        }
        _selectedLayerIndex = 0;
        RefreshLayerOverlays();
    }

}
