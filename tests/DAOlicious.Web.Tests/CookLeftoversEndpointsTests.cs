using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>What was left of a dish: said when finishing or later on the today card, the app finds the place.</summary>
public sealed partial class ShoppingEndpointsTests
{
    private MealPlanStore MealPlans => new(new HouseholdFolder(_dir));

    private int FrozenPortions => Freezer.PortionsOf(Pantry.All(), "gratin");

    private Task<HttpResponseMessage> ChooseRobinAsync() => _client.GetAsync(new Uri($"/profile/choose?id={_robin.Id}", UriKind.Relative));

    /// <summary>The day an evening's cooking belongs to: after midnight it is still the day before.</summary>
    private static DateOnly Evening() => DateOnly.FromDateTime(TimeZoneInfo
        .ConvertTime(DateTimeOffset.UtcNow, Profiles.AudienceZone.Find(Profiles.AudienceZone.DefaultId))
        .DateTime.AddHours(-Profiles.AudienceResolver.ResetHour));

    private string CookedId() => Assert.Single(new CookedStore(new HouseholdFolder(_dir)).Recent(DateTimeOffset.UtcNow)).Id;

    private async Task LeftLaterAsync(string id, params (string Name, string Value)[] fields)
    {
        using var resp = await _client.PostFormAsync("/recipe/gratin", CookLeftovers.Path,
            [new("id", id), .. fields.Select(f => KeyValuePair.Create(f.Name, f.Value))]);
        Assert.Equal((HttpStatusCode.Redirect, "/"), (resp.StatusCode, resp.Headers.Location!.OriginalString));
    }

    [Fact]
    public async Task Left_IsPlannedForTheNextDay_BoughtOnlyOnce_AndUndone()
    {
        _ = await ChooseRobinAsync();
        Assert.Contains("Portionen übrig?", await TextAsync(CookPath), StringComparison.Ordinal);

        var next = await FinishAsync((CookLeftovers.Field, "2"));

        var plan = MealPlans.GetAll();
        Assert.Equal(2, plan.Count);
        var (cooked, eaten) = (plan.Single(m => m.Cooked), plan.Single(m => m.CookedIn is not null));
        Assert.Equal((cooked.Id, cooked.Day.AddDays(1), MealSlot.Lunch), (eaten.CookedIn, eaten.Day, eaten.Meal));
        Assert.Contains("2 Portionen für", await TextAsync(next), StringComparison.Ordinal);
        Assert.DoesNotContain("Portionen übrig?", await TextAsync(CookPath), StringComparison.Ordinal);

        using var undo = await PostAsync("/recipe/gratin", CookFinish.UndoPath, new() { ["id"] = next.Split('=')[^1] });
        Assert.Empty(MealPlans.GetAll());
    }

