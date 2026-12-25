using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.News;
using DAOlicious.Web.Operations;

namespace DAOlicious.Web.Tests;

/// <summary>A new household sees the core first and the rest joins by and by (ADR 0099): the rules, the store and the stores it reads.</summary>
public sealed class SettlingInTests : IDisposable
{
    private static readonly DateOnly Start = new(2026, 1, 5);

    private readonly TestDataDir _dir = new("dao-settling-");
    private readonly Clock _clock = new() { Now = new(2026, 1, 5, 12, 0, 0, TimeSpan.Zero) };

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }

        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    /// <summary>New stores each time: what counts is what is on disk.</summary>
    private HouseholdStores Home() => new("one", new HouseholdFolder(_dir), _clock);

    private static SettlingIn New => new(Start, []);

    private static SettlingTraces Cooked(int dishes) => new(dishes, []);

    private void OpenAppOnDay(int day)
    {
        _clock.Now = new(Start.AddDays(day), new(12, 0), TimeSpan.Zero);
        Home().Areas.Advance();
    }

    private void Cook(params string[] recipes)
    {
        foreach (var recipe in recipes)
        {
            _ = Home().Extras.SetTried(recipe, "standard", true, null, Start);
        }
    }

    [Fact]
    public void Rules_OnlyNameWhatIsNeitherCoreNorProtection()
    {
        // The list and eating out with its allergy card are there from the first moment.
        Assert.Null(SettlingRule.Of(FeatureArea.Shopping));
        Assert.Null(SettlingRule.Of(FeatureArea.EatingOut));
        Assert.Equal(Enum.GetValues<SettlingPart>(), SettlingRule.All.Select(r => r.Part).Order());
    }

    [Fact]
    public void FirstDay_BringsNothing_HoweverMuchWasCooked() =>
        Assert.Empty(New.Advance(Cooked(9), Start).Joined);

    [Theory]
    [InlineData(0, 6, null)]
    [InlineData(0, 7, SettlingPart.Diary)]
    [InlineData(1, 1, SettlingPart.Diary)]
    public void Diary_JoinsAfterADishOrAWeek(int dishes, int day, SettlingPart? expected) =>
        Assert.Equal(expected, New.Advance(Cooked(dishes), Start.AddDays(day)).NewOn(Start.AddDays(day)));

    [Fact]
    public void AtMostOnePartADay_JoinsByItself()
    {
        var first = New.Advance(Cooked(5), Start.AddDays(1));
        var again = first.Advance(Cooked(5), Start.AddDays(1));
        var next = again.Advance(Cooked(5), Start.AddDays(2));

        Assert.Same(first, again);
        Assert.Equal(["Diary", "WeekPlan"], next.Joined.Select(j => j.Part));
        Assert.Equal(SettlingPart.WeekPlan, next.NewOn(Start.AddDays(2)));
    }

    [Fact]
    public void WhatIsUsed_JoinsAtOnce_AndIsNotAnnounced()
    {
        var after = New.Advance(new(0, [SettlingPart.WeekPlan, SettlingPart.Pantry]), Start);

        Assert.False(after.Waits(FeatureArea.WeekPlan));
        Assert.False(after.Waits(SettlingPart.Pantry));
        Assert.Null(after.NewOn(Start));
    }

    [Fact]
    public void CostsAndAtHome_NeverJoinWithoutAnEntry()
    {
        var settling = New;
        for (var day = 1; day < 100; day++)
        {
            settling = settling.Advance(Cooked(50), Start.AddDays(day));
        }

        Assert.True(settling.Waits(SettlingPart.Budget));
        Assert.True(settling.Waits(SettlingPart.Pantry));
        Assert.False(settling.BringsMore);
    }

    [Fact]
    public void NewHousehold_StartsWithTheCore()
    {
        var choice = Home().Areas.Get();

        Assert.Equal([FeatureArea.Shopping, FeatureArea.EatingOut], choice.Shown);
        Assert.False(choice.Shows(SettlingPart.Pantry));
        Assert.False(choice.Shows(Tours.Plan));
    }

    [Fact]
    public void EveryStoredFile_MakesAHouseholdSettled()
    {
        foreach (var file in DataFiles.NextToProfiles.Except([FeatureAreaStore.FileName, "accounts.json"]))
        {
            _ = Directory.CreateDirectory(_dir);
            var path = Path.Combine(_dir, file);
            File.WriteAllText(path, "[]");

            Assert.Null(Home().Areas.Get().Settling);
            File.Delete(path);
        }
    }

    [Fact]
    public void ExistingHousehold_LosesNothing()
    {
        _ = Home().MealPlan.Add(Start, MealSlot.Dinner, "r1", "Reis", "alle", Start);

        OpenAppOnDay(0);

        Assert.Equal(FeatureAreaChoice.All, Home().Areas.Get().Shown);
        Assert.False(File.Exists(Path.Combine(_dir, FeatureAreaStore.FileName)));
    }

    [Fact]
    public void NamingThePerson_KeepsTheHouseholdNew()
    {
        _ = Home().People.Save(null, "Kim", IntoleranceSettings.Default);

        Assert.NotNull(Home().Areas.Get().Settling);
    }

    [Fact]
    public void FirstDays_FollowTheCooking()
    {
        OpenAppOnDay(0);
        Cook("r1");
        Assert.False(Home().Areas.Shows(FeatureArea.Diary));

        OpenAppOnDay(1);
        Assert.True(Home().Areas.Shows(FeatureArea.Diary));
        Assert.False(Home().Areas.Shows(FeatureArea.WeekPlan));

        Cook("r1", "r2", "r3");
        OpenAppOnDay(2);
        Assert.True(Home().Areas.Shows(FeatureArea.WeekPlan));
    }

    [Fact]
    public void AnEntry_ShowsItsPartAtOnce_AndItStaysWithoutIt()
    {
        OpenAppOnDay(0);
        var home = Home();
        _ = home.MealPlan.Add(Start, MealSlot.Dinner, "r1", "Reis", "alle", Start);
        Assert.True(home.Areas.Shows(FeatureArea.WeekPlan));

        OpenAppOnDay(0);
        home = Home();
        home.MealPlan.Remove(Assert.Single(home.MealPlan.GetAll()).Id, Start);

        Assert.True(Home().Areas.Shows(FeatureArea.WeekPlan));
    }

    [Fact]
    public void Switches_BringAPartIn_AndLeaveTheOthersWaiting()
    {
        OpenAppOnDay(0);

        // The settings page sends what is on: the core, and the diary just switched on.
        Home().Areas.Save(FeatureAreaChoice.With([FeatureArea.Shopping, FeatureArea.Diary]));

        var choice = Home().Areas.Get();
        Assert.Equal([FeatureArea.Shopping, FeatureArea.Diary], choice.Shown);
        Assert.Equal(["EatingOut"], choice.Off);
        Assert.True(choice.Settling!.Waits(FeatureArea.WeekPlan));

        Cook("r1", "r2", "r3");
        OpenAppOnDay(1);
        Assert.True(Home().Areas.Shows(FeatureArea.WeekPlan));
        Assert.False(Home().Areas.Shows(FeatureArea.EatingOut));
    }

    [Fact]
    public void ShowEverything_EndsIt_AndKeepsWhatIsSwitchedOff()
    {
        OpenAppOnDay(0);
        Home().Areas.Save(FeatureAreaChoice.With([FeatureArea.Shopping]));

        Home().Areas.ShowEverything();

        var choice = Home().Areas.Get();
        Assert.Null(choice.Settling);
        Assert.Equal(FeatureAreaChoice.All.Except([FeatureArea.EatingOut]), choice.Shown);
    }
}
