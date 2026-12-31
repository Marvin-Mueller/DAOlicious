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
