using System;
using Vj_S0le_0.Project;
using Vj_S0le_0.Scheduler;
using Xunit;

namespace Vj_S0le_0.Tests;

public class SchedulerModuleTests
{
    // 2026-12-10 é quinta-feira.
    private static readonly DateTimeOffset Thu = new(2026, 12, 10, 8, 30, 0, TimeSpan.FromHours(-3));

    [Fact]
    public void IsDue_MatchesMinuteAndDay()
    {
        var item = new SchedulerItem { Time = "08:30", Days = 16 }; // sex=16? nao — qui=8
        item.Days = 8; // quinta
        Assert.True(SchedulerModule.IsDue(item, Thu));
        Assert.False(SchedulerModule.IsDue(item, Thu.AddMinutes(1)));
        Assert.False(SchedulerModule.IsDue(item, Thu.AddDays(1))); // sexta, dia nao marcado
    }

    [Fact]
    public void IsDue_WeeklyMask()
    {
        var item = new SchedulerItem { Time = "08:30", Days = 1 | 64 }; // seg + dom
        Assert.False(SchedulerModule.IsDue(item, Thu));
        var mon = new DateTimeOffset(2026, 12, 7, 8, 30, 0, TimeSpan.FromHours(-3)); // segunda
        Assert.True(SchedulerModule.IsDue(item, mon));
        var sun = new DateTimeOffset(2026, 12, 13, 8, 30, 0, TimeSpan.FromHours(-3)); // domingo
        Assert.True(SchedulerModule.IsDue(item, sun));
    }

    [Fact]
    public void IsDue_BadTimeNeverFires()
    {
        var item = new SchedulerItem { Time = "25:99", Days = 127 };
        Assert.False(SchedulerModule.IsDue(item, Thu));
        item.Time = "";
        Assert.False(SchedulerModule.IsDue(item, Thu));
    }

    [Fact]
    public void NextFire_SkipsUnmarkedDays()
    {
        var item = new SchedulerItem { Time = "08:30", Days = 8 }; // só quinta
        var after = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.FromHours(-3)); // qui 09:00
        var next = SchedulerModule.NextFire(item, after);
        Assert.Equal(new DateTimeOffset(2026, 12, 17, 8, 30, 0, TimeSpan.FromHours(-3)), next);
    }

    [Fact]
    public void NextFire_SameDayIfStillAhead()
    {
        var item = new SchedulerItem { Time = "18:00", Days = 127 };
        var next = SchedulerModule.NextFire(item, Thu);
        Assert.Equal(new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.FromHours(-3)), next);
    }
}
