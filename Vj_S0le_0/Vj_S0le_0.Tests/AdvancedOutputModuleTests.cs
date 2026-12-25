using System;
using System.IO;
using Vj_S0le_0.Mapping;
using Vj_S0le_0.Project;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Coverage for the slice/screen CRUD and color-correction primitives behind
/// the // MAPPING CONTEXT TELAS/SLICES buttons and CORREÇÃO DE COR sliders.
/// </summary>
public class AdvancedOutputModuleTests : IDisposable
{
    private readonly string _dir;

    public AdvancedOutputModuleTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "vj-advout-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private AdvancedOutputModule Create()
    {
        var logger = new NullLogger();
        var project = new ProjectModule(logger, Path.Combine(_dir, "t.vjs0le.json"));
        project.Initialize();
        var module = new AdvancedOutputModule(project, logger);
        module.Initialize();
        return module;
    }

    [Fact]
    public void SelectScreen_ClampsSelection_AndResetsSlice()
    {
        var m = Create();
        m.AddScreen("A", "", 1920, 1080);
        m.AddScreen("B", "", 1920, 1080);
        m.AddSlice("s1");
        m.AddSlice("s2");
        m.SelectedSliceIndex = 1;

        m.SelectScreen(0);
        Assert.Equal(0, m.SelectedScreenIndex);
        Assert.Equal(0, m.SelectedSliceIndex);

        m.SelectScreen(1);
        Assert.Equal(1, m.SelectedScreenIndex);
        Assert.Equal("B", m.SelectedScreen!.Name);

        m.SelectScreen(99);
        Assert.Equal(1, m.SelectedScreenIndex);
    }

    [Fact]
    public void RemoveSlice_Removes_AndClampsSelection()
    {
        var m = Create();
        m.AddScreen("A", "", 1920, 1080);
        m.AddSlice("s1");
        m.AddSlice("s2");
        m.AddSlice("s3");
        m.SelectedSliceIndex = 2;

        Assert.True(m.RemoveSlice(0, 1));
        Assert.Equal(2, m.SelectedScreen!.Slices.Count);
        Assert.Equal("s3", m.SelectedSlice!.Name); // index 2 -> clamped to 1
        Assert.Equal(1, m.SelectedSliceIndex);

        Assert.False(m.RemoveSlice(0, 9));
        Assert.False(m.RemoveSlice(9, 0));
    }

    [Fact]
    public void RemoveScreen_RemovesSlices_AndClampsSelection()
    {
        var m = Create();
        m.AddScreen("A", "", 1920, 1080);
        m.AddSlice("a1");
        m.AddScreen("B", "", 1920, 1080);
        m.AddSlice("b1");
        m.AddSlice("b2");
        m.SelectScreen(1);
        m.SelectedSliceIndex = 1;

        Assert.True(m.RemoveScreen(0));
        Assert.Single(m.Settings.Screens);
        Assert.Equal(0, m.SelectedScreenIndex);
        Assert.Equal("b1", m.SelectedSlice!.Name);

        Assert.True(m.RemoveScreen(0));
        Assert.Empty(m.Settings.Screens);
        Assert.Equal(0, m.SelectedScreenIndex);
        Assert.False(m.RemoveScreen(0));
    }

    [Fact]
    public void SetSliceColorCorrection_SetsClamps_AndRejectsUnknown()
    {
        var m = Create();
        m.AddScreen("A", "", 1920, 1080);
        var slice = m.AddSlice("s1");

        Assert.True(m.SetSliceColorCorrection(slice, "brightness", 1.5));
        Assert.Equal(1.5, slice.ColorCorrection.Brightness);

        Assert.True(m.SetSliceColorCorrection(slice, "red", 9.0));
        Assert.Equal(4.0, slice.ColorCorrection.Red); // clamped to 0..4

        Assert.False(m.SetSliceColorCorrection(slice, "hue", 1.0));
        Assert.False(m.SetSliceColorCorrection(slice, "brightness", 1.5)); // no change -> false
        Assert.False(m.SetSliceColorCorrection(null!, "red", 1.0));
    }

    [Fact]
    public void SetSliceMaskPoint_IsolatedPerSlice()
    {
        var module = Create();
        module.AddScreen("A", "", 1920, 1080);
        var first = module.AddSlice("first");
        var second = module.AddSlice("second");
        module.SetSliceMaskEnabled(first, true);
        module.SetSliceMaskEnabled(second, true);

        Assert.True(module.SetSliceMaskPoint(first, 0, 0.2, 0.3));

        Assert.Equal(0.2, first.Mask!.Polygon[0].X, 6);
        Assert.Equal(0.3, first.Mask.Polygon[0].Y, 6);
        Assert.Equal(0.06, second.Mask!.Polygon[0].X, 6);
        Assert.Equal(0.06, second.Mask.Polygon[0].Y, 6);
    }
    [Fact]
    public void AddSlice_SelectsNewSlice_AndBumpsBakeRevision()
    {
        var m = Create();
        m.AddScreen("A", "", 1920, 1080);
        m.AddSlice("s1");
        var rev = m.BakeRevision;

        var slice = m.AddSlice("s2");
        Assert.Same(slice, m.SelectedSlice);
        Assert.Equal(rev + 1, m.BakeRevision);
    }
}