    [Fact]
    public async Task Left_WithHistamineAtTheTable_GoesIntoTheFreezer_AndSaysWhy()
    {
        var next = await FinishAsync((CookLeftovers.Field, "2"));

        Assert.Equal(2, FrozenPortions);
        Assert.Empty(MealPlans.GetAll());
        Assert.Contains("2 Portionen einfrieren", await TextAsync(next), StringComparison.Ordinal);
        Assert.Contains("Im Kühlschrank bildet sich Histamin.", await TextAsync("/"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Left_SaidLater_CanBeFrozenInstead_AndTakenBack()
    {
        _ = await ChooseRobinAsync();
        Assert.Equal("/recipe/gratin", await FinishAsync());
        Assert.Contains("Kartoffelgratin: etwas übrig?", await TextAsync("/"), StringComparison.Ordinal);
        var id = CookedId();

        await LeftLaterAsync(id, (CookLeftovers.Field, "3"));
        Assert.Equal(2, MealPlans.GetAll().Count);

        await LeftLaterAsync(id, (CookLeftovers.Field, "3"), ("freeze", "1"));
        Assert.Empty(MealPlans.GetAll());
        Assert.Equal(3, FrozenPortions);

        await LeftLaterAsync(id, (CookLeftovers.Field, "0"));
        Assert.Equal(0, FrozenPortions);
        Assert.Contains("Kartoffelgratin: etwas übrig?", await TextAsync("/"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Left_CookingUndoneInTheHistory_TakesTheRestAlong_AndPuttingItBackAsksAgain(bool frozen)
    {
        if (!frozen)
        {
            _ = await ChooseRobinAsync();
        }

        AtHome("Kartoffeln", 1000);
        _ = await FinishAsync((CookLeftovers.Field, "2"));
        Assert.Equal((frozen ? 2 : 0, frozen ? 0 : 2), (FrozenPortions, MealPlans.GetAll().Count));
        Assert.All(Assert.Single(Home.History.Recent(DateTimeOffset.UtcNow)).Changes, c => Assert.Contains("Kartoffeln", c.Key, StringComparison.OrdinalIgnoreCase));

        _ = await UndoAsync(Newest.Id);
        Assert.Equal((0, 0), (FrozenPortions, MealPlans.GetAll().Count));
        Assert.Equal([new PantryAmount(1000, "g")], Assert.Single(Pantry.All()).Amounts);
        Assert.DoesNotContain("today-left", await TextAsync("/"), StringComparison.Ordinal);

        _ = await UndoAsync(Newest.Id, History.HistoryEndpoints.RedoPath);
        Assert.Equal((0, 0), (FrozenPortions, MealPlans.GetAll().Count));
        Assert.Contains("Kartoffelgratin: etwas übrig?", await TextAsync("/"), StringComparison.Ordinal);

        await LeftLaterAsync(CookedId(), (CookLeftovers.Field, "2"));
        Assert.Equal((frozen ? 2 : 0, frozen ? 0 : 2), (FrozenPortions, MealPlans.GetAll().Count));
    }

    [Fact]
    public async Task Left_SaidForOneDish_KeepsAnotherUndoneOneToPutBack()
    {
        SetupMash();
        AtHome("Kartoffeln", 2000);
        _ = await PostAsync("/recipe/stampf", CookFinish.Path, new() { ["recipeId"] = "stampf" });
        var mash = Newest.Id;
        _ = await UndoAsync(mash);
        _ = await FinishAsync();

        await LeftLaterAsync(CookedId(), (CookLeftovers.Field, "2"));
        _ = await UndoAsync(mash, History.HistoryEndpoints.RedoPath);

        Assert.Equal(2, new CookedStore(new HouseholdFolder(_dir)).Recent(DateTimeOffset.UtcNow).Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Left_OfAPlannedDish_IsAskedOnceUnderIt_WhetherItLeadsTheCardOrNot(bool leads)
    {
        _ = await ChooseRobinAsync();
        var day = Evening();
        _query.Setup("gratin", _query.GetById("gratin")! with { Instructions = ["Alles backen."] });
        if (!leads)
        {
            _ = MealPlans.Add(day, MealSlot.Dinner, "salad", "Gurkensalat", _robin.Id, day);
        }
        _ = MealPlans.Add(day, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, day);
        const string cook = "data-testid=\"today-cook\"";
        Assert.Equal(leads, (await TextAsync("/")).Contains(cook, StringComparison.Ordinal));
        _ = await FinishAsync();

        var today = await TextAsync("/");
        Assert.DoesNotContain(cook, today, StringComparison.Ordinal);
        var list = today.Split("today-card__list");
        Assert.Equal(leads ? 1 : 2, list.Length);
        Assert.Contains("Portionen übrig?", list[^1], StringComparison.Ordinal);
        Assert.Equal(2, today.Split("data-testid=\"today-left\"").Length);
    }

    [Fact]
    public async Task Left_OfADishThatWasNotPlanned_ShowsWithoutNothingPlanned()
    {
        _ = await ChooseRobinAsync();
        Assert.Contains("Heute ist nichts geplant.", await TextAsync("/"), StringComparison.Ordinal);

        _ = await FinishAsync();

        var today = await TextAsync("/");
        Assert.Contains("Kartoffelgratin: etwas übrig?", today, StringComparison.Ordinal);
        Assert.DoesNotContain("Heute ist nichts geplant.", today, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Left_CookedInAnotherLanguage_IsStoredByItsOwnTitle_AndShownInTheReaders()
    {
        _query.TranslatedTitles[("gratin", "es")] = "Gratinado de patatas";
        using var spanish = await _client.GetAsync(new Uri("/language?code=es", UriKind.Relative));

        _ = await FinishAsync((CookLeftovers.Field, "2"));

        Assert.Equal("Kartoffelgratin", Assert.Single(Pantry.All()).Name);
        Assert.Contains("Gratinado de patatas", await TextAsync("/"), StringComparison.Ordinal);

        using var german = await _client.GetAsync(new Uri("/language?code=de", UriKind.Relative));
        var today = await TextAsync("/");
        Assert.Contains("today-left__dish\">Kartoffelgratin", today, StringComparison.Ordinal);
        Assert.DoesNotContain("Gratinado", today, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Left_PortionsCookedForTheFreezer_AreChosenAlready_AndGoInOnce()
    {
        _ = await ChooseRobinAsync();
        var day = Evening();
        _ = MealPlans.Add(day, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, day);
        MealPlans.SaveBatch(MealPlans.GetAll()[0].Id, [], 2, day);

        Assert.Matches("name=\"left\" value=\"2\" checked", await TextAsync(CookPath));
        var next = await FinishAsync((CookLeftovers.Field, "2"));

        Assert.Equal(2, FrozenPortions);
        Assert.True(Assert.Single(MealPlans.GetAll()).FreezerDone);

        using var undo = await PostAsync("/recipe/gratin", CookFinish.UndoPath, new() { ["id"] = next.Split('=')[^1] });
        Assert.Equal(0, FrozenPortions);
        Assert.False(Assert.Single(MealPlans.GetAll()).FreezerDone);
    }

    [Fact]
    public async Task Left_ArrivingDaysLater_PlansAndFreezesNothing()
    {
        Waited(TimeSpan.FromDays(3));

        _ = await FinishAsync((CookLeftovers.Field, "2"));

        Assert.Equal(0, FrozenPortions);
        Assert.Empty(MealPlans.GetAll());
        Assert.DoesNotContain("etwas übrig", await TextAsync("/"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Left_SaidLaterOnAnotherPhone_FollowsThePeopleItWasCookedFor()
    {
        _ = await FinishAsync();
        _ = await ChooseRobinAsync();

        await LeftLaterAsync(CookedId(), (CookLeftovers.Field, "2"));

        Assert.Equal(2, FrozenPortions);
        Assert.Empty(MealPlans.GetAll());
        Assert.Contains("Im Kühlschrank bildet sich Histamin.", await TextAsync("/"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Left_OfAPlannedDish_IsNotBoughtAgain_AndNamedOnce()
    {
        _ = await ChooseRobinAsync();
        var day = Evening();
        _ = MealPlans.Add(day, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, day);
        var bought = await BuyWeekAsync();

        var next = await FinishAsync((CookLeftovers.Field, "2"));

        Assert.Equal(2, MealPlans.GetAll().Count);
        Assert.True(MealPlans.GetAll().Single(m => m.Day == day).Cooked);
        Assert.Equal(bought, await BuyWeekAsync());
        Assert.DoesNotContain("Koch gleich", await TextAsync("/week"), StringComparison.Ordinal);
        var today = await TextAsync("/");
        Assert.Contains("2 Portionen für", today, StringComparison.Ordinal);
        Assert.DoesNotContain("today-left__dish", today, StringComparison.Ordinal);

        using var undo = await PostAsync("/recipe/gratin", CookFinish.UndoPath, new() { ["id"] = next.Split('=')[^1] });
        Assert.False(Assert.Single(MealPlans.GetAll()).Cooked);

        async Task<List<string>> BuyWeekAsync()
        {
            using var resp = await PostAsync("/week", "/week/shopping", new() { ["week"] = day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) });
            Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
            return [.. new Shopping.ShoppingListStore(Path.Combine(_dir, Shopping.ShoppingListStore.FileName)).GetAll().Select(e => $"{e.Name} {e.Amount} {e.Unit}")];
        }
    }

    /// <summary>Tonight's gratin cooked ahead for the dinner so many days later, eaten by the same people.</summary>
    private void CookAhead(string people, int days)
    {
        var day = Evening();
        _ = MealPlans.Add(day, MealSlot.Dinner, "gratin", "Kartoffelgratin", people, day);
        MealPlans.SaveBatch(MealPlans.GetAll()[0].Id, [day.AddDays(days)], 0, day);
        Assert.Equal(2, MealPlans.GetAll().Count);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Left_CookedAheadForALaterMeal_KeepsThatPlace(int days)
    {
        _ = await ChooseRobinAsync();
        CookAhead(_robin.Id, days);
        Assert.Matches("name=\"left\" value=\"1\" checked", await TextAsync(CookPath));

        var next = await FinishAsync((CookLeftovers.Field, "1"));

        Assert.Equal(0, FrozenPortions);
        Assert.Equal(2, MealPlans.GetAll().Count);
        Assert.True(MealPlans.GetAll()[0].Cooked);
        var toast = await TextAsync(next);
        Assert.Contains("1 Portion für", toast, StringComparison.Ordinal);
        Assert.DoesNotContain("einfrieren", toast, StringComparison.Ordinal);
        Assert.DoesNotContain("Lieber einfrieren", await TextAsync("/"), StringComparison.Ordinal);

        using var undo = await PostAsync("/recipe/gratin", CookFinish.UndoPath, new() { ["id"] = next.Split('=')[^1] });
        Assert.Equal(2, MealPlans.GetAll().Count);
        Assert.DoesNotContain(MealPlans.GetAll(), m => m.Cooked);
    }

    [Fact]
    public async Task Left_MoreThanTomorrowsDinnerEats_GoesToTomorrowsFreeLunch()
    {
        _ = await ChooseRobinAsync();
        CookAhead(_robin.Id, 1);

        _ = await FinishAsync((CookLeftovers.Field, "3"));

        var tomorrow = Evening().AddDays(1);
        Assert.Equal([MealSlot.Lunch, MealSlot.Dinner], MealPlans.GetAll().Where(m => m.Day == tomorrow).Select(m => m.Meal).Order());
        Assert.Equal(0, FrozenPortions);
        var today = await TextAsync("/");
        Assert.Contains("1 Portion für", today, StringComparison.Ordinal);
        Assert.Contains("2 Portionen für", today, StringComparison.Ordinal);
        Assert.DoesNotContain("ist schon alles geplant.", today, StringComparison.Ordinal);

        await LeftLaterAsync(CookedId(), (CookLeftovers.Field, "0"));
        Assert.Equal(MealSlot.Dinner, Assert.Single(MealPlans.GetAll(), m => m.Day == tomorrow).Meal);
    }

    [Fact]
    public async Task Left_MorePortionsCookedAheadThanTheUsualNumbers_AreOfferedLaterToo()
    {
        _ = await ChooseRobinAsync();
        var day = Evening();
        _ = MealPlans.Add(day, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, day);
        MealPlans.SaveBatch(MealPlans.GetAll()[0].Id, [], CookLeftovers.Offered + 2, day);
        _ = await FinishAsync();

        using var today = await _client.GetAsync(new Uri("/", UriKind.Relative));
        Assert.Contains($"name=\"{CookLeftovers.Field}\" value=\"{CookLeftovers.Offered + 2}\"", await today.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Left_MoreThanTheLaterMealEats_OnlyTheOthersNeedAPlace()
    {
        _ = await ChooseRobinAsync();
        CookAhead(_robin.Id, 2);

        _ = await FinishAsync((CookLeftovers.Field, "3"));

        Assert.Equal((3, 0), (MealPlans.GetAll().Count, FrozenPortions));
        var today = await TextAsync("/");
        Assert.Contains("1 Portion für", today, StringComparison.Ordinal);
        Assert.Contains("2 Portionen für", today, StringComparison.Ordinal);

        // Freezing instead moves only those two; the later meal keeps its portion.
        await LeftLaterAsync(CookedId(), (CookLeftovers.Field, "3"), ("freeze", "1"));
        Assert.Equal((2, 2), (MealPlans.GetAll().Count, FrozenPortions));

        await LeftLaterAsync(CookedId(), (CookLeftovers.Field, "0"));
        Assert.Equal((2, 0), (MealPlans.GetAll().Count, FrozenPortions));
    }

    [Fact]
    public async Task Left_CookedAheadWithHistamineAtTheTable_KeepsThePlace_AndSaysToFreezeUntilThen()
    {
        CookAhead(Profiles.ProfileStore.DefaultId, 2);

        var next = await FinishAsync((CookLeftovers.Field, "1"));

        Assert.Equal((2, 0), (MealPlans.GetAll().Count, FrozenPortions));
        foreach (var page in new[] { next, "/" })
        {
            Assert.Contains("Reste gleich nach dem Abkühlen einfrieren", await TextAsync(page), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Left_WithHistamineButWithoutAtHome_IsAdvisedToFreeze_AndNotPlanned()
    {
        new FeatureAreaStore(new HouseholdFolder(_dir)).Save(FeatureAreaChoice.With([FeatureArea.WeekPlan]));

        var next = await FinishAsync((CookLeftovers.Field, "2"));

        Assert.Empty(MealPlans.GetAll());
        Assert.Equal(0, FrozenPortions);
        Assert.Contains("2 Portionen einfrieren", await TextAsync(next), StringComparison.Ordinal);
        Assert.Contains("Im Kühlschrank bildet sich Histamin.", await TextAsync("/"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Left_FrozenBecauseTheNextDayIsFull_SaysSo()
    {
        _ = await ChooseRobinAsync();
        var tomorrow = Evening().AddDays(1);
        _ = MealPlans.Add(tomorrow, MealSlot.Lunch, "old-gratin", "Altes Gratin", _robin.Id, tomorrow);
        _ = MealPlans.Add(tomorrow, MealSlot.Dinner, "old-gratin", "Altes Gratin", _robin.Id, tomorrow);

        _ = await FinishAsync((CookLeftovers.Field, "2"));

        Assert.Equal(2, FrozenPortions);
        Assert.Contains("ist schon alles geplant.", await TextAsync("/"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Left_WithoutAFreeMealAndWithoutAFreezer_IsNotAsked()
    {
        _ = await ChooseRobinAsync();
        new FeatureAreaStore(new HouseholdFolder(_dir)).Save(FeatureAreaChoice.With([FeatureArea.WeekPlan]));
        Assert.Contains("Portionen übrig?", await TextAsync(CookPath), StringComparison.Ordinal);

        var tomorrow = Evening().AddDays(1);
        _ = MealPlans.Add(tomorrow, MealSlot.Lunch, "old-gratin", "Altes Gratin", _robin.Id, tomorrow);
        _ = MealPlans.Add(tomorrow, MealSlot.Dinner, "old-gratin", "Altes Gratin", _robin.Id, tomorrow);

        Assert.DoesNotContain("Portionen übrig?", await TextAsync(CookPath), StringComparison.Ordinal);
        _ = await FinishAsync();
        Assert.DoesNotContain("etwas übrig", await TextAsync("/"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Left_PlannedForOnePersonButCookedForAll_GoesIntoTheFreezer()
    {
        var day = Evening();
        _ = MealPlans.Add(day, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, day);

        var next = await FinishAsync((CookLeftovers.Field, "2"));

        Assert.Equal(2, FrozenPortions);
        _ = Assert.Single(MealPlans.GetAll());
        Assert.Contains("2 Portionen einfrieren", await TextAsync(next), StringComparison.Ordinal);
        Assert.Contains("Im Kühlschrank bildet sich Histamin.", await TextAsync("/"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Left_SaidOnTheLastScreenOfAnotherPhone_FollowsThePeopleItWasCookedFor()
    {
        _ = await FinishAsync();
        _ = await ChooseRobinAsync();

        _ = await FinishAsync(("party", _robin.Id), (CookLeftovers.Field, "2"));

        Assert.Equal(2, FrozenPortions);
        Assert.Empty(MealPlans.GetAll());
    }

    [Fact]
    public async Task Left_CookedForMorePeopleThanPlanned_IsPlannedForAllOfThem()
    {
        var alex = _people.Save(null, "Alex", new Domain.IntoleranceSettings(false, true, true));
        var day = Evening();
        _ = MealPlans.Add(day, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, day);

        _ = await FinishAsync(("party", $"{_robin.Id},{alex.Id}"), (CookLeftovers.Field, "2"));

        var rest = Assert.Single(MealPlans.GetAll(), m => m.CookedIn is not null);
        Assert.Equal([_robin.Id, alex.Id], rest.AudienceKey.Split(','));
    }

    [Fact]
    public async Task Left_MoreThanTheFreezerTakesByHand_LosesNoPortion()
    {
        _ = await ChooseRobinAsync();
        CookAhead(_robin.Id, 2);
        MealPlans.SaveBatch(MealPlans.GetAll()[0].Id, [Evening().AddDays(2)], MealPrep.MaxFreezerPortions, Evening());
        const int all = MealPrep.MaxFreezerPortions + 1;
        Assert.Matches($"name=\"left\" value=\"{all}\" checked", await TextAsync(CookPath));

        _ = await FinishAsync((CookLeftovers.Field, $"{all}"));

        Assert.Equal(MealPrep.MaxFreezerPortions, FrozenPortions);
    }

    [Fact]
    public async Task Left_TakenBackFromTheFreezer_LeavesTheOlderPortionsTheirDay()
    {
        var september = new DateOnly(2026, 9, 1);
        _ = Pantry.PutInFreezer("gratin", "Kartoffelgratin", 2, september);
        var next = await FinishAsync((CookLeftovers.Field, "2"));
        Assert.Equal(4, FrozenPortions);

        using var undo = await PostAsync("/recipe/gratin", CookFinish.UndoPath, new() { ["id"] = next.Split('=')[^1] });

        Assert.Equal((2, september), (FrozenPortions, Assert.Single(Pantry.All()).Added));
    }

    [Fact]
    public async Task Left_EatenLongAgo_UndoingLeavesThePortionsFrozenSince()
    {
        var next = await FinishAsync((CookLeftovers.Field, "2"));
        _ = Pantry.TakeOutOfFreezer("gratin", 2);
        _ = Pantry.PutInFreezer("gratin", "Kartoffelgratin", 3, Evening().AddDays(9));

        using var undo = await PostAsync("/recipe/gratin", CookFinish.UndoPath, new() { ["id"] = next.Split('=')[^1] });

        Assert.Equal(3, FrozenPortions);
    }
}
