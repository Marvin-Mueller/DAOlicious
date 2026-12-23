using DAOlicious.Web.Operations;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Browser measures per area for <c>/ops/status</c>: 75th percentile and worst per measure,
/// broken readings left out, memory bounded, kept over a restart for a week.
/// </summary>
public sealed class WebVitalsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-vitals-" + Guid.NewGuid().ToString("N"));
    private readonly ManualTimeProvider _clock = new();

    private string FilePath => Path.Combine(_dir, "ops", "vitals.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void ReportsThe75thPercentileAndTheWorst_SlowestLcpFirst()
    {
        var vitals = New();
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
        var vitals = New();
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
        var vitals = New();
        Repeat(vitals, views, "/week", lcp, null);

        Assert.Equal(slow ? [new SlowVital("/week", "lcp", lcp, 2500, views)] : [], vitals.Slow());
    }

    [Fact]
    public void TwoSlowViewsAmongTenDoNotMakeAnAreaSlow()
    {
        var vitals = New();
        Repeat(vitals, 8, "/", 900, 60);
        Repeat(vitals, 2, "/", 12_000, 900);

        Assert.Empty(vitals.Slow());
    }

    [Fact]
    public void OnlyTheNewestViewsDecide_SoAPageMadeFasterLeavesTheList()
    {
        var vitals = New();
        Repeat(vitals, 30, "/week", 4000, null);
        Repeat(vitals, 10, "/week", 900, null);
        Assert.Equal(new SlowVital("/week", "lcp", 4000, 2500, WebVitals.JudgedViews), Assert.Single(vitals.Slow()));

        Repeat(vitals, 5, "/week", 900, null);

        Assert.Empty(vitals.Slow());
        Assert.Equal(45, vitals.Areas().Single().Lcp!.Count);
    }

    [Fact]
    public void OldReadingsLeaveTheFileWhenTheAppStarts()
    {
        New().Record("/week", 3000, null, null);
        _clock.Advance(TimeSpan.FromDays(WebVitals.DaysKept));

        _ = New();

        Assert.Equal("{}", File.ReadAllText(FilePath));
    }

    [Fact]
    public void SlowListsBothMeasures_FurthestOverItsLimitFirst()
    {
        var vitals = New();
        Repeat(vitals, 10, "/", 3000, 100);
        Repeat(vitals, 10, "/shopping", 2600, 600);

        Assert.Equal(["/shopping inp", "/ lcp", "/shopping lcp"], vitals.Slow().Select(s => $"{s.Area} {s.Measure}"));
    }

    [Fact]
    public void KeepsOnlyTheLastReadingsPerArea()
    {
        var vitals = New();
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
        var vitals = New();
        for (var i = 0; i < 100; i++)
        {
            vitals.Record($"/made-up-{i}", 100, null, null);
        }

        Assert.InRange(vitals.Areas().Count, 1, 40);
    }

    [Fact]
    public void ReadingsSurviveARestart()
    {
        Repeat(New(), WebVitals.MinViews - 1, "/week", 3000, 90);
        New().Record("/week", 3000, null, 0.1, cold: true);
        var vitals = New();
        Assert.Empty(vitals.Slow());

        vitals.Record("/week", 3000, null, null);

        Assert.Equal([new SlowVital("/week", "lcp", 3000, 2500, WebVitals.MinViews)], New().Slow());
        var week = Assert.Single(New().Areas());
        Assert.Equal(new MeasureStats(9, 90, 90), week.Inp);
        Assert.Equal(new MeasureStats(1, 0.1, 0.1), week.Cls);
        Assert.Equal(new MeasureStats(1, 3000, 3000), week.ColdLcp);
    }

    [Fact]
    public void LoadsThatWaitedForTheMachineNeverMakeAnAreaSlow()
    {
        var vitals = New();
        for (var i = 0; i < 20; i++)
        {
            vitals.Record("/week", 9000, 300, null, cold: true);
        }

        var week = Assert.Single(vitals.Areas());
        Assert.Null(week.Lcp);
        Assert.Equal(20, week.ColdLcp!.Count);
        // A slow tap is the page's own, whatever the load waited for.
        Assert.Equal("inp", Assert.Single(vitals.Slow()).Measure);
    }

    [Fact]
    public void AReadingCountsForAWeek()
    {
        var vitals = New();
        vitals.Record("/week", 3000, null, null);
        _clock.Advance(TimeSpan.FromDays(WebVitals.DaysKept - 1));
        vitals.Record("/", 500, null, null);
        Assert.Equal(["/week", "/"], vitals.Areas().Select(a => a.Area));

        _clock.Advance(TimeSpan.FromDays(1));

        Assert.Equal("/", Assert.Single(vitals.Areas()).Area);
        Assert.Equal("/", Assert.Single(New().Areas()).Area);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""{"/week":null}""")]
    [InlineData("""{"/week":{"lcp":null}}""")]
    [InlineData("""{"/week":{"lcp":[{"day":"soon","value":1}]}}""")]
    public void ABrokenFileStartsEmpty(string content)
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, content);
        var vitals = New();
        Assert.Empty(vitals.Areas());

        vitals.Record("/week", 100, null, null);

        Assert.Equal(100, Assert.Single(New().Areas()).Lcp!.Max);
    }

    [Fact]
    public void AFolderThatCannotBeWrittenKeepsTheReadingsInMemory()
    {
        _ = Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "ops"), "a file where the folder should be");
        var vitals = New();
        vitals.Record("/week", 100, null, null);

        _ = Assert.Single(vitals.Areas());
    }

    private WebVitals New() => new(FilePath, _clock);

    private static void Repeat(WebVitals vitals, int views, string area, double? lcp, double? inp)
    {
        for (var i = 0; i < views; i++)
        {
            vitals.Record(area, lcp, inp, null);
        }
    }
}
