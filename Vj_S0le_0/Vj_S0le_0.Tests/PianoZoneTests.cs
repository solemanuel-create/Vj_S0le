using System.Linq;
using Vj_S0le_0.Piano;
using Xunit;

namespace Vj_S0le_0.Tests;

public class PianoZoneTests
{
    [Fact]
    public void SixZonesFollowScaleDegreesFromBottomLeft()
    {
        var scale = new[] { 0, 3, 5, 7, 10 };
        Assert.Equal(new[] { 36, 39, 41, 43, 46, 48 },
            Enumerable.Range(0, 6).Select(i => PianoModule.NoteForPad(36, scale, i)));
        Assert.Contains(PianoModule.GridPresets, g => g.X == 3 && g.Y == 2);
    }

    [Fact]
    public void NotesOutsideMidiRangeAreSilent()
    {
        Assert.Equal(127, PianoModule.NoteForPad(127, new[] { 0, 2 }, 0));
        Assert.Equal(-1, PianoModule.NoteForPad(127, new[] { 0, 2 }, 1));
        Assert.Equal(-1, PianoModule.NoteForPad(36, System.Array.Empty<int>(), 0));
        Assert.Equal(-1, PianoModule.NoteForPad(36, new[] { 0 }, -1));
    }
}
