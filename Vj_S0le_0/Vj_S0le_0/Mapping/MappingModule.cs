using System;
using System.Collections.Generic;
using System.Linq;
using Vj_S0le_0.Core;
using Vj_S0le_0.Media;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Mapping;

public sealed record MappingLayer(SurfaceData Data, IMediaSource Source);

public sealed class MappingModule : IModule
{
    private readonly ProjectModule _project;
    private readonly MediaModule _media;
    private readonly ILogger _logger;
    private readonly List<MappingLayer> _layers = new();

    public string Name => "Mapping";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }

    /// <summary>Resolved surfaces (media already opened through the MediaModule cache).</summary>
    public IReadOnlyList<MappingLayer> Layers => _layers;
    public IReadOnlyList<SurfaceData> Surfaces => _project.Current.Surfaces;
    public bool HasVisibleSurfaces => _layers.Any(l => l.Data.Visible && l.Data.Opacity > 0.001);

    public bool Editing { get; set; }
    public int SelectedIndex { get; set; }

    public MappingModule(ProjectModule project, MediaModule media, ILogger logger)
    {
        _project = project;
        _media = media;
        _logger = logger;
    }

    public void Initialize()
    {
        try
        {
            Rebuild();
            Health = ModuleHealth.Healthy;
            _logger.Info($"[Mapping] Ready: surfaces={_project.Current.Surfaces.Count} visible={HasVisibleSurfaces}");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[Mapping] Initialize failed", ex);
        }
    }

    public void Update(double deltaTime) { }

    public void Render() { }

    public void Shutdown()
    {
        _layers.Clear();
        _logger.Info("[Mapping] Shutdown");
    }

    /// <summary>Rebuilds the resolved list from the project document (after load/reload).</summary>
    public void Rebuild()
    {
        _layers.Clear();
        foreach (var surface in _project.Current.Surfaces)
        {
            if (string.IsNullOrWhiteSpace(surface.MediaUri)) continue;
            try
            {
                _layers.Add(new MappingLayer(surface, _media.Resolve(surface.MediaUri)));
            }
            catch (Exception ex)
            {
                Health = ModuleHealth.Degraded;
                LastError = ex.Message;
                _logger.Error($"[Mapping] Resolve failed: {surface.MediaUri}", ex);
            }
        }
        if (SelectedIndex >= _project.Current.Surfaces.Count)
            SelectedIndex = Math.Max(0, _project.Current.Surfaces.Count - 1);
    }

    public SurfaceData AddSurface(string name, string mediaUri, List<SurfaceCorner>? corners = null)
    {
        var surface = new SurfaceData
        {
            Name = name,
            MediaUri = mediaUri,
            Corners = corners ?? SurfaceCorner.UnitSquare()
        };
        _project.Current.Surfaces.Add(surface);
        _project.MarkDirty("surface-add");
        SelectedIndex = _project.Current.Surfaces.Count - 1;
        Rebuild();
        _logger.Info($"[Mapping] Surface added: {name} ({mediaUri}) total={_project.Current.Surfaces.Count}");
        return surface;
    }

    public bool SetCorner(int surfaceIndex, int cornerIndex, double x, double y)
    {
        var surfaces = _project.Current.Surfaces;
        if (surfaceIndex < 0 || surfaceIndex >= surfaces.Count) return false;
        if (cornerIndex < 0 || cornerIndex > 3) return false;

        var surface = surfaces[surfaceIndex];
        if (surface.Corners.Count != 4) surface.Corners = SurfaceCorner.UnitSquare();
        var oldX = surface.Corners[cornerIndex].X;
        var oldY = surface.Corners[cornerIndex].Y;
        surface.Corners[cornerIndex].X = Math.Clamp(x, 0.0, 1.0);
        surface.Corners[cornerIndex].Y = Math.Clamp(y, 0.0, 1.0);

        // Convexity guard (WATCHOUT-style): a corner drag that would make the
        // quad self-intersect (bowtie) is rejected — the corner stays at its
        // last valid position instead of producing an unrunnable mapping.
        if (IsSelfIntersecting(surface.Corners))
        {
            surface.Corners[cornerIndex].X = oldX;
            surface.Corners[cornerIndex].Y = oldY;
            return false;
        }
        _project.MarkDirty("surface-corner");
        return true;
    }

    private static bool IsSelfIntersecting(IReadOnlyList<SurfaceCorner> c)
    {
        // Non-adjacent edge pairs of a quad: (0-1)x(2-3) and (1-2)x(3-0).
        return SegmentsIntersect(c[0], c[1], c[2], c[3]) ||
               SegmentsIntersect(c[1], c[2], c[3], c[0]);
    }

    private static double Cross(SurfaceCorner a, SurfaceCorner b, SurfaceCorner c)
        => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

    private static bool SegmentsIntersect(SurfaceCorner a, SurfaceCorner b, SurfaceCorner c, SurfaceCorner d)
    {
        var d1 = Cross(c, d, a);
        var d2 = Cross(c, d, b);
        var d3 = Cross(a, b, c);
        var d4 = Cross(a, b, d);
        return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) &&
               ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
    }

    public void SetMaskMode(int surfaceIndex, string mode)
    {
        var surfaces = _project.Current.Surfaces;
        if (surfaceIndex < 0 || surfaceIndex >= surfaces.Count) return;
        var surface = surfaces[surfaceIndex];
        surface.MaskMode = mode;
        var isFullFrame = surface.MaskLeft <= 0.0 && surface.MaskTop <= 0.0 &&
                          surface.MaskRight >= 1.0 && surface.MaskBottom >= 1.0;
        if (mode != "none" && isFullFrame)
        {
            surface.MaskLeft = 0.1;
            surface.MaskTop = 0.1;
            surface.MaskRight = 0.9;
            surface.MaskBottom = 0.9;
        }
        _project.MarkDirty("surface-mask");
    }

    public void SetVisible(int surfaceIndex, bool visible)
    {
        var surfaces = _project.Current.Surfaces;
        if (surfaceIndex < 0 || surfaceIndex >= surfaces.Count) return;
        surfaces[surfaceIndex].Visible = visible;
        _project.MarkDirty("surface-visible");
    }

    public void SetOpacity(int surfaceIndex, double opacity)
    {
        var surfaces = _project.Current.Surfaces;
        if (surfaceIndex < 0 || surfaceIndex >= surfaces.Count) return;
        surfaces[surfaceIndex].Opacity = Math.Clamp(opacity, 0.0, 1.0);
        _project.MarkDirty("surface-opacity");
    }

    public bool RemoveSurface(int surfaceIndex)
    {
        var surfaces = _project.Current.Surfaces;
        if (surfaceIndex < 0 || surfaceIndex >= surfaces.Count) return false;
        surfaces.RemoveAt(surfaceIndex);
        _project.MarkDirty("surface-remove");
        Rebuild();
        return true;
    }

    public void ClearSurfaces()
    {
        if (_project.Current.Surfaces.Count == 0) return;
        _project.Current.Surfaces.Clear();
        SelectedIndex = 0;
        _project.MarkDirty("surface-clear");
        Rebuild();
    }
}
