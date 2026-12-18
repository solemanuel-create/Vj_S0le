using System;
using Vj_S0le_0.Project;
using Xunit;

namespace Vj_S0le_0.Tests;

public class WallCalibrationTests
{
    [Fact]
    public void Identity_MapsCornersAndCenterWithoutFading()
    {
        var c = new WallCalibration();
        Assert.True(c.IsIdentity);
        Assert.Equal(new WallPoint(0, 0), c.Map(0, 0));
        Assert.Equal(new WallPoint(1, 1), c.Map(1, 1));
        Assert.Equal(new WallPoint(.5, .5), c.Map(.5, .5));
        Assert.Equal(1, c.Brightness(0, 0));
    }

    [Fact]
    public void CornerAndFade_AffectOnlySelectedArea()
    {
        var c = new WallCalibration().WithCorner(0, true, .2).WithFade(0, .2);
        Assert.Equal(new WallPoint(.2, 0), c.Map(0, 0));
        Assert.Equal(0, c.Brightness(0, .5));
        Assert.Equal(.5, c.Brightness(.1, .5), 6);
        Assert.Equal(1, c.Brightness(.5, .5));
        Assert.True(new WallCalibration().IsIdentity);
    }

    [Fact]
    public void InvalidValues_AreNormalizedAndFoldedCornersRejected()
    {
        var c = new WallCalibration { FadeLeft = double.NaN, FadeRight = 10 }.Normalize();
        Assert.Equal(0, c.FadeLeft);
        Assert.Equal(.45, c.FadeRight);
        var folded = new WallCalibration { TopLeft = new(.49, .49), TopRight = new(.51, 0) }.Normalize();
        Assert.Equal(new WallPoint(0, 0), folded.TopLeft);
        var original = new WallCalibration().WithCorner(1, true, .51).WithCorner(0, false, .49);
        Assert.Equal(original, original.WithCorner(0, true, .49));
    }

    [Fact]
    public void Crop_MapsSourceCoordinatesBeforeWarp()
    {
        var c = new WallCalibration().WithCrop(0, .4).WithCrop(3, .2);
        Assert.Equal(new WallPoint(.4, 0), c.TexturePoint(0, 0));
        var end = c.TexturePoint(1, 1);
        Assert.Equal(1, end.X, 6);
        Assert.Equal(.8, end.Y, 6);
        Assert.Equal(new WallPoint(0, 0), c.Map(0, 0));
        Assert.False(c.IsIdentity);
    }

    [Fact]
    public void ProjectRoundTrip_PreservesCalibration()
    {
        var doc = new ProjectDocument();
        doc.Wall.Calibrations.Add(new WallCalibration().WithCorner(0, true, .1).WithFade(2, .15));
        var restored = ProjectDocument.FromJson(doc.ToJson());
        Assert.Equal(doc.Wall.Calibrations[0], restored!.Wall.Calibrations[0]);
    }
}
