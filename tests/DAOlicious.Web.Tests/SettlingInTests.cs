using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.News;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Shopping;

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
    private HouseholdStores Home() => HouseholdSettling.Begin(new("one", new HouseholdFolder(_dir), _clock));

    private static SettlingIn New => new(Start, []);

    private static SettlingTraces Cooked(int dishes) => new(dishes, []);

    private void OpenAppOnDay(int day)
    {
        _clock.Now = new(Start.AddDays(day), new(12, 0), TimeSpan.Zero);
        _ = Home().Areas.Get();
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

    private HistoryEntry? AfterShopping(string item)
    {
        Assert.True(Home().ShoppingList.AddOwn(item));
        Home().ShoppingList.Toggle(ShoppingList.KeyOf(item));
        _clock.Now += TripDone.AllBought;
        return LookAtTheTrip();
    }

    /// <summary>The round in the background; nobody opens the app.</summary>
    private HistoryEntry? LookAtTheTrip() => TripPutAway.Run(Home(), _clock.Now, DateOnly.FromDateTime(_clock.Now.Date));

    [Fact]
    public void FirstShopping_GoesHomeByItself_AndBringsThePantry()
    {
        OpenAppOnDay(0);
        Assert.False(Home().Areas.Get().Shows(SettlingPart.Pantry));

        Assert.NotNull(AfterShopping("Milch"));

        Assert.Equal("Milch", Assert.Single(Home().Pantry.All()).Name);
        Assert.True(Home().Areas.Get().Shows(SettlingPart.Pantry));
    }

    [Fact]
    public void FirstShopping_TakenBack_NeverGoesHomeByItselfAgain()
    {
        OpenAppOnDay(0);
        var entry = Assert.IsType<HistoryEntry>(AfterShopping("Milch"));
        _ = Home().Move(entry.Id, _clock.Now);
        Assert.Empty(Home().Pantry.All());
        _clock.Now += TripDone.AllBought;
        Assert.Null(LookAtTheTrip());
        Assert.True(Assert.Single(Home().ShoppingList.Stored()).Done);

        OpenAppOnDay(40);

        Assert.Null(AfterShopping("Brot"));
        Assert.Empty(Home().Pantry.All());
        Assert.False(TripPutAway.GoesByItself(Home(), _clock.Now));
    }

    [Fact]
    public void LookingWhetherATripIsOver_BringsNoPartUnseen()
    {
        OpenAppOnDay(0);
        foreach (var day in new[] { 7, 14, 28 })
        {
            _clock.Now = new(Start.AddDays(day), new(12, 0), TimeSpan.Zero);
            Assert.Null(LookAtTheTrip());
        }

        OpenAppOnDay(30);

        var settling = Assert.IsType<SettlingIn>(Home().Areas.Get().Settling);
        Assert.Equal(SettlingPart.Diary, settling.NewOn(Start.AddDays(30)));
        _ = Assert.Single(settling.Joined);
    }

    [Fact]
    public void FirstShopping_BringsNothingElseThatIsReady()
    {
        OpenAppOnDay(0);
        _clock.Now = new(Start.AddDays(8), new(12, 0), TimeSpan.Zero);
        Assert.NotNull(AfterShopping("Milch"));

        OpenAppOnDay(9);

        Assert.Equal(SettlingPart.Diary, Home().Areas.Get().Settling!.NewOn(Start.AddDays(9)));
    }

    [Fact]
    public void FirstDay_BringsNothing_HoweverMuchWasCooked() =>
        Assert.Empty(New.Advance(Cooked(9), Start).AsOf(Start).Joined);

    [Theory]
    [InlineData(0, 6, null)]
    [InlineData(0, 7, 7)]
    [InlineData(0, 9, 9)]
    [InlineData(1, 0, 1)]
    [InlineData(1, 3, 4)]
    [InlineData(1, 8, 8)]
    public void Diary_JoinsTheDayAfterADish_OrOnceAWeekHasPassed(int dishes, int seenOn, int? joinsOn) =>
        Assert.Equal(
            joinsOn is { } day ? Start.AddDays(day) : null,
            New.Advance(Cooked(dishes), Start.AddDays(seenOn)).Joined.FirstOrDefault(j => j.Part == "Diary")?.On);

    [Fact]
    public void AtMostOnePartADay_JoinsByItself()
    {
        var settling = New.Advance(Cooked(5), Start.AddDays(1));

        Assert.Same(settling, settling.Advance(Cooked(5), Start.AddDays(1)));
        Assert.Equal(["Diary", "WeekPlan", "Nutrition"], settling.Joined.Select(j => j.Part));
        Assert.Equal([2, 3, 4], settling.Joined.Select(j => j.On.DayNumber - Start.DayNumber));
        Assert.Equal(SettlingPart.WeekPlan, settling.AsOf(Start.AddDays(3)).NewOn(Start.AddDays(3)));
    }

    [Fact]
    public void AfterALongBreak_OnlyOnePartIsThere()
    {
        var back = Start.AddDays(60);

        Assert.Equal(["Diary"], New.Advance(Cooked(0), back).AsOf(back).Joined.Select(j => j.Part));
    }

    [Fact]
    public void WhatIsUsedBeforeItsDay_JoinsAtOnce_AndOnlyOnce()
    {
        var after = New.Advance(Cooked(1), Start).Advance(new(1, [SettlingPart.Diary]), Start);

        Assert.Equal(new JoinedPart("Diary", Start), Assert.Single(after.Joined));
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
        foreach (var file in DataFiles.NextToProfiles.Except([FeatureAreaStore.FileName]).Append("profiles.json").Append(HouseholdStores.GroupsFileName))
        {
            _ = Directory.CreateDirectory(_dir);
            var path = Path.Combine(_dir, file);
            File.WriteAllText(path, "[]");

            Assert.Null(Home().Areas.Get().Settling);
            Assert.False(File.Exists(Path.Combine(_dir, FeatureAreaStore.FileName)));
            File.Delete(path);
        }
    }

    [Fact]
    public void AHouseholdWithOnlyPeople_FromBefore_LosesNothing()
    {
        _ = new HouseholdStores("one", new HouseholdFolder(_dir), _clock).People.Save(null, "Kim", IntoleranceSettings.Default);

        OpenAppOnDay(0);

        Assert.Equal(FeatureAreaChoice.All, Home().Areas.Get().Shown);
    }

    [Fact]
    public void WhatANewHouseholdStoresFirst_KeepsItNew()
    {
        var home = Home();
        _ = home.People.Save(null, "Kim", IntoleranceSettings.Default);
        _ = home.ShoppingList.AddOwn("Brot");

        Assert.NotNull(Home().Areas.Get().Settling);
        Assert.False(Home().Areas.Shows(FeatureArea.WeekPlan));
    }

    [Fact]
    public void WhatJoins_IsNotedWithoutAChangeSignal()
    {
        var home = Home();
        _ = home.Extras.SetTried("r1", "standard", true, null, Start);
        var version = home.Folder.Stamp.Version;

        Assert.False(home.Areas.Shows(FeatureArea.Diary));

        Assert.Equal(version, home.Folder.Stamp.Version);
        Assert.Contains("Diary", File.ReadAllText(Path.Combine(_dir, FeatureAreaStore.FileName)), StringComparison.Ordinal);
    }

    [Fact]
    public void AStaleForm_DoesNotSwitchOffWhatJoinedMeanwhile()
    {
        OpenAppOnDay(0);
        Cook("r1");
        OpenAppOnDay(0);
        OpenAppOnDay(1);

        // Made yesterday: the diary's switch was open because it still waited.
        Home().Areas.Save(FeatureAreaChoice.With([FeatureArea.Shopping, FeatureArea.EatingOut]), [FeatureArea.Diary, FeatureArea.WeekPlan]);

        Assert.True(Home().Areas.Shows(FeatureArea.Diary));
        Assert.Empty(Home().Areas.Get().Off);
    }

    [Fact]
    public void AStaleForm_StillSwitchesOff_WhatTheHouseholdSwitchedOnItself()
    {
        Home().Areas.Save(FeatureAreaChoice.With([FeatureArea.Shopping, FeatureArea.EatingOut, FeatureArea.Diary]), [FeatureArea.Diary]);
        Home().Areas.Save(FeatureAreaChoice.With([FeatureArea.Shopping, FeatureArea.EatingOut]), [FeatureArea.Diary]);

        Assert.False(Home().Areas.Shows(FeatureArea.Diary));
        Assert.Equal(["Diary"], Home().Areas.Get().Off);
    }

    [Fact]
    public void AStaleForm_DoesNotSwitchOff_WhatJoinedThroughItsFirstEntry()
    {
        var home = Home();
        Assert.True(home.Diary.Add(new DiaryEntry("", home.People.GetAll()[0].Id, _clock.Now, DiaryKind.NoComplaints), _clock.Now));

        // Another phone wrote the first entry while this form was open; here somebody ends eating out.
        Home().Areas.Save(FeatureAreaChoice.With([FeatureArea.Shopping]), [FeatureArea.Diary, FeatureArea.WeekPlan]);

        Assert.True(Home().Areas.Shows(FeatureArea.Diary));
        Assert.Equal(["EatingOut"], Home().Areas.Get().Off);
    }

    [Fact]
    public void AFolderThatCannotBeWritten_DoesNotKeepTheAppFromStarting()
    {
        // A file where the folder should be: every write fails, on every system and for every user.
        var blocked = Path.Combine(_dir, "blocked");
        _ = Directory.CreateDirectory(_dir);
        File.WriteAllText(blocked, "");

        var home = HouseholdSettling.Begin(new("one", new HouseholdFolder(blocked), _clock));

        Assert.Equal(FeatureAreaChoice.All, home.Areas.Get().Shown);
    }

    [Fact]
    public void Costs_AreOfferedWhileTheyWait_AndJoinWithTheFirstPrice()
    {
        var choice = Home().Areas.Get();

        Assert.False(choice.Shows(FeatureArea.Budget));
        Assert.True(choice.Offers(FeatureArea.Budget));
        Assert.False((choice with { Off = ["Shopping"] }).Offers(FeatureArea.Budget));
        Assert.False((choice with { Off = ["Budget"] }).Offers(FeatureArea.Budget));
    }

    [Fact]
    public void FirstDays_FollowTheCooking()
    {
        OpenAppOnDay(0);
        Cook("r1");
        Assert.False(Home().Areas.Shows(FeatureArea.Diary));
        Assert.Null(Home().Areas.Get().Settling!.NewOn(Start));

        OpenAppOnDay(1);
        Assert.True(Home().Areas.Shows(FeatureArea.Diary));
        Assert.False(Home().Areas.Shows(FeatureArea.WeekPlan));

        Cook("r1", "r2", "r3");
        Assert.False(Home().Areas.Shows(FeatureArea.WeekPlan));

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
        OpenAppOnDay(0);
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
