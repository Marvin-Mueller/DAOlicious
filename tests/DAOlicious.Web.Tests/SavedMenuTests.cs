using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Menus kept under a name (docs/features/menu-booklet.md point 7).</summary>
public sealed class SavedMenuStoreTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 12, 24);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-menus-" + Guid.NewGuid().ToString("N"));

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static PlannedMeal Dish(int offset, string recipe) => new("m" + recipe, Day.AddDays(offset), MealSlot.Dinner, recipe, recipe, "alle");

    [Fact]
    public void Save_KeepsDaysAfterTheFirst_AndOnlyOccasionsWithDishes()
    {
        var store = new SavedMenuStore(new HouseholdFolder(_dir));
        var feast = new Occasion("a", Day, MealSlot.Dinner, "Festessen", new TimeOnly(18, 30));

        _ = store.Save(" Festtage ", [Dish(2, "soup"), Dish(0, "gratin")], [feast, feast with { Id = "b", Meal = MealSlot.Lunch }]);

        var menu = Assert.Single(new SavedMenuStore(new HouseholdFolder(_dir)).GetAll());
        Assert.Equal("Festtage", menu.Name);
        Assert.Equal(3, menu.Days);
        Assert.Equal([(0, "gratin"), (2, "soup")], menu.Dishes.Select(d => (d.Offset, d.RecipeId)));
        Assert.Equal(new SavedOccasion(0, MealSlot.Dinner, "Festessen", new TimeOnly(18, 30)), Assert.Single(menu.Occasions!));
    }

    [Fact]
    public void Save_SameName_Replaces_EmptyOnes_AreRefused()
    {
        var store = new SavedMenuStore(new HouseholdFolder(_dir));
        var first = store.Save("Festtage", [Dish(0, "gratin")], []);

        Assert.Equal(first!.Id, store.Save("festtage", [Dish(0, "soup")], [])!.Id);
        Assert.Null(store.Save(" ", [Dish(0, "gratin")], []));
        Assert.Null(store.Save("Leer", [], []));

        Assert.Equal("soup", Assert.Single(Assert.Single(store.GetAll()).Dishes).RecipeId);
        store.Delete(first.Id);
        Assert.Empty(store.GetAll());
    }

    [Fact]
    public void Save_LeftoversOfADishOutsideTheMenu_AreAMealOfTheirOwn()
    {
        var store = new SavedMenuStore(new HouseholdFolder(_dir));

        var menu = store.Save("Rest", [Dish(1, "gratin") with { Leftovers = true }, Dish(2, "gratin") with { Leftovers = true }], []);

        Assert.Equal([false, true], menu!.Dishes.Select(d => d.Leftovers));
    }

    [Fact]
    public void Save_KeepsTheGapsBetweenTheCourses()
    {
        var folder = new HouseholdFolder(_dir);
        var feast = new Occasion("a", Day, MealSlot.Dinner, "Festessen", new TimeOnly(18, 30), 50, 70);

        var kept = Assert.Single(new SavedMenuStore(folder).Save("Fest", [Dish(0, "gratin")], [feast])!.Occasions!);
        var again = new OccasionStore(folder).Set(Day, MealSlot.Dinner, kept.Name, kept.ServeAt, Day, kept.MainGap, kept.DessertGap);

        Assert.Equal((50, 70), (again!.MainGap, again.DessertGap));
    }

    [Fact]
    public void TheFile_IsPartOfTheBackup() => Assert.Contains(SavedMenuStore.FileName, DataFiles.NextToProfiles);
}

/// <summary>Saving, planning and deleting a menu on <c>/week/menu</c>.</summary>
public sealed partial class MealPlanEndpointsTests
{
    [Fact]
    public async Task SavedMenu_ComesBackOnAnotherDay_WithItsOccasionAndLeftovers()
    {
        var folder = new HouseholdFolder(_dir);
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        _ = _plan.Add(_today.AddDays(1), MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        _plan.SetLeftovers(_plan.GetAll().Single(m => m.Day == _today.AddDays(1)).Id, true, _today);
        _ = new OccasionStore(folder).Set(_today, MealSlot.Dinner, "Geburtstag", new TimeOnly(19, 0), _today);

        var saved = await PostAsync("/week/menu" + Days(0, 1), SavedMenuEndpoints.SavePath, new() { ["name"] = "Festtage", ["from"] = Iso(_today), ["to"] = Iso(_today.AddDays(1)) });
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var menu = Assert.Single(new SavedMenuStore(folder).GetAll());

        var planned = await PostAsync("/week/menu", SavedMenuEndpoints.PlanPath, new() { ["id"] = menu.Id, ["day"] = Iso(_today.AddDays(10)) });

        Assert.EndsWith("planned=2", planned.Headers.Location!.ToString(), StringComparison.Ordinal);
        Assert.Equal([false, true], _plan.GetAll().Where(m => m.Day >= _today.AddDays(10)).OrderBy(m => m.Day).Select(m => m.Leftovers));
        Assert.Equal("Geburtstag", new OccasionStore(folder).Find(_today.AddDays(10), MealSlot.Dinner)!.Name);
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(planned.Headers.Location));
        Assert.Contains("2 Gerichte eingeplant.", page, StringComparison.Ordinal);

        _ = await PostAsync("/week/menu", SavedMenuEndpoints.DeletePath, new() { ["id"] = menu.Id });
        Assert.Empty(new SavedMenuStore(folder).GetAll());
        Assert.Equal(4, _plan.GetAll().Count);
    }

