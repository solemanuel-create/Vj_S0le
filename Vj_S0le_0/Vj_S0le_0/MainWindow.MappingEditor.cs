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
/// I7 — editor de mapping por teclado/contexto (teclas de edição, superfície,
/// ciclo de máscara, toggles do editor e do MIDI map) + overlay de mapping:
/// handles, hit-rects e refresh. Extraido de MainWindow.xaml.cs sem mudanca
/// de logica (partial class).
/// </summary>
public partial class MainWindow
{
    private bool HandleMappingEditKey(System.Windows.Input.Key key, MappingModule mapping)
    {
        switch (key)
        {
            case System.Windows.Input.Key.Escape:
                ToggleMappingEditor();
                return true;
            case System.Windows.Input.Key.A:
                AddSurfaceFromContext(mapping);
                return true;
            case System.Windows.Input.Key.Delete:
            case System.Windows.Input.Key.Back:
                if (mapping.RemoveSurface(mapping.SelectedIndex))
                    RefreshMappingOverlay();
                return true;
            case System.Windows.Input.Key.K:
                CycleMask(mapping);
                return true;
        }

        if (key >= System.Windows.Input.Key.D1 && key <= System.Windows.Input.Key.D8)
        {
            var index = (int)key - (int)System.Windows.Input.Key.D1;
            if (index < mapping.Surfaces.Count)
            {
                mapping.SelectedIndex = index;
                RefreshMappingOverlay();
            }
            return true;
        }
        return false;
    }

    private bool HandleVideoTransportKey(System.Windows.Input.Key key)
    {
        var found = FindVideoLayer();
        if (found == null || found.Value.Layer.Source is not IVideoTransport transport) return false;
        var (_, data, _) = found.Value;
        var position = transport.PositionSeconds;
        switch (key)
        {
            case System.Windows.Input.Key.Left:
                transport.SeekTo(Math.Max(data.InPoint, position - 1.0));
                break;
            case System.Windows.Input.Key.Right:
                transport.SeekTo(data.OutPoint > 0 ? Math.Min(data.OutPoint, position + 1.0) : position + 1.0);
                break;
            case System.Windows.Input.Key.Home:
                transport.SeekTo(data.InPoint);
                break;
            case System.Windows.Input.Key.End:
                if (data.OutPoint > 0) transport.SeekTo(data.OutPoint);
                else return false;
                break;
            case System.Windows.Input.Key.I:
                _scenes!.SetLayerTransport(found.Value.DataIndex, data.Loop, position, data.OutPoint, data.Speed);
                break;
            case System.Windows.Input.Key.O:
                _scenes!.SetLayerTransport(found.Value.DataIndex, data.Loop, data.InPoint, position, data.Speed);
                break;
            default:
                return false;
        }
        StatusText.Text = $"Status: video {FmtTc(transport.PositionSeconds)} (←/→ ±1s, I/O in/out)";
        RefreshTransport();
        return true;
    }

    private void AddSurfaceFromContext(MappingModule mapping)
    {
        var active = _project?.Current.Settings.ActiveScene ?? 0;
        var uri = _project?.Current.Scenes.ElementAtOrDefault(active)?.Layers.FirstOrDefault()?.MediaUri
                  ?? _media?.PrimarySource?.Uri
                  ?? "";
        if (string.IsNullOrWhiteSpace(uri))
        {
            StatusText.Text = "Status: sem mídia para nova superfície";
            return;
        }
        mapping.AddSurface($"Surface {mapping.Surfaces.Count + 1}", uri);
        RefreshMappingOverlay();
        _logger?.Info($"[Mapping] surface added from editor uri={uri}");
    }

    private void CycleMask(MappingModule mapping)
    {
        if (mapping.Surfaces.Count == 0) return;
        var index = Math.Clamp(mapping.SelectedIndex, 0, mapping.Surfaces.Count - 1);
        var next = mapping.Surfaces[index].MaskMode switch
        {
            "rect" => "ellipse",
            "ellipse" => "none",
            _ => "rect"
        };
        mapping.SetMaskMode(index, next);
        RefreshMappingOverlay();
        _logger?.Info($"[Mapping] surface {index} mask={next}");
    }

