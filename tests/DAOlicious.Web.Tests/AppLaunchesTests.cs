using DAOlicious.Web.Operations;

namespace DAOlicious.Web.Tests;

/// <summary>Openings of the installed app for <c>/ops/status</c>: newest first, bounded, broken readings left out.</summary>
public sealed class AppLaunchesTests
{
    [Fact]
    public void KeepsTheNewestOpeningsFirstAndAtMostTheLimit()
    {
        var time = new Clock(new DateTimeOffset(2026, 12, 22, 6, 0, 0, TimeSpan.Zero));
        var launches = new AppLaunches(time);
        for (var i = 1; i <= AppLaunches.Kept + 5; i++)
        {
            time.Now += TimeSpan.FromMinutes(1);
            launches.Record("/", new LaunchReport(i, null, null, "navigate"));
        }

        var recent = launches.Recent();
        Assert.Equal(AppLaunches.Kept, recent.Count);
        Assert.Equal(AppLaunches.Kept + 5, recent[0].Ttfb);
        Assert.Equal(time.GetUtcNow(), recent[0].At);
    }

    [Fact]
    public void BrokenTimesCountAsNotMeasuredAndAnUnknownTypeIsDropped()
    {
        var launches = new AppLaunches(TimeProvider.System);
        launches.Record("/", new LaunchReport(-1, double.NaN, 500_000, "navigate"));
        launches.Record("/week", new LaunchReport(812.4, -5, 1200, "prerender"));

        var only = Assert.Single(launches.Recent());
        Assert.Equal("/week", only.Area);
        Assert.Equal(812, only.Ttfb);
        Assert.Null(only.Fcp);
        Assert.Null(only.Type);
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
