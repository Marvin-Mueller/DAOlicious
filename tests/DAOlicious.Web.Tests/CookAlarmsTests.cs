using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Which cooking timers the native app hands to the system (docs/plans/native-app.md, 18c-4e).</summary>
public sealed class CookAlarmsTests
{
    private const long Now = 1_000_000;
    private static readonly CookAlarm Pasta = new("1", "Pasta", Now + 60_000, "/recipe/1/cook#schritt-2");
    private static readonly CookAlarm Sauce = new("2", "Sauce", Now + 120_000, "/recipe/1/cook#schritt-3");

    [Fact]
    public void ANewTimer_IsSet_AndTheOthersStay()
    {
        var changes = CookAlarms.Plan([Pasta], [Pasta, Sauce], Now);

        Assert.Empty(changes.Cancel);
        Assert.Equal([Sauce], changes.Set);
        Assert.Equal([Pasta, Sauce], changes.Known);
    }

    [Fact]
    public void ACancelledTimer_NoLongerRings()
    {
        var changes = CookAlarms.Plan([Pasta, Sauce], [Sauce], Now);

        Assert.Equal(["1"], changes.Cancel);
        Assert.Empty(changes.Set);
        Assert.Equal([Sauce], changes.Known);
    }

    [Fact]
    public void AnotherMinute_ReplacesTheAlarm()
    {
        var longer = Pasta with { End = Pasta.End + 60_000 };

        var changes = CookAlarms.Plan([Pasta], [longer], Now);

        Assert.Equal(["1"], changes.Cancel);
        Assert.Equal([longer], changes.Set);
        Assert.Equal([longer], changes.Known);
    }

    [Fact]
    public void ATimerThatRangInTheBackground_KeepsItsNotificationUntilThePageHasRung()
    {
        var after = Pasta.End + 1;

        var stillOpen = CookAlarms.Plan([Pasta], [Pasta], after);
        var seen = CookAlarms.Plan(stillOpen.Known, [], after);

        Assert.Empty(stillOpen.Cancel);
        Assert.Empty(stillOpen.Set);
        Assert.Equal(["1"], seen.Cancel);
    }

    [Fact]
    public void ATimerAlreadyOver_IsNotSet()
    {
        var changes = CookAlarms.Plan([], [Pasta], Pasta.End);

        Assert.Empty(changes.Set);
        Assert.Empty(changes.Known);
    }

    [Theory]
    [InlineData("/recipe/1", true)]
    [InlineData("/recipe/1/cook#schritt-2", true)]
    [InlineData("/recipe/1/why/1", false)]
    [InlineData("/week", false)]
    [InlineData("/", false)]
    [InlineData(null, false)]
    public void OnlyPagesWithTimers_RingThemselves(string? path, bool rings) => Assert.Equal(rings, CookAlarms.RingsItself(path));

    [Fact]
    public void AList_SurvivesWritingAndReading() =>
        Assert.Equal([Pasta, Sauce], CookAlarms.Read(CookAlarms.Write([Pasta, Sauce])));

    [Fact]
    public void ThePagesList_IsRead() =>
        Assert.Equal([Pasta], CookAlarms.Read($$"""[{"id":"1","label":"Pasta","end":{{Pasta.End}},"url":"/recipe/1/cook#schritt-2"}]"""));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[{\"id\":")]
    [InlineData("[{\"id\":\"1\"}]")]
    public void AnUnreadableList_IsEmpty(string? json) => Assert.Empty(CookAlarms.Read(json));
}
