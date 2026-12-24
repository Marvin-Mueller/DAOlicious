using DAOlicious.Web.Operations;
using Microsoft.AspNetCore.Http;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Server time per page area for <c>/ops/status</c>: pages are grouped by their first path
/// segment, static files and probes are left out, and the numbers stay bounded.
/// </summary>
public sealed class RequestTimingsTests
{
    [Theory]
    [InlineData("/", "/")]
    [InlineData("", "/")]
    [InlineData("/recipe/green-risotto", "/recipe")]
    [InlineData("/Shopping", "/shopping")]
    [InlineData("/week/", "/week")]
    [InlineData("/healthz", null)]
    [InlineData("/ops/status", null)]
    [InlineData("/DAOlicious.Web.styles.css", null)]
    [InlineData("/_framework/blazor.web.js", null)]
    [InlineData("/recipe-images/a.jpg", null)]
    [InlineData("/fonts/x.woff2", null)]
    public void AreaIsTheFirstSegmentOfAPage(string path, string? expected) =>
        Assert.Equal(expected, RequestTimings.AreaOf(new PathString(string.IsNullOrEmpty(path) ? null : path)));

    [Fact]
    public void ReportsMedianP95AndMaxPerArea_SlowestFirst()
    {
        var timings = new RequestTimings(TimeProvider.System);
        for (var ms = 1; ms <= 100; ms++)
        {
            timings.Record("/", TimeSpan.FromMilliseconds(ms), 200);
        }

        timings.Record("/week", TimeSpan.FromMilliseconds(500), 200);

        var areas = timings.Areas();
        Assert.Equal("/week", areas[0].Area);
        var home = areas.Single(a => a.Area == "/");
        Assert.Equal(100, home.Count);
        Assert.Equal(50, home.MedianMs);
        Assert.Equal(95, home.P95Ms);
        Assert.Equal(100, home.MaxMs);
    }

    [Fact]
    public void KeepsOnlyTheLastRequestsPerArea()
    {
        var timings = new RequestTimings(TimeProvider.System);
        for (var i = 0; i < RequestTimings.PerArea; i++)
        {
            timings.Record("/", TimeSpan.FromSeconds(5), 200);
        }

        for (var i = 0; i < RequestTimings.PerArea; i++)
        {
            timings.Record("/", TimeSpan.FromMilliseconds(10), 200);
        }

        var home = Assert.Single(timings.Areas());
        Assert.Equal(RequestTimings.PerArea, home.Count);
        Assert.Equal(10, home.MaxMs);
    }

    [Fact]
    public void ListsSlowRequests_NewestFirst_AndBoundsTheAreas()
    {
        var timings = new RequestTimings(TimeProvider.System);
        timings.Record("/recipe", TimeSpan.FromMilliseconds(999), 200);
        timings.Record("/recipe", TimeSpan.FromSeconds(2), 200);
        timings.Record("/shopping", TimeSpan.FromSeconds(3), 500);
        for (var i = 0; i < 100; i++)
        {
            timings.Record("/made-up-" + i, TimeSpan.FromMilliseconds(1), 404);
        }

        var slow = timings.Slow();
        Assert.Equal(["/shopping", "/recipe"], slow.Select(s => s.Area));
        Assert.Equal(500, slow[0].Status);
        Assert.True(timings.Areas().Count <= 40);
    }

    [Fact]
    public void RemembersWhenTheLastPageWasServed()
    {
        var timings = new RequestTimings(TimeProvider.System);
        Assert.Null(timings.LastRequestAt);
        var before = DateTimeOffset.UtcNow;

        timings.Record("/", TimeSpan.FromMilliseconds(5), 200);

        Assert.True(timings.LastRequestAt >= before);
    }

    [Theory]
    [InlineData("/sign-in", 200)]
    [InlineData("/shopping", 302)]
    [InlineData("/recipe", 404)]
    public void SignInAndRedirectsAreNoUse(string area, int status)
    {
        var timings = new RequestTimings(TimeProvider.System);
        timings.Record(area, TimeSpan.FromMilliseconds(5), status);
        Assert.Null(timings.LastRequestAt);
    }

    [Fact]
    public void LiveStreamsCountAsUseButAreNotTimed()
    {
        var timings = new RequestTimings(TimeProvider.System);
        var stream = new DefaultHttpContext().Response;
        stream.ContentType = "text/event-stream";
        var page = new DefaultHttpContext().Response;
        page.ContentType = "text/html; charset=utf-8";

        timings.MarkUse("/shopping", 200);

        Assert.True(RequestTimings.IsStream(stream));
        Assert.False(RequestTimings.IsStream(page));
        Assert.True(timings.LastRequestAt.HasValue);
        Assert.Empty(timings.Areas());
        Assert.Empty(timings.Slow());
    }

    [Fact]
    public void StreamsOfAutomatedChecksAreNoUse()
    {
        var timings = new RequestTimings(TimeProvider.System);
        timings.MarkUse("/shopping", 200, byPerson: false);
        Assert.Null(timings.LastRequestAt);
    }
}
