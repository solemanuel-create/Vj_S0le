using System;
using System.Collections.Generic;
using System.Linq;
using Vj_S0le_0.Core;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Mapping;

public enum AdvancedOutputEditorMode
{
    InputSelection,
    OutputTransformation
}

/// <summary>
/// State and editing operations for the two-stage Advanced Output pipeline.
/// The module is additive: legacy SurfaceData mapping remains available when
/// AdvancedOutput.Enabled is false.
/// </summary>
public sealed class AdvancedOutputModule : IModule
{
    private readonly ProjectModule _project;
    private readonly ILogger _logger;

    public AdvancedOutputModule(ProjectModule project, ILogger logger)
    {
        _project = project;
        _logger = logger;
    }

    public string Name => "Advanced Output";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }
    public AdvancedOutputSettings Settings => _project.Current.AdvancedOutput;
    public AdvancedOutputEditorMode EditorMode
    {
        get => Settings.EditorMode.Equals("input", StringComparison.OrdinalIgnoreCase)
            ? AdvancedOutputEditorMode.InputSelection
            : AdvancedOutputEditorMode.OutputTransformation;
        set
        {
            Settings.EditorMode = value == AdvancedOutputEditorMode.InputSelection ? "input" : "output";
            _project.MarkDirty("advanced-output-editor");
        }
    }

    public int SelectedScreenIndex { get; set; }
    public int SelectedSliceIndex { get; set; }
    public int BakeRevision { get; private set; }
    public bool Enabled => Settings.Enabled;
    public bool UseUvRemap => Settings.UseUvRemap;
    public bool TestCardEnabled => Settings.TestCard;
    public bool HasRenderableSlices => Settings.Screens.Any(s => s.Slices.Any(x => x.Visible && x.Opacity > 0.001));
    public AdvancedScreenData? SelectedScreen => Settings.Screens.ElementAtOrDefault(SelectedScreenIndex);
    public AdvancedSliceData? SelectedSlice => SelectedScreen?.Slices.ElementAtOrDefault(SelectedSliceIndex);

    public void Initialize()
    {
        try
        {
            Sanitize();
            _logger.Info($"[AdvancedOutput] ready screens={Settings.Screens.Count} enabled={Settings.Enabled}");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[AdvancedOutput] initialize failed", ex);
        }
    }

    public void SetUseUvRemap(bool enabled)
    {
        if (Settings.UseUvRemap == enabled) return;
        Settings.UseUvRemap = enabled;
        _project.MarkDirty("advanced-output-uv-remap");
    }

    public void Update(double deltaTime) { }
    public void Render() { }
    public void Shutdown() => _logger.Info("[AdvancedOutput] shutdown");

    public AdvancedScreenData AddScreen(string name, string monitorId, int width, int height)
    {
        var screen = new AdvancedScreenData
        {
            Name = string.IsNullOrWhiteSpace(name) ? "Screen" : name.Trim(),
            MonitorId = monitorId ?? "",
            Width = Math.Clamp(width, 1, 16384),
            Height = Math.Clamp(height, 1, 16384)
        };
        Settings.Screens.Add(screen);
        SelectedScreenIndex = Settings.Screens.Count - 1;
        SelectedSliceIndex = 0;
        _project.MarkDirty("advanced-output-screen-add");
        BakeRevision++;
        return screen;
    }

    public AdvancedSliceData AddSlice(string name = "Slice")
    {
        var screen = SelectedScreen ?? AddScreen("Screen", "", 1920, 1080);
        var slice = new AdvancedSliceData { Name = string.IsNullOrWhiteSpace(name) ? "Slice" : name.Trim() };
        screen.Slices.Add(slice);
        SelectedSliceIndex = screen.Slices.Count - 1;
        _project.MarkDirty("advanced-output-slice-add");
        BakeRevision++;
        return slice;
    }

    public void SetEnabled(bool enabled)
    {
        if (Settings.Enabled == enabled) return;
        Settings.Enabled = enabled;
        _project.MarkDirty("advanced-output-enabled");
    }

    public void SetTestCard(bool enabled)
    {
        if (Settings.TestCard == enabled) return;
        Settings.TestCard = enabled;
        _project.MarkDirty("advanced-output-test-card");
    }

    public void SetSliceOpacity(AdvancedSliceData slice, double opacity)
    {
        if (slice == null) return;
        slice.Opacity = Math.Clamp(opacity, 0.0, 1.0);
        _project.MarkDirty("advanced-output-slice-opacity");
        BakeRevision++;
    }

    /// <summary>Selects which screen the editor context points at.</summary>
    public void SelectScreen(int index)
    {
        if (index < 0 || index >= Settings.Screens.Count) return;
        if (SelectedScreenIndex == index) return;
        SelectedScreenIndex = index;
        SelectedSliceIndex = 0;
        _project.MarkDirty("advanced-output-screen-select");
    }

    /// <summary>Removes a slice; selection clamps to a remaining slice.</summary>
    public bool RemoveSlice(int screenIndex, int sliceIndex)
    {
        if (screenIndex < 0 || screenIndex >= Settings.Screens.Count) return false;
        var slices = Settings.Screens[screenIndex].Slices;
        if (sliceIndex < 0 || sliceIndex >= slices.Count) return false;
        slices.RemoveAt(sliceIndex);
        if (SelectedScreenIndex == screenIndex)
            SelectedSliceIndex = Math.Min(SelectedSliceIndex, Math.Max(0, slices.Count - 1));
        _project.MarkDirty("advanced-output-slice-remove");
        BakeRevision++;
        return true;
    }

    /// <summary>Removes a whole screen (and its slices); selection clamps.</summary>
    public bool RemoveScreen(int screenIndex)
    {
        if (screenIndex < 0 || screenIndex >= Settings.Screens.Count) return false;
        Settings.Screens.RemoveAt(screenIndex);
        SelectedScreenIndex = Math.Min(SelectedScreenIndex, Math.Max(0, Settings.Screens.Count - 1));
        SelectedSliceIndex = 0;
        _project.MarkDirty("advanced-output-screen-remove");
        BakeRevision++;
        return true;
    }

    /// <summary>
    /// Per-slice color correction already consumed by the remap shader
    /// (u_map_brightness/contrast/color_rgb). channel: brightness|contrast|red|green|blue.
    /// </summary>
    public bool SetSliceColorCorrection(AdvancedSliceData slice, string channel, double value)
    {
        if (slice?.ColorCorrection == null) return false;
        var v = Math.Clamp(value, 0.0, 4.0);
        var changed = channel switch
        {
            "brightness" => slice.ColorCorrection.Brightness != v,
            "contrast" => slice.ColorCorrection.Contrast != v,
            "red" => slice.ColorCorrection.Red != v,
            "green" => slice.ColorCorrection.Green != v,
            "blue" => slice.ColorCorrection.Blue != v,
            _ => false
        };
        if (!changed) return false;
        switch (channel)
        {
            case "brightness": slice.ColorCorrection.Brightness = v; break;
            case "contrast": slice.ColorCorrection.Contrast = v; break;
            case "red": slice.ColorCorrection.Red = v; break;
            case "green": slice.ColorCorrection.Green = v; break;
            case "blue": slice.ColorCorrection.Blue = v; break;
            default: return false;
        }
        _project.MarkDirty("advanced-output-color-correction");
        BakeRevision++;
        return true;
    }

    public bool SetMeshPoint(AdvancedSliceData slice, int index, double x, double y)
    {
        if (slice?.OutputMesh?.Vertices is not { } vertices || index < 0 || index >= vertices.Count)
            return false;
        vertices[index].X = Math.Clamp(x, 0.0, 1.0);
        vertices[index].Y = Math.Clamp(y, 0.0, 1.0);
        _project.MarkDirty("advanced-output-mesh-point");
        BakeRevision++;
        return true;
    }

    public void SetSliceMaskEnabled(AdvancedSliceData slice, bool enabled)
    {
        if (slice == null) return;
        slice.Mask ??= new AdvancedMaskData();
        slice.Mask.Enabled = enabled;
        // A mask with no polygon covers the full frame, which is invisible to
        // the operator. Seed an inset rectangle so enabling MASK has a
        // visible feathered edge; the polygon editor can reshape it later.
        if (enabled && slice.Mask.Polygon.Count < 3)
        {
            const double inset = 0.06;
            slice.Mask.Polygon = new List<AdvancedPoint>
            {
                new() { X = inset, Y = inset },
                new() { X = 1.0 - inset, Y = inset },
                new() { X = 1.0 - inset, Y = 1.0 - inset },
                new() { X = inset, Y = 1.0 - inset }
            };
        }
        _project.MarkDirty("advanced-output-slice-mask");
        BakeRevision++;
    }

    /// <summary>
    /// Slice feed source: "program" samples the scene program through the UV
    /// lookup (remap path); "surface" draws the slice from its own mapping
    /// surface media — the independent-source path used by video walls.
    /// </summary>
    public void SetSliceSource(AdvancedSliceData slice, string sourceMode, string? surfaceId)
    {
        if (slice == null) return;
        slice.SourceMode = sourceMode == "surface" ? "surface" : "program";
        slice.SourceSurfaceId = slice.SourceMode == "surface"
            ? (surfaceId ?? "")[..Math.Min(surfaceId?.Length ?? 0, 128)]
            : "";
        _project.MarkDirty("advanced-output-slice-source");
        BakeRevision++;
    }

    public static bool SliceUsesIndependentSource(AdvancedSliceData? slice)
        => string.Equals(slice?.SourceMode, "surface", StringComparison.OrdinalIgnoreCase);

    public void SetSliceMaskFeather(AdvancedSliceData slice, double feather)
    {
        if (slice?.Mask == null) return;
        slice.Mask.Feather = Math.Clamp(feather, 0.0, 1.0);
        _project.MarkDirty("advanced-output-slice-mask-feather");
        BakeRevision++;
    }

    /// <summary>Moves mask polygon vertex <paramref name="index"/> (slice space 0..1).</summary>
    public bool SetSliceMaskPoint(AdvancedSliceData slice, int index, double x, double y)
    {
        var polygon = slice?.Mask?.Polygon;
        if (polygon == null || index < 0 || index >= polygon.Count) return false;
        polygon[index].X = Math.Clamp(x, 0.0, 1.0);
        polygon[index].Y = Math.Clamp(y, 0.0, 1.0);
        _project.MarkDirty("advanced-output-slice-mask-point");
        BakeRevision++;
        return true;
    }

    /// <summary>Inserts a mask vertex at <paramref name="index"/> (append when == Count).</summary>
    public bool InsertSliceMaskPoint(AdvancedSliceData slice, int index, double x, double y)
    {
        var mask = slice?.Mask;
        if (mask == null || mask.Polygon == null) return false;
        index = Math.Clamp(index, 0, mask.Polygon.Count);
        mask.Polygon.Insert(index, new AdvancedPoint
        {
            X = Math.Clamp(x, 0.0, 1.0),
            Y = Math.Clamp(y, 0.0, 1.0)
        });
        _project.MarkDirty("advanced-output-slice-mask-point");
        BakeRevision++;
        return true;
    }

    /// <summary>Drops a mask vertex; polygons keep at least 3 points.</summary>
    public bool RemoveSliceMaskPoint(AdvancedSliceData slice, int index)
    {
        var polygon = slice?.Mask?.Polygon;
        if (polygon == null || polygon.Count <= 3 || index < 0 || index >= polygon.Count) return false;
        polygon.RemoveAt(index);
        _project.MarkDirty("advanced-output-slice-mask-point");
        BakeRevision++;
        return true;
    }

    public void SetMeshGrid(AdvancedSliceData slice, int columns, int rows)
    {
        if (slice == null) return;
        slice.OutputMesh ??= new AdvancedMeshData();
        columns = Math.Clamp(columns, 2, 32);
        rows = Math.Clamp(rows, 2, 32);
        slice.OutputMesh.Columns = columns;
        slice.OutputMesh.Rows = rows;
        slice.OutputMesh.Vertices = new List<AdvancedPoint>(columns * rows);
        for (var row = 0; row < rows; row++)
        {
            var y = row / (double)(rows - 1);
            for (var column = 0; column < columns; column++)
            {
                slice.OutputMesh.Vertices.Add(new AdvancedPoint
                {
                    X = column / (double)(columns - 1),
                    Y = y
                });
            }
        }
        _project.MarkDirty("advanced-output-mesh-grid");
        BakeRevision++;
    }

    public void SetMeshSmooth(AdvancedSliceData slice, bool smooth)
    {
        if (slice?.OutputMesh == null || slice.OutputMesh.Smooth == smooth) return;
        slice.OutputMesh.Smooth = smooth;
        _project.MarkDirty("advanced-output-mesh-smooth");
        BakeRevision++;
    }

    /// <summary>Translates every mesh vertex by (du, dv), clamped so the grid stays inside 0..1.</summary>
    public bool TranslateMesh(AdvancedSliceData slice, double du, double dv)
    {
        var vertices = ValidMeshVertices(slice);
        if (vertices == null || (Math.Abs(du) < 1e-9 && Math.Abs(dv) < 1e-9)) return false;
        var (minX, minY, maxX, maxY) = MeshBounds(vertices);
        du = Math.Clamp(du, -minX, 1.0 - maxX);
        dv = Math.Clamp(dv, -minY, 1.0 - maxY);
        if (Math.Abs(du) < 1e-9 && Math.Abs(dv) < 1e-9) return false;
        foreach (var vertex in vertices)
        {
            vertex.X = Math.Clamp(vertex.X + du, 0.0, 1.0);
            vertex.Y = Math.Clamp(vertex.Y + dv, 0.0, 1.0);
        }
        _project.MarkDirty("advanced-output-mesh-translate");
        BakeRevision++;
        return true;
    }

    /// <summary>
    /// Scales mesh vertices along one axis around <paramref name="anchor"/>.
    /// factor &lt;= 0 is rejected; the result is clamped back into 0..1.
    /// </summary>
    public bool ScaleMesh(AdvancedSliceData slice, bool xAxis, double anchor, double factor)
    {
        var vertices = ValidMeshVertices(slice);
        if (vertices == null || !double.IsFinite(factor) || factor <= 0.001) return false;
        var span = 0.0;
        foreach (var vertex in vertices)
        {
            var v = xAxis ? vertex.X : vertex.Y;
            span = Math.Max(span, Math.Abs(v - anchor));
        }
        if (span < 1e-6) return false;
        var applied = false;
        foreach (var vertex in vertices)
        {
            if (xAxis)
            {
                var nx = Math.Clamp(anchor + (vertex.X - anchor) * factor, 0.0, 1.0);
                applied |= Math.Abs(nx - vertex.X) > 1e-12;
                vertex.X = nx;
            }
            else
            {
                var ny = Math.Clamp(anchor + (vertex.Y - anchor) * factor, 0.0, 1.0);
                applied |= Math.Abs(ny - vertex.Y) > 1e-12;
                vertex.Y = ny;
            }
        }
        if (!applied) return false;
        _project.MarkDirty("advanced-output-mesh-scale");
        BakeRevision++;
        return true;
    }

    private static List<AdvancedPoint>? ValidMeshVertices(AdvancedSliceData? slice)
    {
        var mesh = slice?.OutputMesh;
        if (mesh == null || mesh.Columns < 2 || mesh.Rows < 2 ||
            mesh.Vertices is not { Count: >= 4 } || mesh.Vertices.Count < mesh.Columns * mesh.Rows)
            return null;
        return mesh.Vertices;
    }

    private static (double MinX, double MinY, double MaxX, double MaxY) MeshBounds(List<AdvancedPoint> vertices)
    {
        var minX = vertices.Min(v => v.X);
        var minY = vertices.Min(v => v.Y);
        var maxX = vertices.Max(v => v.X);
        var maxY = vertices.Max(v => v.Y);
        return (minX, minY, maxX, maxY);
    }

    public void SetSliceVisible(AdvancedSliceData slice, bool visible)
    {
        if (slice == null) return;
        slice.Visible = visible;
        _project.MarkDirty("advanced-output-slice-visible");
        BakeRevision++;
    }

    public bool SetInputRect(AdvancedSliceData slice, double x, double y, double width, double height)
    {
        if (slice == null) return false;
        slice.InputRect.X = Math.Clamp(x, 0, 1);
        slice.InputRect.Y = Math.Clamp(y, 0, 1);
        slice.InputRect.Width = Math.Clamp(width, 0.0001, 1 - slice.InputRect.X);
        slice.InputRect.Height = Math.Clamp(height, 0.0001, 1 - slice.InputRect.Y);
        _project.MarkDirty("advanced-output-input-rect");
        BakeRevision++;
        return true;
    }

    public bool SetOutputPoint(AdvancedSliceData slice, int pointIndex, double x, double y, bool snap = true)
    {
        if (slice == null || pointIndex < 0 || pointIndex >= 4) return false;
        var point = new AdvancedPoint { X = Math.Clamp(x, 0, 1), Y = Math.Clamp(y, 0, 1) };
        if (snap) point = SnapPoint(slice, pointIndex, point, Settings.SnapDistance);
        slice.OutputQuad[pointIndex] = point;
        _project.MarkDirty("advanced-output-output-quad");
        BakeRevision++;
        return true;
    }

    public void ToggleEditorMode() => EditorMode = EditorMode == AdvancedOutputEditorMode.InputSelection
        ? AdvancedOutputEditorMode.OutputTransformation
        : AdvancedOutputEditorMode.InputSelection;

    private AdvancedPoint SnapPoint(AdvancedSliceData slice, int pointIndex, AdvancedPoint point, double distance)
    {
        var candidates = new List<AdvancedPoint>();
        foreach (var screen in Settings.Screens)
            foreach (var other in screen.Slices)
                for (var i = 0; i < other.OutputQuad.Count; i++)
                    if (!ReferenceEquals(other, slice) || i != pointIndex) candidates.Add(other.OutputQuad[i]);
        return AdvancedOutputMath.Snap(point, candidates, Math.Clamp(distance, 0, 0.25));
    }

    private void Sanitize()
    {
        Settings.SnapDistance = Math.Clamp(Settings.SnapDistance, 0, 0.25);
        if (Settings.EditorMode != "input" && Settings.EditorMode != "output") Settings.EditorMode = "output";
        for (var screenIndex = Settings.Screens.Count - 1; screenIndex >= 0; screenIndex--)
        {
            var screen = Settings.Screens[screenIndex];
            screen.Width = Math.Clamp(screen.Width, 1, 16384);
            screen.Height = Math.Clamp(screen.Height, 1, 16384);
            screen.Slices ??= new List<AdvancedSliceData>();
            foreach (var slice in screen.Slices)
            {
                slice.InputRect ??= new AdvancedRect();
                slice.InputPolygon ??= new List<AdvancedPoint>();
                slice.OutputQuad = NormalizeQuad(slice.OutputQuad);
                slice.OutputMesh ??= new AdvancedMeshData();
                slice.Mask ??= new AdvancedMaskData();
                slice.Mask.Polygon ??= new List<AdvancedPoint>();
                slice.Mask.Feather = Math.Clamp(slice.Mask.Feather, 0.0, 1.0);
                foreach (var point in slice.Mask.Polygon)
                {
                    if (point == null) continue;
                    point.X = Math.Clamp(point.X, 0.0, 1.0);
                    point.Y = Math.Clamp(point.Y, 0.0, 1.0);
                }
                slice.ColorCorrection ??= new AdvancedColorCorrection();
                slice.Opacity = Math.Clamp(slice.Opacity, 0, 1);
                slice.InputRect.X = Math.Clamp(slice.InputRect.X, 0, 1);
                slice.InputRect.Y = Math.Clamp(slice.InputRect.Y, 0, 1);
                slice.InputRect.Width = Math.Clamp(slice.InputRect.Width, 0.0001, 1 - slice.InputRect.X);
                slice.InputRect.Height = Math.Clamp(slice.InputRect.Height, 0.0001, 1 - slice.InputRect.Y);
            }
        }
        SelectedScreenIndex = Math.Clamp(SelectedScreenIndex, 0, Math.Max(0, Settings.Screens.Count - 1));
        SelectedSliceIndex = Math.Clamp(SelectedSliceIndex, 0, Math.Max(0, SelectedScreen?.Slices.Count - 1 ?? 0));
    }

    private static List<AdvancedPoint> NormalizeQuad(List<AdvancedPoint>? points)
    {
        if (points == null || points.Count != 4) return AdvancedPoint.UnitSquare();
        return points.Select(p => new AdvancedPoint { X = Math.Clamp(p.X, 0, 1), Y = Math.Clamp(p.Y, 0, 1) }).ToList();
    }
}

