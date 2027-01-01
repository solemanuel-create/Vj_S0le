using System;
using Vj_S0le_0;
using Xunit;

namespace Vj_S0le_0.Tests;

public class UiSyncStateTests
{
    [Fact]
    public void Initially_NoAreaIsActive()
    {
        var sync = new UiSyncState();
        foreach (var area in Enum.GetValues<UiSyncArea>())
            Assert.False(sync.IsActive(area));
    }

    [Fact]
    public void Begin_ActivatesOnlyTheRequestedArea()
    {
        var sync = new UiSyncState();
        using (sync.Begin(UiSyncArea.Audio))
        {
            Assert.True(sync.IsActive(UiSyncArea.Audio));
            Assert.False(sync.IsActive(UiSyncArea.Console));
            Assert.False(sync.IsActive(UiSyncArea.Lighting));
        }
        Assert.False(sync.IsActive(UiSyncArea.Audio));
    }

    [Fact]
    public void NestedBegin_UsesDepthCounter()
    {
        var sync = new UiSyncState();
        var outer = sync.Begin(UiSyncArea.Console);
        try
        {
            using (sync.Begin(UiSyncArea.Console))
                Assert.True(sync.IsActive(UiSyncArea.Console));
            Assert.True(sync.IsActive(UiSyncArea.Console));
        }
        finally
        {
            outer.Dispose();
        }
        Assert.False(sync.IsActive(UiSyncArea.Console));
    }

    [Fact]
    public void Dispose_IsIdempotent()
    {
        var sync = new UiSyncState();
        var outer = sync.Begin(UiSyncArea.Osc);
        using (sync.Begin(UiSyncArea.Osc))
        {
            outer.Dispose();
            outer.Dispose();
            Assert.True(sync.IsActive(UiSyncArea.Osc));
        }
        Assert.False(sync.IsActive(UiSyncArea.Osc));
    }

    [Fact]
    public void EarlyReturnInsideUsing_StillReleasesGuard()
    {
        var sync = new UiSyncState();
        Run(sync, earlyReturn: true);
        Assert.False(sync.IsActive(UiSyncArea.Scheduler));

        static void Run(UiSyncState s, bool earlyReturn)
        {
            using (s.Begin(UiSyncArea.Scheduler))
            {
                if (earlyReturn) return;
                s.IsActive(UiSyncArea.Scheduler);
            }
        }
    }

    [Fact]
    public void AccessToIsActive_DoesNotOpenGuard()
    {
        var sync = new UiSyncState();
        Assert.False(sync.IsActive(UiSyncArea.ProgramOut));
        Assert.False(sync.IsActive(UiSyncArea.ProgramOut));
    }
}
