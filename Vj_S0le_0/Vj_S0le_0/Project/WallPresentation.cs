namespace Vj_S0le_0.Project;

public readonly record struct WallPresentation(bool Mosaic, bool External)
{
    public WallPresentation ToggleMosaic(bool hasTarget)
        => new(!Mosaic, External || (!Mosaic && hasTarget));

    public WallPresentation ToggleFullscreen() => new(Mosaic, !External);
}