    private void ToggleMappingEditor()
    {
        if (_mapping == null) return;
        _mapping.Editing = !_mapping.Editing;
        BuildMappingOverlay();
        MappingOverlay.Visibility = _mapping.Editing ? Visibility.Visible : Visibility.Collapsed;
        if (_mapping.Editing)
        {
            SyncOverlayHitRects();
            RefreshMappingOverlay();
            StatusText.Text = "Status: mapping editor (M sai)";
        }
        else
        {
            _dragCorner = -1;
            MappingOverlay.ReleaseMouseCapture();
            StatusText.Text = "Status: rodando";
        }
        _logger?.Info($"[Mapping] editor {(_mapping.Editing ? "on" : "off")} surfaces={_mapping.Surfaces.Count}");
    }

    private void ToggleMidiMap()
    {
        if (_midi == null) return;
        _midiMapOpen = !_midiMapOpen;
        MidiMapOverlay.Visibility = _midiMapOpen ? Visibility.Visible : Visibility.Collapsed;
        if (_midi.Learn != MidiLearnTarget.None) _midi.CancelLearn();

        if (_midiMapOpen)
        {
            _midiMapSelected = 0;
            MidiMapHintText.Text = "Selecione um parâmetro (↑↓) e Enter; depois mova o controle. Ctrl+M ou Esc sai.";
            BuildMidiMapRows();
            StatusText.Text = "Status: MIDI map (Ctrl+M sai)";
        }
        else
        {
            MidiMapHintText.Text = "";
            StatusText.Text = "Status: rodando";
        }
        _logger?.Info($"[MIDI] map editor {(_midiMapOpen ? "on" : "off")}");
    }

