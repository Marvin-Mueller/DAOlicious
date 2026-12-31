using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>The history page and its undo, over the shopping features that write to it.</summary>
public sealed partial class ShoppingEndpointsTests
{
    private HouseholdStores Home => _factory.Services.GetRequiredService<HouseholdRegistry>().Home;

    private HistoryEntry Newest => Home.History.Recent(DateTimeOffset.UtcNow)[0];

    private async Task<string> HistoryPageAsync() =>
        WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(HistoryEndpoints.PagePath, UriKind.Relative)));

    private Task<HttpResponseMessage> UndoAsync(string id, string path = HistoryEndpoints.UndoPath, string back = "") =>
        PostAsync(PantryEndpoints.PagePath, path, new() { [HistoryEndpoints.IdField] = id, [HistoryEndpoints.BackField] = back });

    [Fact]
    public async Task History_RecipeOnTheList_IsUndoneAndPutBack()
    {
        Assert.Contains("Noch nichts hinzugefügt", await HistoryPageAsync(), StringComparison.Ordinal);
        _ = await PostAsync("/recipe/gratin", "/shopping/recipes", new() { ["recipeId"] = "gratin" });

        var page = await HistoryPageAsync();
        Assert.Contains("Kartoffelgratin", page, StringComparison.Ordinal);
        Assert.Contains("2 auf der Einkaufsliste", page, StringComparison.Ordinal);

        var undone = await UndoAsync(Newest.Id);
        Assert.Equal(HistoryEndpoints.PagePath, undone.Headers.Location?.OriginalString);
        Assert.Empty(_list.GetAll());
        Assert.Contains(HistoryEndpoints.RedoPath, await HistoryPageAsync(), StringComparison.Ordinal);

        var back = await UndoAsync(Newest.Id, HistoryEndpoints.RedoPath, ShoppingEndpoints.PagePath);
        Assert.Equal(ShoppingEndpoints.PagePath, back.Headers.Location?.OriginalString);
        Assert.Equal(2, _list.GetAll().Count);
    }

    [Fact]
    public async Task History_EverythingChangedSince_OffersNoUndo()
    {
        _ = await PostAsync("/recipe/shakshuka", "/shopping/recipes", new() { ["recipeId"] = "shakshuka" });
        _list.Toggle(ShoppingList.KeyOf(Assert.Single(_list.GetAll()).Name));

        var page = await HistoryPageAsync();
        Assert.Contains("Seither geändert", page, StringComparison.Ordinal);
        Assert.DoesNotContain(HistoryEndpoints.UndoPath, page, StringComparison.Ordinal);

        _ = await UndoAsync(Newest.Id);
        _ = Assert.Single(_list.GetAll());
    }

    /// <summary>The message about what was just added stays on its page: it has to know how the undo went.</summary>
    [Fact]
    public async Task History_UndoAskedForJson_SaysWhatStayed()
    {
        async Task<UndoAnswer?> AskAsync(string? id = null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, HistoryEndpoints.UndoPath);
            request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                [PageForm.TokenField] = await _client.TokenAsync(PantryEndpoints.PagePath),
                [HistoryEndpoints.IdField] = id ?? Newest.Id,
            });
            request.Headers.Accept.ParseAdd("application/json");
            using var response = await _client.SendAsync(request);
            return await response.Content.ReadFromJsonAsync<UndoAnswer>();
        }

        _ = await PostAsync("/recipe/gratin", "/shopping/recipes", new() { ["recipeId"] = "gratin" });
        Assert.Equal(new UndoAnswer(true, null), await AskAsync());
        Assert.False((await AskAsync("unknown"))!.Undone);

        _ = await PostAsync("/recipe/shakshuka", "/shopping/recipes", new() { ["recipeId"] = "shakshuka" });
        _list.Toggle(ShoppingList.KeyOf(Assert.Single(_list.GetAll()).Name));
        Assert.Equal(new UndoAnswer(false, "Seither ge\u00e4ndert"), await AskAsync());
        _ = Assert.Single(_list.GetAll());

        _list.Clear();
        _ = await PostAsync("/recipe/gratin", "/shopping/recipes", new() { ["recipeId"] = "gratin" });
        _list.Toggle(ShoppingList.KeyOf(_list.GetAll()[0].Name));
        var kept = await AskAsync();
        Assert.True(kept!.Undone);
        Assert.StartsWith("Bleibt: ", kept.Stays, StringComparison.Ordinal);
    }

    private void AtHome(string name, double amount)
    {
        _ = Pantry.Add(name, "vegetables", new DateOnly(2026, 12, 1));
        _ = Pantry.Update(ShoppingList.KeyOf(name), amount, "g", null);
    }

    [Fact]
    public async Task History_Cooked_GivesTheFoodAndTheAnswersBack()
    {
        AtHome("Kartoffeln", 1000);
        _ = await FinishAsync(("person", _robin.Id), ("answer", CookFinish.Good));
        Assert.Equal([new PantryAmount(200, "g")], Pantry.All()[0].Amounts);
        _ = Assert.Single(Extras.Ratings!);

        _ = await UndoAsync(Newest.Id);

        Assert.Equal([new PantryAmount(1000, "g")], Pantry.All()[0].Amounts);
        Assert.Null(Pantry.All()[0].Opened);
        Assert.True(Extras.Ratings is null or { Count: 0 });

        // Put back: the food is used again.
        _ = await UndoAsync(Newest.Id, HistoryEndpoints.RedoPath);
        Assert.Equal([new PantryAmount(200, "g")], Pantry.All()[0].Amounts);
        _ = await UndoAsync(Newest.Id);
        Assert.Equal([new PantryAmount(1000, "g")], Pantry.All()[0].Amounts);
    }

    [Fact]
    public async Task History_Cooked_IsOneEntry_AndUndoneByItsOwnMessageToo()
    {
        AtHome("Kartoffeln", 1000);
        _ = Pantry.Add("Laktosefreie Sahne", "dairy", new DateOnly(2026, 12, 1));
        _ = await FinishAsync();
        var next = await FinishAsync(("empty", "LAKTOSEFREIE SAHNE"));
        _ = Assert.Single(Pantry.All());
        _ = Assert.Single(Home.History.Recent(DateTimeOffset.UtcNow));

        _ = await PostAsync("/recipe/gratin", CookFinish.UndoPath, new() { ["id"] = next.Split('=')[^1] });

        Assert.True(Newest.IsUndone);
        Assert.Equal(2, Pantry.All().Count);
        Assert.DoesNotContain("Bleibt", await HistoryPageAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task History_CookedPutBack_IsTheSameCooking_SoASecondTapTakesNothingTwice()
    {
        AtHome("Kartoffeln", 2000);
        _ = await FinishAsync();
        _ = await UndoAsync(Newest.Id);
        _ = await UndoAsync(Newest.Id, HistoryEndpoints.RedoPath);

        _ = await FinishAsync(("person", _robin.Id), ("answer", CookFinish.Good));

        Assert.Equal([new PantryAmount(1200, "g")], Pantry.All()[0].Amounts);
        _ = Assert.Single(Home.History.Recent(DateTimeOffset.UtcNow));
        _ = await UndoAsync(Newest.Id);
        Assert.Equal([new PantryAmount(2000, "g")], Pantry.All()[0].Amounts);
        Assert.True(Extras.Ratings is null or { Count: 0 });
    }

    [Fact]
    public async Task History_CookedPutBack_IsStillKnownToTheUndoOfAnEarlierDish()
    {
        SetupMash();
        AtHome("Kartoffeln", 1600);
        _ = await FinishAsync();
        var gratin = Newest.Id;
        _ = await FinishMashAsync();
        var mash = Newest.Id;
        Assert.Empty(Pantry.All());
        _ = await UndoAsync(mash);
        _ = await UndoAsync(mash, HistoryEndpoints.RedoPath);
        Assert.Empty(Pantry.All());

        _ = await UndoAsync(gratin);
        Assert.Equal([new PantryAmount(800, "g")], Assert.Single(Pantry.All()).Amounts);
        _ = await UndoAsync(mash);
        Assert.Equal([new PantryAmount(1600, "g")], Assert.Single(Pantry.All()).Amounts);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task History_CookedPutBackAfterAnotherDish_BothCanStillBeUndone(bool gratinFirst)
    {
        SetupMash();
        AtHome("Kartoffeln", 1600);
        _ = await FinishAsync();
        var gratin = Newest.Id;
        _ = await UndoAsync(gratin);
        _ = await FinishMashAsync();
        var mash = Newest.Id;
        _ = await UndoAsync(gratin, HistoryEndpoints.RedoPath);
        Assert.Empty(Pantry.All());
        Assert.DoesNotContain("Seither geändert", await HistoryPageAsync(), StringComparison.Ordinal);

        _ = await UndoAsync(gratinFirst ? gratin : mash);
        Assert.Equal([new PantryAmount(800, "g")], Assert.Single(Pantry.All()).Amounts);
        _ = await UndoAsync(gratinFirst ? mash : gratin);
        Assert.Equal([new PantryAmount(1600, "g")], Assert.Single(Pantry.All()).Amounts);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task History_TwoDishesFromOneUnknownPack_BothCanBeUndone_AndThePackCloses(bool gratinFirst)
    {
        SetupMash();
        _ = Pantry.Add("Kartoffeln", "vegetables", new DateOnly(2026, 12, 1));
        _ = await FinishAsync();
        _ = await FinishMashAsync();
        // Only the first one opened the pack, so only it changed a row and has an entry.
        var gratin = Newest.Id;
        var mash = Home.Cooked.Recent(DateTimeOffset.UtcNow)[0].Id;
        Assert.DoesNotContain("Seither geändert", await HistoryPageAsync(), StringComparison.Ordinal);

        if (gratinFirst)
        {
            _ = await UndoAsync(gratin);
            Assert.True(Newest.IsUndone);
            _ = Assert.NotNull(Pantry.All()[0].Opened);
        }

        _ = await PostAsync("/recipe/stampf", CookFinish.UndoPath, new() { ["id"] = mash });
        if (!gratinFirst)
        {
            _ = await UndoAsync(gratin);
        }

        Assert.Null(Assert.Single(Pantry.All()).Opened);
    }

    [Fact]
    public async Task History_ADishCookedAfterAnUndo_KeepsTheDayAPersonOpenedThePack()
    {
        SetupMash();
        AtHome("Kartoffeln", 800);
        _ = await FinishAsync();
        _ = await UndoAsync(Newest.Id);
        var opened = new DateOnly(2026, 12, 20);
        _ = Pantry.Update("KARTOFFELN", 800, "g", opened);
        _ = await FinishMashAsync();

        _ = await UndoAsync(Newest.Id);

        Assert.Equal(opened, Assert.Single(Pantry.All()).Opened);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task History_ASecondDishUsedUpTheRow_TheDayItWasOpenedIsRightAfterwards(bool setByHand)
    {
        SetupMash();
        AtHome("Kartoffeln", 1600);
        _ = await FinishAsync();
        var gratin = Newest.Id;
        DateOnly? day = setByHand ? new DateOnly(2026, 12, 20) : null;
        if (setByHand)
        {
            _ = Pantry.Update("KARTOFFELN", 800, "g", day);
        }

        _ = await FinishMashAsync();
        var mash = Newest.Id;
        Assert.Empty(Pantry.All());

        _ = await UndoAsync(gratin);
        // The mash has used it, so it counts as open until that is undone too.
        Assert.Equal(day ?? _factory.Services.GetRequiredService<AudienceResolver>().Today(), Pantry.All()[0].Opened);
        _ = await UndoAsync(mash);

        var row = Assert.Single(Pantry.All());
        Assert.Equal([new PantryAmount(1600, "g")], row.Amounts);
        Assert.Equal(day, row.Opened);
    }

    /// <summary>The gratin of the day before yesterday opened the pack, the dish of today used it too.</summary>
    [Theory]
    [InlineData(1600, true)]
    [InlineData(1600, false)]
    [InlineData(5000, true)]
    [InlineData(5000, false)]
    public async Task History_DishesOnTwoDays_NoOpenedDayStaysBehind(double grams, bool earlierFirst)
    {
        SetupMash();
        AtHome("Kartoffeln", grams);
        Waited(TimeSpan.FromHours(48));
        _ = await FinishAsync();
        _ = _client.DefaultRequestHeaders.Remove(Pwa.InstantReplayMiddleware.AgeHeader);
        var gratin = Newest.Id;
        var today = _factory.Services.GetRequiredService<AudienceResolver>().Today();
        var opened = Assert.Single(Pantry.All()).Opened;
        Assert.Equal(today.AddDays(-2), opened);
        _ = await FinishMashAsync();
        var mash = Newest.Id;

        _ = await UndoAsync(earlierFirst ? gratin : mash);
        // Only one dish counts now, so the pack is open since that one.
        Assert.Equal(earlierFirst ? today : opened, Assert.Single(Pantry.All()).Opened);
        _ = await UndoAsync(earlierFirst ? mash : gratin);

        var row = Assert.Single(Pantry.All());
        Assert.Equal([new PantryAmount(grams, "g")], row.Amounts);
        Assert.Null(row.Opened);
    }

    /// <summary>Two dishes of today used the pack the first one had opened: undoing the last leaves it open.</summary>
    [Fact]
    public async Task History_ThreeDishes_TheMiddleOneKeepsThePackOpen()
    {
        SetupMash();
        AtHome("Kartoffeln", 5000);
        Waited(TimeSpan.FromHours(48));
        _ = await FinishAsync();
        var first = Newest.Id;
        _ = _client.DefaultRequestHeaders.Remove(Pwa.InstantReplayMiddleware.AgeHeader);
        _ = await FinishMashAsync();
        var middle = Newest.Id;
        _ = await FinishAsync();
        var last = Newest.Id;

        _ = await UndoAsync(first);
        _ = await UndoAsync(last);
        Assert.Equal(_factory.Services.GetRequiredService<AudienceResolver>().Today(), Assert.Single(Pantry.All()).Opened);
        _ = await UndoAsync(middle);

        Assert.Null(Assert.Single(Pantry.All()).Opened);
    }

    /// <summary>Both dishes undone closed the pack. The one that counts again opens it on its own day, and its next undo closes it.</summary>
    [Theory]
    [InlineData(1600, true, 2)]
    [InlineData(1600, false, 2)]
    [InlineData(5000, true, 2)]
    [InlineData(5000, false, 2)]
    [InlineData(5000, true, 0)]
    [InlineData(5000, false, 0)]
    public async Task History_BothUndoneThenOnePutBack_ThePackIsOpenAgain(double grams, bool earlierBack, int daysApart)
    {
        SetupMash();
        AtHome("Kartoffeln", grams);
        var (gratin, mash) = await CookOnTwoDaysAsync(daysApart);
        var today = _factory.Services.GetRequiredService<AudienceResolver>().Today();
        var (back, other) = earlierBack ? (gratin, mash) : (mash, gratin);

        _ = await UndoAsync(back);
        _ = await UndoAsync(other);
        _ = await UndoAsync(back, HistoryEndpoints.RedoPath);

        var row = Assert.Single(Pantry.All());
        Assert.Equal([new PantryAmount(grams - 800, "g")], row.Amounts);
        Assert.Equal(earlierBack ? today.AddDays(-daysApart) : today, row.Opened);

        _ = await UndoAsync(back);

        row = Assert.Single(Pantry.All());
        Assert.Equal([new PantryAmount(grams, "g")], row.Amounts);
        Assert.Null(row.Opened);
    }

    /// <summary>A dish that finds such a pack open changes nothing and has no entry, so the second one is cooked while the first is undone.</summary>
    [Fact]
    public async Task History_BothUndoneThenOnePutBack_APackWithoutAnAmountIsOpenAgainToo()
    {
        SetupMash();
        _ = Pantry.Add("Kartoffeln", "vegetables", new DateOnly(2026, 12, 1));
        Waited(TimeSpan.FromDays(2));
        _ = await FinishAsync();
        _ = _client.DefaultRequestHeaders.Remove(Pwa.InstantReplayMiddleware.AgeHeader);
        var gratin = Newest.Id;
        var opened = Assert.Single(Pantry.All()).Opened;
        _ = Assert.NotNull(opened);
        _ = await UndoAsync(gratin);
        _ = await FinishMashAsync();
        var mash = Newest.Id;
        Assert.NotEqual(gratin, mash);

        _ = await UndoAsync(mash);
        Assert.Null(Assert.Single(Pantry.All()).Opened);
        _ = await UndoAsync(gratin, HistoryEndpoints.RedoPath);

        Assert.Equal(opened, Assert.Single(Pantry.All()).Opened);

        _ = await UndoAsync(gratin);

        Assert.Null(Assert.Single(Pantry.All()).Opened);
    }

    /// <summary>The dish used up the old pack. The one bought since was never open, so putting the dish back must not open it.</summary>
    [Fact]
    public async Task History_CookedPutBack_LeavesAPackBoughtSinceClosed()
    {
        AtHome("Kartoffeln", 800);
        _ = await FinishAsync();
        Assert.Empty(Pantry.All());
        AtHome("Kartoffeln", 1000);
        _ = await UndoAsync(Newest.Id);
        Assert.Equal([new PantryAmount(1800, "g")], Assert.Single(Pantry.All()).Amounts);

        _ = await UndoAsync(Newest.Id, HistoryEndpoints.RedoPath);

        var row = Assert.Single(Pantry.All());
        Assert.Equal([new PantryAmount(1000, "g")], row.Amounts);
        Assert.Null(row.Opened);
    }

    [Fact]
    public async Task History_CookedPutBack_LeavesADaySomebodyClearedAway()
    {
        AtHome("Kartoffeln", 5000);
        _ = await FinishAsync();
        _ = Assert.NotNull(Assert.Single(Pantry.All()).Opened);
        _ = Pantry.Update("KARTOFFELN", 4200, "g", null);
        _ = await UndoAsync(Newest.Id);
        Assert.Null(Assert.Single(Pantry.All()).Opened);

        _ = await UndoAsync(Newest.Id, HistoryEndpoints.RedoPath);

        var row = Assert.Single(Pantry.All());
        Assert.Equal([new PantryAmount(4200, "g")], row.Amounts);
        Assert.Null(row.Opened);
    }

    /// <summary>Put back, the earlier dish moves the day to its own. Undone once more, only the other dish counts, so its day is back.</summary>
    [Fact]
    public async Task History_PutBackAndUndoneAgain_HandsTheDayBackToTheDishThatCounts()
    {
        SetupMash();
        AtHome("Kartoffeln", 5000);
        var (gratin, mash) = await CookOnTwoDaysAsync(2);
        var today = _factory.Services.GetRequiredService<AudienceResolver>().Today();

        _ = await UndoAsync(gratin);
        _ = await UndoAsync(gratin, HistoryEndpoints.RedoPath);
        Assert.Equal(today.AddDays(-2), Assert.Single(Pantry.All()).Opened);
        _ = await UndoAsync(gratin);

        Assert.Equal(today, Assert.Single(Pantry.All()).Opened);

        _ = await UndoAsync(mash);

        var row = Assert.Single(Pantry.All());
        Assert.Equal([new PantryAmount(5000, "g")], row.Amounts);
        Assert.Null(row.Opened);
    }

    /// <summary>The gratin some days ago, the mash today; the ids of their history entries.</summary>
    private async Task<(string Gratin, string Mash)> CookOnTwoDaysAsync(int daysApart)
    {
        if (daysApart > 0)
        {
            Waited(TimeSpan.FromDays(daysApart));
        }

        _ = await FinishAsync();
        _ = _client.DefaultRequestHeaders.Remove(Pwa.InstantReplayMiddleware.AgeHeader);
        var gratin = Newest.Id;
        _ = await FinishMashAsync();
        return (gratin, Newest.Id);
    }

    [Fact]
    public async Task History_CookedPutBack_LeavesARowSomebodyChangedAlone_AlsoAtTheNextUndo()
    {
        AtHome("Kartoffeln", 1000);
        _ = Pantry.Add("Laktosefreie Sahne", "dairy", new DateOnly(2026, 12, 1));
        _ = await FinishAsync();
        var today = Pantry.All().Single(p => p.Name == "Laktosefreie Sahne").Opened;
        _ = Assert.NotNull(today);
        _ = await UndoAsync(Newest.Id);
        _ = Pantry.Update("LAKTOSEFREIE SAHNE", 200, "ml", today);
        _ = await UndoAsync(Newest.Id, HistoryEndpoints.RedoPath);

        _ = await UndoAsync(Newest.Id);

        Assert.Equal(1000, Pantry.All().Single(p => p.Name == "Kartoffeln").Amounts[0].Amount);
        Assert.Equal(today, Pantry.All().Single(p => p.Name == "Laktosefreie Sahne").Opened);
    }

    /// <summary>Whatever was cooked, undone and put back in whatever order: once all of it is undone, all the food is back.</summary>
    [Theory]
    [InlineData(1600)]
    [InlineData(1200)]
    [InlineData(5000)]
    public async Task History_AnyOrderOfCookingAndUndoing_LosesNothing(double grams)
    {
        SetupMash();
        for (var seed = 0; seed < 12; seed++)
        {
#pragma warning disable CA5394 // a repeatable order, nothing secret
            Random random = new(seed);
            _ = Pantry.UseUp("KARTOFFELN");
            AtHome("Kartoffeln", grams);
            List<string> steps = [];
            for (var step = 0; step < 8; step++)
            {
                var entries = Home.History.Recent(DateTimeOffset.UtcNow);
                var pick = random.Next(5);
                if (pick < 2 || entries.Count == 0)
                {
                    steps.Add(pick == 0 ? "gratin" : "mash");
                    _ = pick == 0 ? await FinishAsync() : await FinishMashAsync();
                }
                else
                {
                    var entry = entries[random.Next(entries.Count)];
                    steps.Add($"{(entry.IsUndone ? "redo" : "undo")} {entry.RecipeId}");
                    _ = await UndoAsync(entry.Id, entry.IsUndone ? HistoryEndpoints.RedoPath : HistoryEndpoints.UndoPath);
                }
            }

            foreach (var entry in Home.History.Recent(DateTimeOffset.UtcNow).Where(e => !e.IsUndone).OrderBy(_ => random.Next()).ToList())
            {
                _ = await UndoAsync(entry.Id);
            }
#pragma warning restore CA5394

            var played = $"seed {seed}: {string.Join(", ", steps)}";
            Assert.True(Home.History.Recent(DateTimeOffset.UtcNow).All(e => e.IsUndone), played);
            Assert.True(Pantry.All() is [{ Opened: null, Amounts: [{ Unit: "g" } amount] }] && Math.Abs(amount.Amount - grams) < 0.01,
                $"{played} -> {string.Join("; ", Pantry.All().Select(p => $"{string.Join(", ", p.Amounts)}, opened {p.Opened}"))}");
            File.Delete(Path.Combine(_dir, HistoryStore.FileName));
            File.Delete(Path.Combine(_dir, CookedStore.FileName));
        }
    }

    [Fact]
    public async Task History_CookedAnew_KeepsTheUndoneOneAway()
    {
        AtHome("Kartoffeln", 2000);
        _ = await FinishAsync();
        var first = Newest.Id;
        _ = await UndoAsync(first);
        _ = await FinishAsync();

        _ = await UndoAsync(first, HistoryEndpoints.RedoPath);

        Assert.Equal([new PantryAmount(1200, "g")], Pantry.All()[0].Amounts);
        Assert.DoesNotContain(HistoryEndpoints.RedoPath, await HistoryPageAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task History_CookedAndUsedUpByHandSince_OffersNoUndo()
    {
        AtHome("Kartoffeln", 1000);
        _ = await FinishAsync();
        _ = Pantry.UseUp("KARTOFFELN");

        var page = await HistoryPageAsync();
        Assert.Contains("Seither geändert", page, StringComparison.Ordinal);
        Assert.DoesNotContain(HistoryEndpoints.UndoPath, page, StringComparison.Ordinal);
        _ = await UndoAsync(Newest.Id);
        Assert.False(Newest.IsUndone);
    }

    [Fact]
    public async Task Pantry_LeadsToTheHistory_AndBack()
    {
        AtHome("Kartoffeln", 1000);
        Assert.DoesNotContain("data-history-link", await TextAsync(PantryEndpoints.PagePath), StringComparison.Ordinal);
        _ = await FinishAsync();

        Assert.Contains(HistoryEndpoints.FromPantryPath, await TextAsync(PantryEndpoints.PagePath), StringComparison.Ordinal);
        Assert.Contains($"href=\"{PantryEndpoints.PagePath}\" class=\"back-link\"", await TextAsync(HistoryEndpoints.FromPantryPath), StringComparison.Ordinal);
    }

    [Fact]
    public async Task History_MovedHome_ComesBackToTheList_AlsoWhenItsRecipeIsGone()
    {
        _ = await PostAsync("/recipe/gratin", "/shopping/recipes", new() { ["recipeId"] = "gratin" });
        foreach (var line in Home.ShoppingList.GetAll())
        {
            Home.ShoppingList.Toggle(ShoppingList.KeyOf(line.Name));
        }

        _ = await PostAsync(ShoppingEndpoints.PagePath, PantryEndpoints.PutAwayPath, []);
        Assert.Equal(2, Pantry.All().Count);
        Home.Extras.SetDeleted("gratin", DateTimeOffset.UtcNow);

        _ = await UndoAsync(Newest.Id);

        Assert.Empty(Pantry.All());
        Assert.Equal(2, Home.ShoppingList.GetAll().Count);
        Assert.DoesNotContain("Bleibt", await HistoryPageAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task History_LinesOfARecipeThatNoLongerExists_AreNotPutBack()
    {
        ShoppingEntry line = new("1", "Lauch", 100, "g", null, [], false, "purged", "Suppe", false);
        var entry = Home.Record(HistorySource.RecipeOnList, DateTimeOffset.UtcNow, () => Home.ShoppingList.SetRecipe("purged", [line]))!;
        _ = await UndoAsync(entry.Id);
        Assert.Empty(Home.ShoppingList.GetAll());

        _ = await UndoAsync(entry.Id, HistoryEndpoints.RedoPath);

        Assert.Empty(Home.ShoppingList.GetAll());
        Assert.DoesNotContain(HistoryEndpoints.RedoPath, await HistoryPageAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task History_WhenOnlyALeftOutLineIsUntouched_OffersNoUndo()
    {
        ShoppingEntry bought = new("1", "Lauch", 100, "g", null, [], false, "gratin", "Kartoffelgratin", false);
        var entry = Home.Record(HistorySource.RecipeOnList, DateTimeOffset.UtcNow,
            () => Home.ShoppingList.SetRecipe("gratin", [bought, bought with { Id = "2", Name = "Knoblauch", LeftOut = true }]))!;
        Home.ShoppingList.Toggle(ShoppingList.KeyOf("Lauch"));

        Assert.DoesNotContain(HistoryEndpoints.UndoPath, await HistoryPageAsync(), StringComparison.Ordinal);
        _ = await UndoAsync(entry.Id);

        Assert.False(Newest.IsUndone);
        _ = Assert.Single(Home.ShoppingList.LeftOut());
    }

    [Fact]
    public async Task History_AddedRecipe_GoesToTheTrash_UnlessTheHouseholdUsedIt()
    {
        var entry = Home.RecordRecipe("gratin", "Kartoffelgratin", DateTimeOffset.UtcNow);
        Home.Extras.SetFavorite("gratin", true);
        Assert.DoesNotContain(HistoryEndpoints.UndoPath, await HistoryPageAsync(), StringComparison.Ordinal);
        _ = await UndoAsync(entry.Id);
        Assert.Null(Home.Extras.Get("gratin").DeletedAt);

        Home.Extras.SetFavorite("gratin", false);
        _ = await UndoAsync(entry.Id);
        _ = Assert.NotNull(Home.Extras.Get("gratin").DeletedAt);

        _ = await UndoAsync(entry.Id, HistoryEndpoints.RedoPath);
        Assert.Null(Home.Extras.Get("gratin").DeletedAt);

        // Deleting it would also take its lines off the list, and nothing would bring them back.
        _ = await PostAsync("/recipe/gratin", "/shopping/recipes", new() { ["recipeId"] = "gratin" });
        _ = await UndoAsync(entry.Id);
        Assert.Null(Home.Extras.Get("gratin").DeletedAt);
        Assert.Equal(2, Home.ShoppingList.GetAll().Count);
    }

    [Fact]
    public async Task History_AddedRecipe_ThatStandsForAnIngredient_IsOnlyDeletedOnItsPage()
    {
        var entry = Home.RecordRecipe("gratin", "Kartoffelgratin", DateTimeOffset.UtcNow);
        _query.Links.Add(new StoredHomemadeLink("Gratin", "gratin", "Kartoffelgratin"));

        Assert.DoesNotContain(HistoryEndpoints.UndoPath, await HistoryPageAsync(), StringComparison.Ordinal);
        _ = await UndoAsync(entry.Id);

        Assert.Null(Home.Extras.Get("gratin").DeletedAt);
    }

    [Fact]
    public async Task History_LinesOfADeletedRecipe_AreNotPutBack()
    {
        var added = Home.RecordRecipe("gratin", "Kartoffelgratin", DateTimeOffset.UtcNow.AddMinutes(-1));
        _ = await PostAsync("/recipe/gratin", "/shopping/recipes", new() { ["recipeId"] = "gratin" });
        var listed = Newest.Id;
        _ = await UndoAsync(listed);
        _ = await UndoAsync(added.Id);
        _ = Assert.NotNull(Home.Extras.Get("gratin").DeletedAt);

        _ = await UndoAsync(listed, HistoryEndpoints.RedoPath);
        Assert.Empty(Home.ShoppingList.GetAll());

        _ = await UndoAsync(added.Id, HistoryEndpoints.RedoPath);
        _ = await UndoAsync(listed, HistoryEndpoints.RedoPath);
        Assert.Equal(2, Home.ShoppingList.GetAll().Count);
    }

    [Fact]
    public async Task History_UnreadableRecipes_KeepThePage_AndOfferNoUndoForThem()
    {
        var entry = Home.RecordRecipe("gratin", "Kartoffelgratin", DateTimeOffset.UtcNow);
        _query.Failure = new IOException("gone");

        var page = await HistoryPageAsync();

        Assert.Contains("Kartoffelgratin", page, StringComparison.Ordinal);
        Assert.DoesNotContain(HistoryEndpoints.UndoPath, page, StringComparison.Ordinal);
        Assert.DoesNotContain("Seither geändert", page, StringComparison.Ordinal);
        _ = await UndoAsync(entry.Id);
        Assert.Null(Home.Extras.Get("gratin").DeletedAt);
    }

    [Fact]
    public async Task History_LastPicture_IsOnTheCameraPage_OnceThereIsSomething()
    {
        Assert.DoesNotContain("history-last", await _client.GetStringAsync(new Uri(ScanEndpoints.Path, UriKind.Relative)), StringComparison.Ordinal);
        _ = await PostAsync("/recipe/gratin", "/shopping/recipes", new() { ["recipeId"] = "gratin" });

        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(ScanEndpoints.Path, UriKind.Relative)));

        Assert.Contains("Verlauf, zuletzt: Kartoffelgratin", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task History_AMeal_IsOnlyThereForWhoMaySeeTheDiary()
    {
        var meal = new DiaryEntry("m1", _robin.Id, DateTimeOffset.UtcNow, DiaryKind.Meal, Title: "Carbonara");
        Assert.True(Home.Diary.Add(meal, DateTimeOffset.UtcNow));
        var entry = Home.RecordMeal(_robin.Id, "m1", DateTimeOffset.UtcNow);
        Assert.Contains("Carbonara", await HistoryPageAsync(), StringComparison.Ordinal);
        Assert.DoesNotContain("Carbonara", await File.ReadAllTextAsync(Path.Combine(_dir, HistoryStore.FileName)), StringComparison.Ordinal);

        _ = await UndoAsync(entry.Id);
        Assert.Empty(Home.Diary.For(_robin.Id));
        _ = await UndoAsync(entry.Id, HistoryEndpoints.RedoPath);
        _ = Assert.Single(Home.Diary.For(_robin.Id));

        Home.Areas.Save(new FeatureAreaChoice([nameof(FeatureArea.Diary)], Chosen: true));
        Assert.DoesNotContain("Carbonara", await HistoryPageAsync(), StringComparison.Ordinal);
        _ = await UndoAsync(entry.Id);
        _ = Assert.Single(Home.Diary.For(_robin.Id));
    }
}
