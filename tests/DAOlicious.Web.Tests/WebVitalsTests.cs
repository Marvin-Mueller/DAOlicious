using DAOlicious.Web.Operations;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Browser measures per area for <c>/ops/status</c>: 75th percentile and worst per measure,
/// broken readings left out, memory bounded.
/// </summary>
public sealed class WebVitalsTests
{
    [Fact]
    public void ReportsThe75thPercentileAndTheWorst_SlowestLcpFirst()
    {
        var vitals = new WebVitals();
        for (var ms = 1; ms <= 100; ms++)
        {
            vitals.Record("/", ms * 10, null, null);
        }

        vitals.Record("/week", 5000, 120, 0.25);

        var areas = vitals.Areas();
        Assert.Equal("/week", areas[0].Area);
        var home = areas.Single(a => a.Area == "/");
        Assert.Equal(new MeasureStats(100, 750, 1000), home.Lcp);
        Assert.Null(home.Inp);
        Assert.Null(home.Cls);
        Assert.Equal(0.25, areas[0].Cls!.P75);
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(600_000.0)]
    public void ABrokenReadingCountsAsNotMeasured(double lcp)
    {
        var vitals = new WebVitals();
        vitals.Record("/", lcp, 80, null);
        vitals.Record("/week", lcp, null, null);

        var home = Assert.Single(vitals.Areas());
        Assert.Null(home.Lcp);
        Assert.Equal(80, home.Inp!.Max);
    }

    [Theory]
    [InlineData(WebVitals.MinViews, 2501.0, true)]
    [InlineData(WebVitals.MinViews, 2500.0, false)]
    [InlineData(WebVitals.MinViews - 1, 9000.0, false)]
    public void AnAreaIsSlowOverTheLimitWithEnoughViews(int views, double lcp, bool slow)
    {
        var vitals = new WebVitals();
        Repeat(vitals, views, "/week", lcp, null);

        Assert.Equal(slow ? [new SlowVital("/week", "lcp", lcp, 2500, views)] : [], vitals.Slow());
    }

    [Fact]
    public void TwoSlowViewsAmongTenDoNotMakeAnAreaSlow()
    {
        var vitals = new WebVitals();
        Repeat(vitals, 8, "/", 900, 60);
        Repeat(vitals, 2, "/", 12_000, 900);

        Assert.Empty(vitals.Slow());
    }

    [Fact]
    public void SlowListsBothMeasures_FurthestOverItsLimitFirst()
    {
        var vitals = new WebVitals();
        Repeat(vitals, 10, "/", 3000, 100);
        Repeat(vitals, 10, "/shopping", 2600, 600);

        Assert.Equal(["/shopping inp", "/ lcp", "/shopping lcp"], vitals.Slow().Select(s => $"{s.Area} {s.Measure}"));
    }

    [Fact]
    public void KeepsOnlyTheLastReadingsPerArea()
    {
        var vitals = new WebVitals();
        for (var i = 0; i < WebVitals.PerArea; i++)
        {
            vitals.Record("/", 9000, null, null);
        }

        for (var i = 0; i < WebVitals.PerArea; i++)
        {
            vitals.Record("/", 100, null, null);
        }

        Assert.Equal(new MeasureStats(WebVitals.PerArea, 100, 100), vitals.Areas().Single().Lcp);
    }

    [Fact]
    public void BoundsTheNumberOfAreas()
    {
        var vitals = new WebVitals();
        for (var i = 0; i < 100; i++)
        {
            vitals.Record($"/made-up-{i}", 100, null, null);
        }

        Assert.InRange(vitals.Areas().Count, 1, 40);
    }

    private static void Repeat(WebVitals vitals, int views, string area, double? lcp, double? inp)
    {
        for (var i = 0; i < views; i++)
        {
            vitals.Record(area, lcp, inp, null);
        }
    }
}