    private void BuildMidiMapRows()
    {
        if (_midi == null || _project == null || _scenes == null) return;
        MidiMapRows.Children.Clear();
        _midiMapItems.Clear();

        var doc = _project.Current;
        for (var i = 0; i < doc.Scenes.Count; i++)
            _midiMapItems.Add(("scene.switch", i, $"Cena {i + 1} — {doc.Scenes[i].Name}"));

        if (doc.Scenes.Count > 0)
        {
            var active = Math.Clamp(_scenes.ActiveSceneIndex, 0, doc.Scenes.Count - 1);
            var layers = doc.Scenes[active].Layers;
            for (var i = 0; i < layers.Count; i++)
            {
                _midiMapItems.Add(("layer.opacity", i, $"Opacidade camada {i + 1} ({doc.Scenes[active].Name})"));
                _midiMapItems.Add(("layer.visible", i, $"Camada {i + 1} — liga/desliga ({layers[i].Name})"));
                _midiMapItems.Add(("layer.select", i, $"Camada {i + 1} — selecionar no inspector"));
                _midiMapItems.Add(("layer.genmode.cycle", i, $"Camada {i + 1} — shader (próximo)"));
            }
        }

        if (_midiMapItems.Count == 0)
        {
            MidiMapRows.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = "Nenhum parâmetro mapeável (crie cenas/camadas).",
                Foreground = System.Windows.Media.Brushes.Gray
            });
            return;
        }

        _midiMapSelected = Math.Clamp(_midiMapSelected, 0, _midiMapItems.Count - 1);
        for (var i = 0; i < _midiMapItems.Count; i++)
            AddMidiMapRow(_midiMapItems[i], i);
    }

    private void HandleMidiMapKey(System.Windows.Input.Key key)
    {
        switch (key)
        {
            case System.Windows.Input.Key.Escape:
                ToggleMidiMap();
                return;
            case System.Windows.Input.Key.Up:
                if (_midiMapItems.Count > 0) _midiMapSelected = Math.Max(0, _midiMapSelected - 1);
                BuildMidiMapRows();
                return;
            case System.Windows.Input.Key.Down:
                if (_midiMapItems.Count > 0) _midiMapSelected = Math.Min(_midiMapItems.Count - 1, _midiMapSelected + 1);
                BuildMidiMapRows();
                return;
            case System.Windows.Input.Key.Enter:
            case System.Windows.Input.Key.Space:
                ArmSelectedMidiMapRow();
                return;
            case System.Windows.Input.Key.Delete:
            case System.Windows.Input.Key.Back:
                RemoveSelectedMidiMapRow();
                return;
        }
    }

    private void ArmSelectedMidiMapRow()
    {
        if (_midi == null || _midiMapItems.Count == 0) return;
        var item = _midiMapItems[Math.Clamp(_midiMapSelected, 0, _midiMapItems.Count - 1)];
        _midi.ArmLearnParameter(item.Action, item.Target, item.Label);
        MidiMapHintText.Text = _midi.LearnHint + " — mova o controle agora";
        StatusText.Text = _midi.LearnHint;
        _logger?.Info($"[MIDI] map arm {item.Action} {item.Target} ({item.Label})");
        BuildMidiMapRows();
    }

    private void RemoveSelectedMidiMapRow()
    {
        if (_midi == null || _midiMapItems.Count == 0) return;
        var item = _midiMapItems[Math.Clamp(_midiMapSelected, 0, _midiMapItems.Count - 1)];
        if (_midi.RemoveMappingsFor(item.Action, item.Target) > 0) BuildMidiMapRows();
    }

    private void AddMidiMapRow((string Action, int Target, string Label) item, int index)
    {
        var mappings = _midi!.MappingsFor(item.Action, item.Target);
        var armed = _midi.Learn == MidiLearnTarget.Parameter
                    && _midi.LearnAction == item.Action
                    && _midi.LearnTarget == item.Target;
        var selected = index == _midiMapSelected;

        var grid = new System.Windows.Controls.Grid();
        grid.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition());
        grid.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = GridLength.Auto });

        var nameText = new System.Windows.Controls.TextBlock
        {
            Text = (selected ? "> " : "  ") + item.Label,
            VerticalAlignment = System.Windows.VerticalAlignment.Center,
            Foreground = System.Windows.Media.Brushes.White
        };
        System.Windows.Controls.Grid.SetColumn(nameText, 0);
        grid.Children.Add(nameText);

        var mapText = new System.Windows.Controls.TextBlock
        {
            Text = mappings.Count == 0 ? "—" : string.Join(" / ", mappings.Select(m => _midi?.DescribeMapping(m) ?? MidiModule.DescribeControl(m))),
            FontFamily = new System.Windows.Media.FontFamily("Consolas"),
            VerticalAlignment = System.Windows.VerticalAlignment.Center,
            Foreground = mappings.Count == 0
                ? System.Windows.Media.Brushes.Gray
                : new SolidColorBrush(System.Windows.Media.Color.FromRgb(124, 252, 0)),
            Margin = new Thickness(8, 0, 8, 0)
        };
        System.Windows.Controls.Grid.SetColumn(mapText, 1);
        grid.Children.Add(mapText);

        var removeBtn = new System.Windows.Controls.Button
        {
            Content = "×",
            Padding = new Thickness(6, 0, 6, 0),
            Margin = new Thickness(4, 0, 0, 0),
            IsEnabled = mappings.Count > 0,
            Focusable = false,
            ToolTip = "remover mapeamentos deste parâmetro"
        };
        removeBtn.Click += (_, _) =>
        {
            if (_midi.RemoveMappingsFor(item.Action, item.Target) > 0) BuildMidiMapRows();
        };
        System.Windows.Controls.Grid.SetColumn(removeBtn, 2);
        grid.Children.Add(removeBtn);

        var background = armed
            ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(90, 255, 235, 59))
            : selected
                ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(60, 33, 150, 243))
                : System.Windows.Media.Brushes.Transparent;

        var row = new System.Windows.Controls.Border
        {
            Background = background,
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(6, 4, 6, 4),
            Margin = new Thickness(0, 0, 0, 2),
            Cursor = System.Windows.Input.Cursors.Hand,
            Child = grid
        };
        row.MouseLeftButtonDown += (_, _) =>
        {
            _midiMapSelected = index;
            _logger?.Info($"[MIDI] map row click {item.Action} {item.Target}");
            ArmSelectedMidiMapRow();
        };
        MidiMapRows.Children.Add(row);
    }

    private void OnMidiMappingsChanged(string message)
    {
        StatusText.Text = "Status: " + message;
        if (_midiMapOpen) BuildMidiMapRows();
        RefreshLayerPads(); // badge "M" das pads acompanha learn/unmap
    }

    private void BuildMappingOverlay()
    {
        if (_mappingOverlayBuilt) return;
        _mappingOverlayBuilt = true;
        for (var i = 0; i < 4; i++)
        {
            var handle = new System.Windows.Shapes.Ellipse
            {
                Width = 22,
                Height = 22,
                Fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(240, 255, 235, 59)),
                Stroke = System.Windows.Media.Brushes.Black,
                StrokeThickness = 2,
                Tag = i,
                Cursor = System.Windows.Input.Cursors.SizeAll,
                Visibility = Visibility.Collapsed,
                ToolTip = $"Canto {i + 1}"
            };
            handle.MouseLeftButtonDown += MappingHandle_MouseLeftButtonDown;
            _mappingHandles.Add(handle);
            MappingHandles.Children.Add(handle);
        }
    }

    private void MappingHandle_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is System.Windows.Shapes.Ellipse { Tag: int corner })
        {
            _dragCorner = corner;
            MappingOverlay.CaptureMouse();
            e.Handled = true;
        }
    }

    private void MappingOverlay_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_dragCorner < 0 || _mapping == null) return;
        var cw = MappingClip.Width;
        var ch = MappingClip.Height;
        if (cw <= 0 || ch <= 0) return;
        var pos = e.GetPosition(MappingOverlay);
        // Coordenadas normalizadas dentro da area de saida (Live Output),
        // nao da janela inteira ? evita quad/pontos fora do LIVE OUTPUT.
        var nx = (pos.X - _mappingClipX) / cw;
        var ny = (pos.Y - _mappingClipY) / ch;
        _mapping.SetCorner(_mapping.SelectedIndex, _dragCorner, nx, ny);
        RefreshMappingOverlay();
    }

    private void MappingOverlay_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_dragCorner < 0) return;
        _dragCorner = -1;
        MappingOverlay.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void MappingOverlay_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        SyncOverlayHitRects();
        RefreshMappingOverlay();
    }

    private void MappingOverlayExitBtn_Click(object sender, RoutedEventArgs e) => ToggleMappingEditor();

    private void SyncOverlayHitRects()
    {
        var regions = GetOverlayRegions();
        ApplyHitRects(MappingOverlay, _mappingHitRects, regions);
        ApplyHitRects(AdvancedOutputOverlay, _advancedHitRects, regions);

        // Visual clip: confined to the live output area in windowed mode so
        // wireframes/handles never draw over the chrome panels. Wall and
        // fullscreen keep the whole window since video spans every screen.
        var w = ActualWidth;
        var h = ActualHeight;
        var clipRect = _output?.WallCells is { Count: > 0 } || _output?.IsFullscreen == true
            ? new System.Windows.Rect(0, 0, w, h)
            : regions.Count > 0 ? regions[0] : new System.Windows.Rect(0, 0, w, h);
        PositionClip(MappingClip, clipRect, out _mappingClipX, out _mappingClipY);
        PositionClip(AdvancedClip, clipRect, out _advancedClipX, out _advancedClipY);
    }

    private static void PositionClip(System.Windows.Controls.Canvas clip, System.Windows.Rect r,
        out double originX, out double originY)
    {
        System.Windows.Controls.Canvas.SetLeft(clip, r.X);
        System.Windows.Controls.Canvas.SetTop(clip, r.Y);
        clip.Width = r.Width;
        clip.Height = r.Height;
        originX = r.X;
        originY = r.Y;
    }

    private System.Collections.Generic.List<System.Windows.Rect> GetOverlayRegions()
    {
        var regions = new System.Collections.Generic.List<System.Windows.Rect>();
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 0 || h <= 0) return regions;

        if (_output?.IsFullscreen != true && LiveOutputArea is { ActualWidth: > 0, ActualHeight: > 0 })
        {
            var origin = LiveOutputArea.TranslatePoint(new System.Windows.Point(0, 0), this);
            regions.Add(new System.Windows.Rect(origin.X, origin.Y,
                LiveOutputArea.ActualWidth, LiveOutputArea.ActualHeight));
        }

        var cells = _output?.WallCells;
        if (cells is { Count: > 0 })
        {
            var consoleIndex = _project?.Current.Wall?.ConsoleScreen ?? -1;
            foreach (var cell in cells)
            {
                if (consoleIndex >= 0 && cell.ScreenIndex == consoleIndex) continue;
                regions.Add(new System.Windows.Rect(cell.X, cell.Y, cell.Width, cell.Height));
            }
        }

        if (regions.Count == 0) regions.Add(new System.Windows.Rect(0, 0, w, h));
        return regions;
    }

    private static void ApplyHitRects(System.Windows.Controls.Canvas overlay,
        System.Collections.Generic.List<System.Windows.Shapes.Rectangle> pool,
        System.Collections.Generic.List<System.Windows.Rect> regions)
    {
        while (pool.Count > regions.Count)
        {
            overlay.Children.Remove(pool[^1]);
            pool.RemoveAt(pool.Count - 1);
        }
        for (var i = 0; i < regions.Count; i++)
        {
            if (i >= pool.Count)
            {
                var rect = new System.Windows.Shapes.Rectangle
                {
                    Fill = System.Windows.Media.Brushes.Transparent,
                    IsHitTestVisible = true
                };
                pool.Add(rect);
                overlay.Children.Insert(0, rect);
            }
            var region = regions[i];
            var element = pool[i];
            System.Windows.Controls.Canvas.SetLeft(element, region.X);
            System.Windows.Controls.Canvas.SetTop(element, region.Y);
            element.Width = region.Width;
            element.Height = region.Height;
        }
    }

    private void RefreshMappingOverlay()
    {
        if (_mapping == null || MappingOverlay.Visibility != Visibility.Visible) return;
        // Usar a area real do LIVE OUTPUT (clip), nao a janela inteira.
        // Handles/quad ficam dentro do LIVE OUTPUT e coerentes com o render.
        var w = MappingClip.Width;
        var h = MappingClip.Height;
        if (w <= 0 || h <= 0) { w = MappingOverlay.ActualWidth; h = MappingOverlay.ActualHeight; }
        if (w <= 0 || h <= 0) return;

        var surfaces = _mapping.Surfaces;
        if (surfaces.Count == 0)
        {
            MappingWireframe.Points = new PointCollection();
            foreach (var handle in _mappingHandles) handle.Visibility = Visibility.Collapsed;
            MappingHintText.Text = "Sem superfícies. A adiciona uma com a mídia da cena ativa.";
            return;
        }

        var index = Math.Clamp(_mapping.SelectedIndex, 0, surfaces.Count - 1);
        var surface = surfaces[index];
        var remapFeed = _advancedOutput is { Enabled: true, UseUvRemap: true, HasRenderableSlices: true }
            && (_scenes?.Layers.Count ?? 0) > 0;
        // Shoelace area: warn when the quad collapses toward a line/point —
        // the surface would render (almost) nothing and look like a bug.
        var c0 = surface.Corners;
        var quadArea = c0.Count >= 4
            ? Math.Abs((c0[0].X * c0[1].Y + c0[1].X * c0[2].Y + c0[2].X * c0[3].Y + c0[3].X * c0[0].Y)
                     - (c0[1].X * c0[0].Y + c0[2].X * c0[1].Y + c0[3].X * c0[2].Y + c0[0].X * c0[3].Y)) / 2.0
            : 0.0;
        var degenerate = quadArea < 0.002;
        MappingHintText.Text =
            $"Superfície {index + 1}/{surfaces.Count}: {surface.Name} | mask={surface.MaskMode}\n" +
            "Arraste os cantos. A nova | Del remove | K máscara | Esc sai\n" +
            (degenerate ? "ATENÇÃO: quad degenerada (área ~0) — a superfície mal renderiza.\n" : "") +
            (remapFeed
                ? "NOTA: UV remap ativo — o feed é o programa da cena; cantos/máscara de surface só valem no modo legado. Use Tab para editar slices."
                : "");

        var points = new PointCollection();
        var corners = surface.Corners;
        for (var i = 0; i < 4 && i < corners.Count; i++)
        {
            var x = corners[i].X * w;
            var y = corners[i].Y * h;
            points.Add(new System.Windows.Point(x, y));
            System.Windows.Controls.Canvas.SetLeft(_mappingHandles[i], x - 11);
            System.Windows.Controls.Canvas.SetTop(_mappingHandles[i], y - 11);
            _mappingHandles[i].Visibility = Visibility.Visible;
        }
        MappingWireframe.Points = points;
    }

}
