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
/// I7 — overlay do advanced output: handles de mesh/mask/bbox, drag,
/// pan/zoom e refresh dos overlays. Extraido de MainWindow.xaml.cs sem
/// mudanca de logica (partial class).
/// </summary>
public partial class MainWindow
{
    private void BuildAdvancedOutputOverlay()
    {
        if (_advancedOutputOverlayBuilt) return;
        _advancedOutputOverlayBuilt = true;
        for (var i = 0; i < 4; i++)
        {
            var handle = new System.Windows.Shapes.Ellipse
            {
                Width = 18,
                Height = 18,
                Fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(235, 64, 224, 208)),
                Stroke = System.Windows.Media.Brushes.Black,
                StrokeThickness = 1,
                Tag = i,
                Cursor = System.Windows.Input.Cursors.SizeAll,
                Visibility = Visibility.Collapsed
            };
            handle.MouseLeftButtonDown += AdvancedOutputHandle_MouseLeftButtonDown;
            _advancedOutputHandles.Add(handle);
            AdvancedOutputHandles.Children.Add(handle);
        }
    }

    private void ToggleAdvancedOutputOverlay(bool visible)
    {
        if (_advancedOutput == null) return;
        BuildAdvancedOutputOverlay();
        if (visible && _advancedOutput.Settings.Screens.Count == 0)
            _advancedOutput.AddScreen("Screen", "", 1920, 1080);
        if (visible && _advancedOutput.SelectedScreen?.Slices.Count == 0)
            _advancedOutput.AddSlice();
        AdvancedOutputOverlay.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (!visible)
        {
            // Never leave a stale drag/pan armed — the next overlay open must
            // not write to a slice that is no longer selected.
            _advancedDragPoint = -1;
            _advancedDragMeshPoint = -1;
            _advancedDragMaskPoint = -1;
            _advancedDragBBox = null;
            _advancedDragSlice = null;
            _advancedMeshSnapshot = null;
            _advancedBBoxGrabInit = false;
            _advancedPanning = false;
            AdvancedOutputOverlay.ReleaseMouseCapture();
        }
        if (visible)
        {
            SyncOverlayHitRects();
            RefreshAdvancedOutputOverlay();
        }
    }

    private void AdvancedOutputHandle_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is System.Windows.Shapes.Rectangle { Tag: BBoxHandleTag bbox })
        {
            var slice = _advancedOutput?.SelectedSlice;
            var mesh = slice?.OutputMesh;
            if (slice == null || mesh == null || mesh.Vertices.Count < mesh.Columns * mesh.Rows) return;
            _advancedDragBBox = bbox.Kind;
            _advancedDragSlice = slice;
            _advancedMeshSnapshot = mesh.Vertices
                .Take(mesh.Columns * mesh.Rows)
                .Select(v => new AdvancedPoint { X = v.X, Y = v.Y })
                .ToList();
            _advancedBBoxGrabInit = false;
            AdvancedOutputOverlay.CaptureMouse();
            e.Handled = true;
            return;
        }
        if (sender is System.Windows.Shapes.Ellipse { Tag: MeshHandleTag meshHandle })
        {
            _advancedDragMeshPoint = meshHandle.Index;
            AdvancedOutputOverlay.CaptureMouse();
            e.Handled = true;
            return;
        }
        if (sender is System.Windows.Shapes.Ellipse { Tag: MaskHandleTag maskHandle })
        {
            _advancedDragMaskPoint = maskHandle.Index;
            _selectedMaskPoint = maskHandle.Index;
            AdvancedOutputOverlay.CaptureMouse();
            e.Handled = true;
            return;
        }
        if (sender is System.Windows.Shapes.Ellipse { Tag: int point })
        {
            _advancedDragPoint = point;
            AdvancedOutputOverlay.CaptureMouse();
            e.Handled = true;
        }
    }

    private void AdvancedOutputOverlay_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_advancedPanning)
        {
            var current = e.GetPosition(AdvancedOutputOverlay);
            _advancedPan += current - _advancedPanStart;
            _advancedPanStart = current;
            RefreshAdvancedOutputOverlay();
            return;
        }
        if (_advancedDragBBox != null)
        {
            HandleAdvancedBBoxDrag(e);
            return;
        }
        if (_advancedOutput == null ||
            (_advancedDragPoint < 0 && _advancedDragMeshPoint < 0 && _advancedDragMaskPoint < 0)) return;
        var slice = _advancedOutput.SelectedSlice;
        var w = AdvancedOutputOverlay.ActualWidth;
        var h = AdvancedOutputOverlay.ActualHeight;
        if (slice == null || w <= 0 || h <= 0) return;
        var pos = e.GetPosition(AdvancedOutputOverlay);
        var x = Math.Clamp((pos.X - _advancedPan.X) / w / _advancedZoom, 0, 1);
        var y = Math.Clamp((pos.Y - _advancedPan.Y) / h / _advancedZoom, 0, 1);
        if (_advancedDragMaskPoint >= 0 && slice.Mask?.Polygon is { Count: > 0 } maskPoly &&
            slice.OutputQuad.Count == 4)
        {
            var mLeft = slice.OutputQuad.Min(point => point.X);
            var mRight = slice.OutputQuad.Max(point => point.X);
            var mTop = slice.OutputQuad.Min(point => point.Y);
            var mBottom = slice.OutputQuad.Max(point => point.Y);
            var mu = Math.Abs(mRight - mLeft) < 1e-6 ? 0.0 : (x - mLeft) / (mRight - mLeft);
            var mv = Math.Abs(mBottom - mTop) < 1e-6 ? 0.0 : (y - mTop) / (mBottom - mTop);
            _advancedOutput.SetSliceMaskPoint(slice, _advancedDragMaskPoint, mu, mv);
            RefreshAdvancedOutputOverlay();
            return;
        }
        if (_advancedDragMeshPoint >= 0 && slice.OutputMesh is { } mesh && slice.OutputQuad.Count == 4)
        {
            var left = slice.OutputQuad.Min(point => point.X);
            var right = slice.OutputQuad.Max(point => point.X);
            var top = slice.OutputQuad.Min(point => point.Y);
            var bottom = slice.OutputQuad.Max(point => point.Y);
            var u = Math.Abs(right - left) < 1e-6 ? 0.0 : (x - left) / (right - left);
            var v = Math.Abs(bottom - top) < 1e-6 ? 0.0 : (y - top) / (bottom - top);
            _advancedOutput.SetMeshPoint(slice, _advancedDragMeshPoint, u, v);
            RefreshAdvancedOutputOverlay();
            return;
        }
        if (_advancedOutput.EditorMode == AdvancedOutputEditorMode.OutputTransformation)
        {
            _advancedOutput.SetOutputPoint(slice, _advancedDragPoint, x, y);
        }
        else
        {
            var rect = slice.InputRect;
            var left = rect.X;
            var top = rect.Y;
            var right = rect.X + rect.Width;
            var bottom = rect.Y + rect.Height;
            switch (_advancedDragPoint)
            {
                case 0: left = x; top = y; break;
                case 1: right = x; top = y; break;
                case 2: right = x; bottom = y; break;
                case 3: left = x; bottom = y; break;
            }
            _advancedOutput.SetInputRect(slice, Math.Min(left, right), Math.Min(top, bottom),
                Math.Abs(right - left), Math.Abs(bottom - top));
        }
        RefreshAdvancedOutputOverlay();
    }

    private void AdvancedOutputOverlay_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_advancedDragPoint < 0 && _advancedDragMeshPoint < 0 &&
            _advancedDragMaskPoint < 0 && _advancedDragBBox == null) return;
        _advancedDragPoint = -1;
        _advancedDragMeshPoint = -1;
        _advancedDragMaskPoint = -1;
        _advancedDragBBox = null;
        _advancedDragSlice = null;
        _advancedMeshSnapshot = null;
        _advancedBBoxGrabInit = false;
        AdvancedOutputOverlay.ReleaseMouseCapture();
        e.Handled = true;
    }

    /// <summary>
    /// Bounding-box handles shown in mesh mode: the center handle translates the
    /// whole grid and the four edge midpoints scale it along one axis (anchored
    /// at the opposite edge). Each move restores the drag-start snapshot and
    /// re-applies the transform, so scale factors never compound.
    /// </summary>
    private void HandleAdvancedBBoxDrag(System.Windows.Input.MouseEventArgs e)
    {
        var slice = _advancedDragSlice ?? _advancedOutput?.SelectedSlice;
        var mesh = slice?.OutputMesh;
        var snap = _advancedMeshSnapshot;
        var w = AdvancedOutputOverlay.ActualWidth;
        var h = AdvancedOutputOverlay.ActualHeight;
        if (_advancedOutput == null || slice == null || mesh == null || snap == null ||
            snap.Count < mesh.Columns * mesh.Rows || slice.OutputQuad.Count != 4 ||
            w <= 0 || h <= 0) return;

        var pos = e.GetPosition(AdvancedOutputOverlay);
        var x = Math.Clamp((pos.X - _advancedPan.X) / w / _advancedZoom, 0, 1);
        var y = Math.Clamp((pos.Y - _advancedPan.Y) / h / _advancedZoom, 0, 1);
        var quad = slice.OutputQuad;
        var left = quad.Min(p => p.X);
        var right = quad.Max(p => p.X);
        var top = quad.Min(p => p.Y);
        var bottom = quad.Max(p => p.Y);
        var u = Math.Abs(right - left) < 1e-6 ? 0.0 : (x - left) / (right - left);
        var v = Math.Abs(bottom - top) < 1e-6 ? 0.0 : (y - top) / (bottom - top);
        if (!_advancedBBoxGrabInit)
        {
            _advancedBBoxGrabUV = new System.Windows.Point(u, v);
            _advancedBBoxGrabInit = true;
            return;
        }

        var count = mesh.Columns * mesh.Rows;
        var minX = snap.Min(p => p.X); var maxX = snap.Max(p => p.X);
        var minY = snap.Min(p => p.Y); var maxY = snap.Max(p => p.Y);
        var kind = _advancedDragBBox!;
        bool skip;
        if (kind == "center")
        {
            var du = Math.Clamp(u - _advancedBBoxGrabUV.X, -minX, 1.0 - maxX);
            var dv = Math.Clamp(v - _advancedBBoxGrabUV.Y, -minY, 1.0 - maxY);
            skip = Math.Abs(du) < 1e-9 && Math.Abs(dv) < 1e-9;
        }
        else
        {
            var xAxis = kind is "left" or "right";
            var cur = xAxis ? u : v;
            var edge = kind switch
            {
                "left" => minX, "right" => maxX, "top" => minY, _ => maxY
            };
            var anchor = kind switch
            {
                "left" => maxX, "right" => minX, "top" => maxY, _ => minY
            };
            var denom = edge - anchor;
            if (Math.Abs(denom) < 1e-6) return;
            // The grabbed edge follows the cursor; the mesh scales proportionally
            // around the opposite edge (anchor).
            var factor = (cur - anchor) / (edge - anchor);
            skip = Math.Abs(factor - 1.0) < 1e-6 || factor <= 0.001;
            if (!skip)
            {
                for (var i = 0; i < count; i++)
                {
                    mesh.Vertices[i].X = snap[i].X;
                    mesh.Vertices[i].Y = snap[i].Y;
                }
                _advancedOutput.ScaleMesh(slice, xAxis, anchor, factor);
                RefreshAdvancedOutputOverlay();
            }
            return;
        }

        if (skip) return;
        for (var i = 0; i < count; i++)
        {
            mesh.Vertices[i].X = snap[i].X;
            mesh.Vertices[i].Y = snap[i].Y;
        }
        _advancedOutput.TranslateMesh(slice, u - _advancedBBoxGrabUV.X, v - _advancedBBoxGrabUV.Y);
        RefreshAdvancedOutputOverlay();
    }

    private void AdvancedOutputOverlay_MouseRightButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _advancedPanning = true;
        _advancedPanStart = e.GetPosition(AdvancedOutputOverlay);
        AdvancedOutputOverlay.CaptureMouse();
        e.Handled = true;
    }

    private void AdvancedOutputOverlay_MouseRightButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _advancedPanning = false;
        AdvancedOutputOverlay.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void AdvancedOutputOverlay_MouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
    {
        var oldZoom = _advancedZoom;
        _advancedZoom = Math.Clamp(_advancedZoom * (e.Delta > 0 ? 1.1 : 1.0 / 1.1), 0.5, 4.0);
        var cursor = e.GetPosition(AdvancedOutputOverlay);
        _advancedPan = new System.Windows.Point(
            cursor.X - (cursor.X - _advancedPan.X) * _advancedZoom / oldZoom,
            cursor.Y - (cursor.Y - _advancedPan.Y) * _advancedZoom / oldZoom);
        RefreshAdvancedOutputOverlay();
        e.Handled = true;
    }

    private void AdvancedOutputOverlay_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        SyncOverlayHitRects();
        RefreshAdvancedOutputOverlay();
    }

    private void AdvancedOutputOverlayExitBtn_Click(object sender, RoutedEventArgs e) => CloseAdvancedOutputOverlay();

    private void CloseAdvancedOutputOverlay()
    {
        ToggleAdvancedOutputOverlay(false);
        if (string.Equals(_workspaceMode, "mapping", StringComparison.OrdinalIgnoreCase))
        {
            _workspaceMode = "live";
            RefreshWorkspaceMode();
        }
        StatusText.Text = "Status: Live Output ativo";
        _logger?.Info("[Mapping] advanced output editor closed");
    }

    private void RefreshAdvancedOutputOverlay()
    {
        if (_advancedOutput == null || AdvancedOutputOverlay.Visibility != Visibility.Visible) return;
        var slice = _advancedOutput.SelectedSlice;
        var w = AdvancedOutputOverlay.ActualWidth;
        var h = AdvancedOutputOverlay.ActualHeight;
        if (slice == null || w <= 0 || h <= 0)
        {
            AdvancedOutputWireframe.Points = new PointCollection();
            AdvancedOutputMaskWire.Points = new PointCollection();
            foreach (var handle in _advancedOutputHandles) handle.Visibility = Visibility.Collapsed;
            foreach (var handle in _advancedMeshHandles) handle.Visibility = Visibility.Collapsed;
            foreach (var handle in _advancedMaskHandles) handle.Visibility = Visibility.Collapsed;
            foreach (var handle in _advancedBBoxHandles) handle.Visibility = Visibility.Collapsed;
            AdvancedOutputHintText.Text = "Sem slice. Use + em SLICES no painel // MAPPING CONTEXT ou pressione Tab novamente.";
            return;
        }

        RefreshAdvancedMaskOverlay(slice);

        var mesh = slice.OutputMesh;
        var hasMesh = mesh?.Columns >= 2 && mesh.Rows >= 2 &&
                      mesh.Vertices.Count >= mesh.Columns * mesh.Rows;
        EnsureAdvancedMeshHandles(hasMesh ? mesh!.Columns * mesh.Rows : 0);
        EnsureAdvancedBBoxHandles();
        foreach (var handle in _advancedOutputHandles) handle.Visibility = hasMesh ? Visibility.Collapsed : Visibility.Visible;
        foreach (var handle in _advancedMeshHandles) handle.Visibility = Visibility.Collapsed;
        foreach (var handle in _advancedBBoxHandles) handle.Visibility = hasMesh ? Visibility.Visible : Visibility.Collapsed;

        if (hasMesh)
        {
            var cols = mesh!.Columns;
            var rows = mesh.Rows;
            var boundary = new PointCollection();
            var minX = double.MaxValue; var maxX = double.MinValue;
            var minY = double.MaxValue; var maxY = double.MinValue;
            for (var index = 0; index < cols * rows; index++)
            {
                var vertex = mesh.Vertices[index];
                minX = Math.Min(minX, vertex.X); maxX = Math.Max(maxX, vertex.X);
                minY = Math.Min(minY, vertex.Y); maxY = Math.Max(maxY, vertex.Y);
                var point = BilinearOutputPoint(slice.OutputQuad, vertex.X, vertex.Y);
                var x = point.X * w * _advancedZoom + _advancedPan.X - _advancedClipX;
                var y = point.Y * h * _advancedZoom + _advancedPan.Y - _advancedClipY;
                Canvas.SetLeft(_advancedMeshHandles[index], x - 5);
                Canvas.SetTop(_advancedMeshHandles[index], y - 5);
                _advancedMeshHandles[index].Visibility = Visibility.Visible;
            }
            // Boundary loop (top row L→R, right col, bottom row R→L, left col)
            // gives the operator the deformed outline; interior vertices show
            // as handles. Smooth mode still renders the patch boundary through
            // the same edge vertices, so this outline stays accurate.
            for (var c = 0; c < cols; c++) boundary.Add(MeshHandleScreenPoint(slice, 0, c));
            for (var r = 1; r < rows; r++) boundary.Add(MeshHandleScreenPoint(slice, r, cols - 1));
            for (var c = cols - 2; c >= 0; c--) boundary.Add(MeshHandleScreenPoint(slice, rows - 1, c));
            for (var r = rows - 2; r >= 1; r--) boundary.Add(MeshHandleScreenPoint(slice, r, 0));
            boundary.Add(boundary[0]);
            AdvancedOutputWireframe.Points = boundary;
            // Bounding-box handles: center translates, edge midpoints scale.
            var midX = (minX + maxX) * 0.5;
            var midY = (minY + maxY) * 0.5;
            var bboxUV = new (string Kind, double U, double V)[]
            {
                ("center", midX, midY), ("left", minX, midY), ("right", maxX, midY),
                ("top", midX, minY), ("bottom", midX, maxY)
            };
            for (var i = 0; i < _advancedBBoxHandles.Count && i < bboxUV.Length; i++)
            {
                var p = MeshHandleScreenPoint(slice, bboxUV[i].U, bboxUV[i].V);
                Canvas.SetLeft(_advancedBBoxHandles[i], p.X - 5);
                Canvas.SetTop(_advancedBBoxHandles[i], p.Y - 5);
            }
            AdvancedOutputHintText.Text =
                $"Tela {_advancedOutput.SelectedScreenIndex + 1} | Slice {_advancedOutput.SelectedSliceIndex + 1} | " +
                $"mesh={cols}×{rows}{(mesh.Smooth ? " smooth" : "")} | modo={_advancedOutput.EditorMode}\n" +
                "Pontos = vértices | quadrados azuis: centro move, bordas escalam | roda = zoom | botão direito = pan" +
                (slice.Mask is { Enabled: true } && slice.Mask.Polygon is { Count: >= 3 }
                    ? " | rosa = máscara" : "");
            return;
        }

        var source = _advancedOutput.EditorMode == AdvancedOutputEditorMode.OutputTransformation
            ? slice.OutputQuad
            : new List<AdvancedPoint>
            {
                new() { X = slice.InputRect.X, Y = slice.InputRect.Y },
                new() { X = slice.InputRect.X + slice.InputRect.Width, Y = slice.InputRect.Y },
                new() { X = slice.InputRect.X + slice.InputRect.Width, Y = slice.InputRect.Y + slice.InputRect.Height },
                new() { X = slice.InputRect.X, Y = slice.InputRect.Y + slice.InputRect.Height }
            };
        var points = new PointCollection();
        for (var i = 0; i < 4; i++)
        {
            var x = source[i].X * w * _advancedZoom + _advancedPan.X - _advancedClipX;
            var y = source[i].Y * h * _advancedZoom + _advancedPan.Y - _advancedClipY;
            points.Add(new System.Windows.Point(x, y));
            System.Windows.Controls.Canvas.SetLeft(_advancedOutputHandles[i], x - 9);
            System.Windows.Controls.Canvas.SetTop(_advancedOutputHandles[i], y - 9);
            _advancedOutputHandles[i].Visibility = Visibility.Visible;
        }
        AdvancedOutputWireframe.Points = points;
        AdvancedOutputHintText.Text =
            $"Tela {_advancedOutput.SelectedScreenIndex + 1} | Slice {_advancedOutput.SelectedSliceIndex + 1} | " +
            $"modo={_advancedOutput.EditorMode} | zoom={_advancedZoom:0.00}\n" +
            "Arraste os vértices. Roda do mouse = zoom | botão direito = pan | Tab alterna modo" +
            (slice.Mask is { Enabled: true } && slice.Mask.Polygon is { Count: >= 3 }
                ? " | rosa = máscara" : "");
    }

    private sealed class MeshHandleTag
    {
        public int Index { get; init; }
    }

    private sealed class MaskHandleTag
    {
        public int Index { get; init; }
    }

    private sealed class BBoxHandleTag
    {
        public string Kind { get; init; } = "";
    }

    /// <summary>
    /// Draws the slice mask polygon (magenta dashed) through the output quad and
    /// positions one draggable handle per vertex. Only the first 32 vertices are
    /// editable — the shaders truncate the uniform array at the same limit.
    /// </summary>
    private void RefreshAdvancedMaskOverlay(AdvancedSliceData slice)
    {
        var polygon = slice.Mask is { Enabled: true } ? slice.Mask.Polygon : null;
        var editable = polygon is { Count: >= 3 }
            ? Math.Min(polygon.Count, 32)
            : 0;
        var points = new PointCollection();
        if (editable > 0)
        {
            for (var i = 0; i < editable; i++)
                points.Add(MeshHandleScreenPoint(slice, polygon![i].X, polygon[i].Y));
            points.Add(points[0]);
        }
        AdvancedOutputMaskWire.Points = points;
        EnsureAdvancedMaskHandles(editable);
        for (var i = 0; i < _advancedMaskHandles.Count; i++)
        {
            var visible = i < editable;
            _advancedMaskHandles[i].Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (!visible) continue;
            var p = MeshHandleScreenPoint(slice, polygon![i].X, polygon[i].Y);
            Canvas.SetLeft(_advancedMaskHandles[i], p.X - 5);
            Canvas.SetTop(_advancedMaskHandles[i], p.Y - 5);
        }
    }

    private void EnsureAdvancedMaskHandles(int count)
    {
        while (_advancedMaskHandles.Count < count)
        {
            var index = _advancedMaskHandles.Count;
            var handle = new System.Windows.Shapes.Ellipse
            {
                Width = 9,
                Height = 9,
                Fill = new SolidColorBrush(Color.FromArgb(230, 255, 64, 208)),
                Stroke = Brushes.Black,
                StrokeThickness = 1,
                Tag = new MaskHandleTag { Index = index },
                Cursor = System.Windows.Input.Cursors.SizeAll,
                Visibility = Visibility.Collapsed
            };
            handle.MouseLeftButtonDown += AdvancedOutputHandle_MouseLeftButtonDown;
            _advancedMaskHandles.Add(handle);
            AdvancedOutputHandles.Children.Add(handle);
        }
    }

    private void EnsureAdvancedMeshHandles(int count)
    {
        while (_advancedMeshHandles.Count < count)
        {
            var index = _advancedMeshHandles.Count;
            var handle = new System.Windows.Shapes.Ellipse
            {
                Width = 10,
                Height = 10,
                Fill = new SolidColorBrush(Color.FromArgb(230, 255, 190, 64)),
                Stroke = Brushes.Black,
                StrokeThickness = 1,
                Tag = new MeshHandleTag { Index = index },
                Cursor = System.Windows.Input.Cursors.SizeAll,
                Visibility = Visibility.Collapsed
            };
            handle.MouseLeftButtonDown += AdvancedOutputHandle_MouseLeftButtonDown;
            _advancedMeshHandles.Add(handle);
            AdvancedOutputHandles.Children.Add(handle);
        }
    }

    private static readonly string[] BBoxHandleKinds = { "center", "left", "right", "top", "bottom" };

    private void EnsureAdvancedBBoxHandles()
    {
        while (_advancedBBoxHandles.Count < BBoxHandleKinds.Length)
        {
            var handle = new System.Windows.Shapes.Rectangle
            {
                Width = 10,
                Height = 10,
                Fill = new SolidColorBrush(Color.FromArgb(230, 120, 220, 255)),
                Stroke = Brushes.Black,
                StrokeThickness = 1,
                Tag = new BBoxHandleTag { Kind = BBoxHandleKinds[_advancedBBoxHandles.Count] },
                Cursor = System.Windows.Input.Cursors.SizeAll,
                Visibility = Visibility.Collapsed
            };
            handle.MouseLeftButtonDown += AdvancedOutputHandle_MouseLeftButtonDown;
            _advancedBBoxHandles.Add(handle);
            AdvancedOutputHandles.Children.Add(handle);
        }
    }

    private System.Windows.Point MeshHandleScreenPoint(AdvancedSliceData slice, double u, double v)
    {
        var w = AdvancedOutputOverlay.ActualWidth;
        var h = AdvancedOutputOverlay.ActualHeight;
        var point = BilinearOutputPoint(slice.OutputQuad, u, v);
        return new System.Windows.Point(
            point.X * w * _advancedZoom + _advancedPan.X - _advancedClipX,
            point.Y * h * _advancedZoom + _advancedPan.Y - _advancedClipY);
    }

    private static AdvancedPoint BilinearOutputPoint(IReadOnlyList<AdvancedPoint> quad, double u, double v)
    {
        var topX = quad[0].X + (quad[1].X - quad[0].X) * u;
        var topY = quad[0].Y + (quad[1].Y - quad[0].Y) * u;
        var bottomX = quad[3].X + (quad[2].X - quad[3].X) * u;
        var bottomY = quad[3].Y + (quad[2].Y - quad[3].Y) * u;
        return new AdvancedPoint
        {
            X = topX + (bottomX - topX) * v,
            Y = topY + (bottomY - topY) * v
        };
    }

}
