using Vj_S0le_0.Render;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Locks the PREVIEW / COMPOSITION contract: preview is a non-committed
/// projection of the same render graph, never a second composition. The
/// renderer relies on this to decide which passes may run and which frames
/// the console monitor is allowed to publish.
/// </summary>
public class PreviewCompositionTests
{
    [Fact]
    public void CompositionViewportIsCommitted()
    {
        var vp = RenderViewport.Composition(7);
        Assert.Equal(RenderViewportKind.Composition, vp.Kind);
        Assert.True(vp.Committed);
        Assert.Equal(7u, vp.Fbo);
    }

    [Fact]
    public void PreviewViewportIsNeverCommitted()
    {
        // The committed flag is the only gate that permits side effects
        // (recorder, probes) — preview must never satisfy it, even if a caller
        // passes the composition FBO by mistake.
        var vp = RenderViewport.Preview(1);
        Assert.Equal(RenderViewportKind.Preview, vp.Kind);
        Assert.False(vp.Committed);
    }

    [Fact]
    public void ViewportsWithSameFboStayDistinguishable()
    {
        // Sharing an FBO is legal (the mirror reuses the composition texture);
        // the kind — not the attachment — is what tells them apart.
        var composition = RenderViewport.Composition(3);
        var preview = RenderViewport.Preview(3);
        Assert.NotEqual(composition, preview);
        Assert.NotEqual(composition.Kind, preview.Kind);
    }
}