public static class AdvancedOutputMath
{
    public static AdvancedPoint Snap(AdvancedPoint point, IEnumerable<AdvancedPoint> candidates, double distance)
    {
        var best = point;
        var bestDistance = distance * distance;
        foreach (var candidate in candidates)
        {
            var dx = candidate.X - point.X;
            var dy = candidate.Y - point.Y;
            var d = dx * dx + dy * dy;
            if (d <= bestDistance)
            {
                best = new AdvancedPoint { X = candidate.X, Y = candidate.Y };
                bestDistance = d;
            }
        }
        return best;
    }

    /// <summary>
    /// Returns inverse homography from normalized output quad (NDC) to input UV.
    /// The DLT below is fed with the correspondences swapped (output NDC as
    /// source, unit square as destination) so the solved matrix maps screen
    /// position -> texture coordinate — the direction the fragment shader
    /// needs. Solving the forward direction and inverting numerically is
    /// equivalent but this avoids a second 3x3 inversion.
    /// </summary>
    public static bool TryComputeInverseHomography(IReadOnlyList<AdvancedPoint> outputQuad, out float[] inverse)
    {
        inverse = new float[9];
        if (outputQuad.Count != 4) return false;
        var dst = new[] { (0d, 0d), (1d, 0d), (1d, 1d), (0d, 1d) };
        var matrix = new double[8, 9];
        for (var i = 0; i < 4; i++)
        {
            var u = outputQuad[i].X * 2 - 1;
            var v = 1 - outputQuad[i].Y * 2;
            var x = dst[i].Item1;
            var y = dst[i].Item2;
            var row = i * 2;
            matrix[row, 0] = u; matrix[row, 1] = v; matrix[row, 2] = 1;
            matrix[row, 6] = -u * x; matrix[row, 7] = -v * x; matrix[row, 8] = x;
            matrix[row + 1, 3] = u; matrix[row + 1, 4] = v; matrix[row + 1, 5] = 1;
            matrix[row + 1, 6] = -u * y; matrix[row + 1, 7] = -v * y; matrix[row + 1, 8] = y;
        }
        for (var col = 0; col < 8; col++)
        {
            var pivot = col;
            for (var row = col + 1; row < 8; row++)
                if (Math.Abs(matrix[row, col]) > Math.Abs(matrix[pivot, col])) pivot = row;
            if (Math.Abs(matrix[pivot, col]) < 1e-10) return false;
            if (pivot != col)
                for (var k = col; k < 9; k++) (matrix[col, k], matrix[pivot, k]) = (matrix[pivot, k], matrix[col, k]);
            var scale = matrix[col, col];
            for (var k = col; k < 9; k++) matrix[col, k] /= scale;
            for (var row = 0; row < 8; row++)
            {
                if (row == col) continue;
                var factor = matrix[row, col];
                for (var k = col; k < 9; k++) matrix[row, k] -= factor * matrix[col, k];
            }
        }
        inverse[0] = (float)matrix[0, 8]; inverse[1] = (float)matrix[1, 8]; inverse[2] = (float)matrix[2, 8];
        inverse[3] = (float)matrix[3, 8]; inverse[4] = (float)matrix[4, 8]; inverse[5] = (float)matrix[5, 8];
        inverse[6] = (float)matrix[6, 8]; inverse[7] = (float)matrix[7, 8]; inverse[8] = 1f;
        return true;
    }
}
