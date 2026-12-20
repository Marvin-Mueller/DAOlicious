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
}