    [Fact]
    public async Task SavedMenu_ARecipeThatIsGone_IsNamedMissing()
    {
        var menu = new SavedMenuStore(new HouseholdFolder(_dir)).Save(
            "Alt",
            [new PlannedMeal("a", _today, MealSlot.Dinner, "gratin", "Kartoffelgratin", ""), new PlannedMeal("b", _today, MealSlot.Lunch, "gone", "Weg", "")],
            [])!;

        var planned = await PostAsync("/week/menu", SavedMenuEndpoints.PlanPath, new() { ["id"] = menu.Id, ["day"] = Iso(_today) });

        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(planned.Headers.Location));
        Assert.Contains("1 Gericht eingeplant.", page, StringComparison.Ordinal);
        Assert.Contains("Nicht eingeplant: Weg.", page, StringComparison.Ordinal);
        Assert.Equal("gratin", Assert.Single(_plan.GetAll()).RecipeId);
    }

    [Fact]
    public async Task SavedMenu_APastDay_PlansNothing()
    {
        var menu = new SavedMenuStore(new HouseholdFolder(_dir)).Save("Alt", [new PlannedMeal("a", _today, MealSlot.Dinner, "gratin", "Kartoffelgratin", "")], [])!;

        _ = await PostAsync("/week/menu", SavedMenuEndpoints.PlanPath, new() { ["id"] = menu.Id, ["day"] = Iso(_today.AddDays(-1)) });

        Assert.Empty(_plan.GetAll());
        Assert.Contains("Gespeicherte Menüs", await MenuPage(""), StringComparison.Ordinal);
        // The empty week still leads to the saved menus.
        Assert.Contains("href=\"/week/menu?from=", await _client.GetStringAsync(new Uri("/week", UriKind.Relative)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SavedMenu_StartsOnlyWhereItFitsTheWindow()
    {
        var menu = new SavedMenuStore(new HouseholdFolder(_dir)).Save(
            "Drei Tage",
            [new PlannedMeal("a", _today, MealSlot.Dinner, "gratin", "Kartoffelgratin", ""), new PlannedMeal("b", _today.AddDays(2), MealSlot.Dinner, "gratin", "Kartoffelgratin", "")],
            [])!;
        var last = _today.AddDays(MealPlanEndpoints.DaysAhead - 2);
        Assert.Contains($"max=\"{Iso(last)}\"", await MenuPage(""), StringComparison.Ordinal);

        var late = await PostAsync("/week/menu", SavedMenuEndpoints.PlanPath, new() { ["id"] = menu.Id, ["day"] = Iso(last.AddDays(1)) });
        Assert.Empty(_plan.GetAll());
        Assert.Contains("passt das Menü nicht in den Plan", WebUtility.HtmlDecode(await _client.GetStringAsync(late.Headers.Location)), StringComparison.Ordinal);

        Assert.Matches($"<p class=\"hint\">Für [^<]*{_robin.Name}</p>", await MenuPage(""));
        _ = await PostAsync("/week/menu", SavedMenuEndpoints.PlanPath, new() { ["id"] = menu.Id, ["day"] = Iso(last) });
        Assert.Equal(2, _plan.GetAll().Count);
    }

    [Fact]
    public async Task SavedMenu_ARecipeInTheTrash_IsNotPlanned()
    {
        var folder = new HouseholdFolder(_dir);
        var menu = new SavedMenuStore(folder).Save("Alt", [new PlannedMeal("a", _today, MealSlot.Dinner, "gratin", "Kartoffelgratin", "")], [])!;
        new RecipeExtrasStore(Path.Combine(_dir, RecipeExtrasStore.FileName)).SetDeleted("gratin", DateTimeOffset.UnixEpoch);

        var planned = await PostAsync("/week/menu", SavedMenuEndpoints.PlanPath, new() { ["id"] = menu.Id, ["day"] = Iso(_today) });

        Assert.Empty(_plan.GetAll());
        Assert.Contains("Nicht eingeplant: Kartoffelgratin.", WebUtility.HtmlDecode(await _client.GetStringAsync(planned.Headers.Location)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SavedMenu_OccasionWithoutItsDish_LeavesTheOtherDinnerAlone()
    {
        var folder = new HouseholdFolder(_dir);
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        var menu = new SavedMenuStore(folder).Save(
            "Fest",
            [new PlannedMeal("a", _today, MealSlot.Dinner, "gone", "Weg", ""), new PlannedMeal("b", _today, MealSlot.Lunch, "gratin", "Kartoffelgratin", "")],
            [new Occasion("o", _today, MealSlot.Dinner, "Weihnachtsessen", new TimeOnly(18, 30)), new Occasion("l", _today, MealSlot.Lunch, "Brunch", new TimeOnly(11, 0))])!;

        _ = await PostAsync("/week/menu", SavedMenuEndpoints.PlanPath, new() { ["id"] = menu.Id, ["day"] = Iso(_today) });

        Assert.Null(new OccasionStore(folder).Find(_today, MealSlot.Dinner));
        Assert.Equal("Brunch", new OccasionStore(folder).Find(_today, MealSlot.Lunch)!.Name);
    }

    [Fact]
    public async Task SavedMenu_LeftoversWithoutTheirCooking_AreCookedFresh()
    {
        var gratin = new PlannedMeal("a", _today, MealSlot.Dinner, "gratin", "Kartoffelgratin", "");
        var menu = new SavedMenuStore(new HouseholdFolder(_dir)).Save("Rest", [gratin, gratin with { Id = "b", Day = _today.AddDays(1), Leftovers = true }], [])!;
        for (var i = 0; i < MealPlan.MaxPerDay; i++)
        {
            _ = _plan.Add(_today, MealSlot.Lunch, $"other{i}", "Anderes", _robin.Id, _today);
        }

        var planned = await PostAsync("/week/menu", SavedMenuEndpoints.PlanPath, new() { ["id"] = menu.Id, ["day"] = Iso(_today) });

        Assert.Contains("planned=1&missing=0", planned.Headers.Location!.ToString(), StringComparison.Ordinal);
        Assert.False(Assert.Single(_plan.GetAll(), m => m.RecipeId == "gratin").Leftovers);
    }

    [Fact]
    public async Task SavedMenu_Saving_KeepsTheChosenPartsAndTheTitle()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        var page = "/week/menu" + Days(0, 0) + "&title=Fest&show=menu&show=recipes";
        Assert.Contains("name=\"show\" value=\"menu\"", await MenuPage(Days(0, 0) + "&title=Fest&show=menu"), StringComparison.Ordinal);

        async Task<string> Save(string name)
        {
            var fields = new Dictionary<string, string>
            {
                ["name"] = name,
                ["from"] = Iso(_today),
                ["to"] = Iso(_today),
                ["title"] = "Fest",
                ["show"] = "menu",
            };
            return (await PostAsync(page, SavedMenuEndpoints.SavePath, fields)).Headers.Location!.ToString();
        }

        Assert.Contains("&title=Fest&show=menu&problem=name", await Save(" "), StringComparison.Ordinal);
        Assert.Contains("&title=Festtage&show=menu&saved=1", await Save("Festtage"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SavedMenu_NotSaved_SaysWhy()
    {
        var store = new SavedMenuStore(new HouseholdFolder(_dir));
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        async Task<string> Save(string name)
        {
            var answer = await PostAsync("/week/menu" + Days(0, 0), SavedMenuEndpoints.SavePath, new() { ["name"] = name, ["from"] = Iso(_today), ["to"] = Iso(_today) });
            return WebUtility.HtmlDecode(await _client.GetStringAsync(answer.Headers.Location));
        }

        Assert.Contains("Gib dem Menü einen Namen.", await Save("  "), StringComparison.Ordinal);
        for (var i = 0; i < SavedMenuStore.MaxMenus; i++)
        {
            _ = store.Save($"Menü {i}", _plan.GetAll(), []);
        }

        Assert.Contains("Du hast schon 100 gespeicherte Menüs.", await Save("Noch eins"), StringComparison.Ordinal);
    }
}
