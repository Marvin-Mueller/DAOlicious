using DAOlicious.Web.Operations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Use counts per route and month for <c>/ops/status</c>: templates instead of paths, a
/// year kept, bounded, saved to disk and back, and a broken file never stops the app.
/// </summary>
public sealed class UsageCountersTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-usage-" + Guid.NewGuid().ToString("N"));
    private readonly Clock _clock = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));

    private string FilePath => Path.Combine(_dir, "ops", "usage.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Theory]
    [InlineData("get", "/recipes/{id}", "GET /recipes/{id}")]
    [InlineData("POST", "week/plan", "POST /week/plan")]
    [InlineData("GET", "/", "GET /")]
    public void KeyIsMethodAndTemplate(string method, string template, string expected) =>
        Assert.Equal(expected, UsageCounters.KeyOf(method, RoutePatternFactory.Parse(template)));

    [Theory]
    [InlineData("/week?day=2026-12-20", true)]
    [InlineData("https://daolicious.fly.dev/week", true)]
    [InlineData("/sign-in?back=%2Fweek%2Fplan", false)]
    [InlineData("/sign-in", false)]
    [InlineData("https://daolicious.fly.dev/sign-in?back=%2Fweek", false)]
    [InlineData("/invite/abc?x=1", false)]
    public void ARedirectedPost_CountsUnlessItSendsThePersonToSignIn(string location, bool counted)
    {
        var counters = new UsageCounters(FilePath, _clock);
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Response.StatusCode = StatusCodes.Status302Found;
        context.Response.Headers.Location = location;
        context.SetEndpoint(new RouteEndpoint(_ => Task.CompletedTask, RoutePatternFactory.Parse("/week/plan"), 0, null, null));

        UsageCounting.Count(counters, context, "/week", byPerson: true);

        Assert.Equal(counted ? 1 : 0, counters.Months().SelectMany(m => m.Counts).Sum(c => c.Count));
    }

    [Fact]
    public void CountsPerMonth_MostUsedFirst_NewestMonthFirst()
    {
        var counters = new UsageCounters(FilePath, _clock);
        counters.Record("GET /week");
        _clock.Now = _clock.Now.AddMonths(1);
        counters.Record("GET /recipes");
        counters.Record("POST /week/plan");
        counters.Record("POST /week/plan");

        var months = counters.Months();
        Assert.Equal(["2027-01", "2026-12"], months.Select(m => m.Month));
        Assert.Equal(3, months[0].Total);
        Assert.Equal(new UsageCount("POST /week/plan", 2), months[0].Counts[0]);
        Assert.Equal(new UsageCount("GET /week", 1), months[1].Counts.Single());
    }

    [Fact]
    public void KeepsAYearAndBoundsTheKeys()
    {
        var counters = new UsageCounters(FilePath, _clock);
        for (var i = 0; i < UsageCounters.MonthsKept + 2; i++)
        {
            counters.Record("GET /week");
            _clock.Now = _clock.Now.AddMonths(1);
        }

        Assert.Equal(UsageCounters.MonthsKept, counters.Months().Count);

        for (var i = 0; i < UsageCounters.MaxKeysPerMonth + 5; i++)
        {
            counters.Record($"GET /made-up-{i}");
        }

        Assert.Equal(UsageCounters.MaxKeysPerMonth, counters.Months()[0].Counts.Count);
    }

    [Fact]
    public void SavesAfterTheIntervalAndOnFlush_AndLoadsItBack()
    {
        var counters = new UsageCounters(FilePath, _clock);
        counters.Record("GET /week");
        Assert.False(File.Exists(FilePath));

        _clock.Now += UsageCounters.SaveEvery;
        counters.Record("GET /week");
        Assert.True(File.Exists(FilePath));

        counters.Record("GET /recipes");
        counters.Flush();

        var reloaded = new UsageCounters(FilePath, _clock);
        var month = reloaded.Months().Single();
        Assert.Equal(3, month.Total);
        Assert.Equal(2, month.Counts.Single(c => c.Key == "GET /week").Count);
    }

    [Fact]
    public void ABrokenFileStartsFromZero()
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "{ not json");

        var counters = new UsageCounters(FilePath, _clock);
        Assert.Empty(counters.Months());
        counters.Record("GET /week");
        counters.Flush();
        _ = Assert.Single(new UsageCounters(FilePath, _clock).Months());
    }

    [Fact]
    public void AMonthWithoutCountsIsSkipped()
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, """{"2026-11": null, "2026-12": {"GET /week": 3}}""");

        var month = Assert.Single(new UsageCounters(FilePath, _clock).Months());
        Assert.Equal(3, month.Total);
    }

    [Fact]
    public void NeverUsedListsKnownRoutesNoMonthCounted()
    {
        var counters = new UsageCounters(FilePath, _clock);
        counters.Record("GET /week");
        _clock.Now = _clock.Now.AddMonths(1);
        counters.Record("GET /recipes");

        Assert.Equal(
            ["GET /diary", "POST /week/plan"],
            counters.NeverUsed(["POST /week/plan", "GET /week", "GET /recipes", "GET /diary", "GET /diary"]));
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
