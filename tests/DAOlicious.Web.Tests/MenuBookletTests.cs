using System.Globalization;
using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>Which days a printed menu covers (docs/features/menu-booklet.md).</summary>
public sealed class MenuRangeTests
{
    private static readonly DateOnly Tuesday = new(2026, 12, 22);

    private static PlannedMeal On(int day) => new($"m{day}", new DateOnly(2026, 12, day), MealSlot.Dinner, "r", "R", "alle");

    [Fact]
    public void AWeek_IsCutToItsDaysWithDishes_FromToday()
    {
        var range = MenuRange.For(new DateOnly(2026, 12, 21), null, null, [On(21), On(24), On(26), On(29)], Tuesday);

        Assert.Equal((new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 26)), (range.From, range.To));
    }

    [Fact]
    public void AWeekWithOnlyPastDishes_ShowsThem_AndAnEmptyOneIsWhole()
    {
        var past = MenuRange.For(null, null, null, [On(21)], Tuesday);
        var empty = MenuRange.For(null, null, null, [], Tuesday);

        Assert.Equal((new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 21)), (past.From, past.To));
        Assert.Equal((new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 27)), (empty.From, empty.To));
    }

    [Theory]
    // The first day was changed (the form showed the 22nd): it stays, the last one moves along.
    [InlineData("2027-01-04", "2026-12-27", "2027-01-04", "2027-01-04")]
    [InlineData("2026-12-01", "2026-12-27", "2026-12-01", "2026-12-14")]
    // The last day was changed: it stays, the first one moves along.
    [InlineData("2026-12-22", "2026-12-20", "2026-12-20", "2026-12-20")]
    [InlineData("2026-12-22", "2027-01-10", "2026-12-28", "2027-01-10")]
    [InlineData("2026-12-22", "2026-12-27", "2026-12-22", "2026-12-27")]
    public void GivenDays_Count_AndTheDayNotChangedMovesAlong(string from, string to, string first, string last)
    {
        static DateOnly Day(string iso)
        {
            return DateOnly.ParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        var range = MenuRange.For(Day(from), Day(to), Tuesday, [], Tuesday);

        Assert.Equal((Day(first), Day(last)), (range.From, range.To));
    }
}

/// <summary>The menu page over the week plan.</summary>
public sealed partial class MealPlanEndpointsTests
{
    private async Task<string> MenuPage(string query) =>
        WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/week/menu{query}", UriKind.Relative)));

    private static int Count(string page, string part) => page.Split(part).Length - 1;

    private string Days(int from, int to) => $"?from={MealPlanEndpoints.Iso(_today.AddDays(from))}&to={MealPlanEndpoints.Iso(_today.AddDays(to))}";

    [Fact]
    public async Task Menu_PrintsOverviewRecipesAndList_WithTheSubstituteInPlace()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);

        var page = await MenuPage(Days(0, 0) + "&title=Festessen");

        Assert.Contains("Festessen", page, StringComparison.Ordinal);
        Assert.Equal(1, Count(page, "data-testid=\"menu-cover\""));
        Assert.Equal(1, Count(page, "data-testid=\"menu-recipe\""));
        Assert.Contains("Laktosefreie Sahne", page, StringComparison.Ordinal);
        Assert.Contains("statt Sahne", page, StringComparison.Ordinal);
        Assert.Contains("data-testid=\"menu-shopping\"", page, StringComparison.Ordinal);
        Assert.Contains("Kein medizinisches Versprechen", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_TheSameDishForTheSamePeople_HasOneRecipe_AnotherPartyItsOwn()
    {
        _ = _plan.Add(_today, MealSlot.Lunch, "gratin", "Kartoffelgratin", _robin.Id, _today);
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        Assert.Equal(1, Count(await MenuPage(Days(0, 0)), "data-testid=\"menu-recipe\""));

        _ = _plan.Add(_today.AddDays(1), MealSlot.Dinner, "gratin", "Kartoffelgratin", DAOlicious.Web.Profiles.ProfileStore.DefaultId, _today);
        Assert.Equal(2, Count(await MenuPage(Days(0, 1)), "data-testid=\"menu-recipe\""));
    }

    [Fact]
    public async Task Menu_PartsSwitchedOff_LeaveOnlyTheOverview()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);

        var page = await MenuPage(Days(0, 0) + "&show=menu");

        Assert.Contains("data-testid=\"menu-cover\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-testid=\"menu-recipe\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-testid=\"menu-shopping\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_OfAnOccasion_IsACard_WithOnlyThatMeal()
    {
        _ = _plan.Add(_today, MealSlot.Lunch, "other", "Mittagssuppe", _robin.Id, _today);
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        var occasion = new OccasionStore(new HouseholdFolder(_dir)).Set(_today, MealSlot.Dinner, "Geburtstag", new TimeOnly(18, 30), _today)!;

        var page = await MenuPage($"?occasion={occasion.Id}");

        Assert.Contains("menu-cover--card", page, StringComparison.Ordinal);
        Assert.Contains("Geburtstag", page, StringComparison.Ordinal);
        Assert.Contains("Hauptgang", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Mittagssuppe", page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-testid=\"menu-recipe\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Week_ShowsTheMenuItself_OnlyWhereSeveralDishesMakeAMeal()
    {
        _ = _plan.Add(_today, MealSlot.Lunch, "other", "Mittagssuppe", _robin.Id, _today);
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        Assert.DoesNotContain("data-testid=\"menu-tile\"", await WeekPage(), StringComparison.Ordinal);

        _ = _plan.Add(_today, MealSlot.Dinner, "salat", "Gurkensalat", _robin.Id, _today);
        var tile = MenuTile(await WeekPage());
        Assert.Contains(Days(0, 0), tile, StringComparison.Ordinal);
        Assert.Contains("Gurkensalat", tile, StringComparison.Ordinal);
        Assert.Contains("Mittagssuppe", tile, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Menü für ", tile, StringComparison.Ordinal);

        // A name for a meal without a dish has no card of its own, so the day keeps its menu.
        var occasions = new OccasionStore(new HouseholdFolder(_dir));
        _ = occasions.Set(_today, MealSlot.Breakfast, "Brunch", new TimeOnly(10, 0), _today);
        Assert.Contains(Days(0, 0), MenuTile(await WeekPage()), StringComparison.Ordinal);

        var occasion = occasions.Set(_today, MealSlot.Dinner, "Geburtstag", new TimeOnly(18, 30), _today)!;
        var week = await WeekPage();
        tile = MenuTile(week);
        Assert.Equal(1, Count(week, "data-testid=\"menu-tile\""));
        Assert.Contains($"?occasion={occasion.Id}", tile, StringComparison.Ordinal);
        Assert.Contains("Geburtstag", tile, StringComparison.Ordinal);
        Assert.DoesNotContain("Mittagssuppe", tile, StringComparison.Ordinal);
    }

    private async Task<string> WeekPage() => WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/week", UriKind.Relative)));

    private static string MenuTile(string page)
    {
        var end = page.IndexOf("data-testid=\"menu-tile\"", StringComparison.Ordinal);
        var start = page.LastIndexOf("<a ", end, StringComparison.Ordinal);
        return page[start..page.IndexOf("</a>", end, StringComparison.Ordinal)];
    }

    [Theory]
    [InlineData("")]
    [InlineData("?from=x&to=y&occasion=nope")]
    [InlineData("?from=9999-12-31")]
    [InlineData("?from=0001-01-01&to=9999-12-31")]
    public async Task Menu_WithoutDishes_SaysSo(string query) =>
        Assert.Contains("Noch keine Gerichte", await MenuPage(query), StringComparison.Ordinal);

    [Fact]
    public async Task Menu_OverviewWarns_WhenTheDishSuitsOnlyThoseOfItsOwnMeal()
    {
        // Luca eats it fresh, Robin the leftovers tomorrow: the pot has to suit both.
        _query.Setup("shakshuka", new RecipeDetail(
            "shakshuka", "Shakshuka", "manual", Verdict.Red, true,
            [new("400 g Tomaten", "tomate", 400, "g", "Defining")],
            [new("Tomaten", "defining", "PoorlyTolerated", [], false, "High", null, CanonicalName: "tomate")],
            []));
        var tomorrow = _today.AddDays(1);
        _ = _people.Save(ProfileStore.DefaultId, "Luca", new IntoleranceSettings(false, false, true));
        _ = _people.Save(_robin.Id, "Robin", new IntoleranceSettings(true, true, true));
        _ = _plan.Add(_today, MealSlot.Dinner, "shakshuka", "Shakshuka", ProfileStore.DefaultId, _today);
        Assert.DoesNotContain("Passt nicht", await MenuPage(Days(0, 0) + "&show=menu&tolerance=off&tolerance=yes"), StringComparison.Ordinal);

        _ = _plan.Add(tomorrow, MealSlot.Dinner, "shakshuka", "Shakshuka", _robin.Id, _today);
        _ = await MarkLeftoversAsync(Assert.Single(_plan.GetAll(), m => m.Day == tomorrow).Id, tomorrow);

        Assert.Contains("Passt nicht", await MenuPage(Days(0, 0) + "&show=menu&tolerance=off&tolerance=yes"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_WrittenVersion_KeepsTheRecipesVerdictAndTime_AndSaysWhatChanged()
    {
        _query.Setup("written", _query.GetById("gratin")! with { Id = "written", Instructions = ["Sahne erhitzen."], TotalTimeMinutes = 35 });
        _query.WrittenVariants["written"] =
        [
            new(StoredVariant.OriginalBase, "0=Laktosefreie Sahne", Verdict.Green,
                [new(new("200 ml Laktosefreie Sahne", "laktosefreie sahne", 200, "ml", "Supporting"), 0)],
                [], ["Laktosefreie Sahne nur leicht erwärmen."], [], null, null, null, null, false, "hash", "2026-12-08T10:00:00Z"),
        ];
        _ = _plan.Add(_today, MealSlot.Dinner, "written", "Kartoffelgratin", _robin.Id, _today);

        var page = await MenuPage(Days(0, 0));

        Assert.Contains("nur leicht erwärmen", page, StringComparison.Ordinal);
        Assert.Contains("Mit Anpassung", page, StringComparison.Ordinal);
        Assert.Contains("Mit angepassten Schritten und Zeiten", page, StringComparison.Ordinal);
        Assert.Contains("Ersetzt: Laktosefreie Sahne statt Sahne", page, StringComparison.Ordinal);
        Assert.Contains("35 Min", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_NamesThePortionsItsAmountsAreFor_LikeTheShoppingList()
    {
        // 2.5 portions: the sheet and the list both say 3 of the recipe's 4.
        AddToddlerAndStew();
        _ = _plan.Add(_today, MealSlot.Dinner, "eintopf", "Kartoffeleintopf", AudienceResolver.AllKey, _today);

        var page = await MenuPage(Days(0, 0));

        Assert.Contains("3 Portionen", page, StringComparison.Ordinal);
        Assert.Equal(2, Count(page, "600 g"));
    }

    [Fact]
    public async Task Menu_DishAlreadyCooked_IsNotBought()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        Assert.Contains("menu-shopping", await MenuPage(Days(0, 1)), StringComparison.Ordinal);

        _ = _plan.PlanLeftovers(new PlannedMeal("", _today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id), _today);

        var page = await MenuPage(Days(0, 1));
        Assert.Contains("Kartoffelgratin", page, StringComparison.Ordinal);
        Assert.DoesNotContain("menu-shopping", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_PortionTakenOut_CountsWhoEatsTwice_AndNoWrittenVersion()
    {
        _ = _people.Save(ProfileStore.DefaultId, "Luca", new IntoleranceSettings(false, false, true));
        var coconut = new SubstitutionDto("Kokosmilch", "Any", "Acceptable", "", Remaining: new LoadDto("WellTolerated", false, "None", [], []));
        var pasta = new RecipeDetail(
            "pasta", "Pasta", "manual", Verdict.Yellow, false,
            [
                new("300 g Crème fraîche", "crème fraîche", 300, "g", "Supporting", Split: new SplitPoint(1, SplitKind.Pot)),
                new("200 ml Sahne", "sahne", 200, "ml", "Supporting"),
            ],
            [
                new("Crème fraîche", "Supporting", "WellTolerated", [], false, "High", coconut, Contains: ["Milk"], Alternatives: [coconut], CanonicalName: "crème fraîche"),
                .. _query.GetById("gratin")!.Flags,
            ],
            ["Pasta kochen."])
        { Servings = 3, SplitPicks = ["crème fraîche"] };
        _query.Setup("pasta", pasta);
        var tomorrow = _today.AddDays(1);
        _ = _plan.Add(_today, MealSlot.Dinner, "pasta", "Pasta", $"{ProfileStore.DefaultId},{_robin.Id}", _today);
        _ = _plan.Add(tomorrow, MealSlot.Dinner, "pasta", "Pasta", _robin.Id, _today);
        _ = await MarkLeftoversAsync(Assert.Single(_plan.GetAll(), m => m.Day == tomorrow).Id, tomorrow);

        // Robin eats two of the three portions.
        const string portion = "Für Robin: 200 g Kokosmilch";
        const string takeOut = "Die Portion für Robin abnehmen, bevor Crème fraîche dazukommt. " + portion;
        var page = await MenuPage(Days(0, 1));
        // Once at its line, and with what to do at the step that adds it.
        Assert.Equal(2, Count(page, portion));
        Assert.Contains(takeOut, page[page.IndexOf("menu-recipe__steps", StringComparison.Ordinal)..], StringComparison.Ordinal);

        foreach (var (kind, text) in new[]
        {
            (SplitKind.Dish, "Die Portion für Robin in eine eigene kleine Form geben, bevor Crème fraîche dazukommt. " + portion),
            (SplitKind.Serve, "Für Robin ohne Crème fraîche anrichten. " + portion),
        })
        {
            _query.Setup("pasta", pasta with { Ingredients = [pasta.Ingredients[0] with { Split = new SplitPoint(1, kind) }, pasta.Ingredients[1]] });
            Assert.Contains(text, await MenuPage(Days(0, 1)), StringComparison.Ordinal);
        }

        _query.Setup("pasta", pasta);

        var swaps = WrittenVariants.SwapKeyOf(AdaptedRecipe.For(pasta.EvaluatedFor([_robin.Settings]))!);
        _query.WrittenVariants["pasta"] =
        [
            new(StoredVariant.OriginalBase, swaps, Verdict.Yellow,
                [new(pasta.Ingredients[0], 0), new(new("200 ml Laktosefreie Sahne", "laktosefreie sahne", 200, "ml", "Supporting"), 1)],
                [pasta.Flags[0]], ["Laktosefreie Sahne nur leicht erwärmen."], [], null, null, null, null, false, "hash", "2026-12-08T10:00:00Z"),
        ];
        var written = await MenuPage(Days(0, 1));
        // It replaces its lines for the whole table, so the recipe is adapted line by line instead.
        Assert.DoesNotContain("nur leicht erwärmen", written, StringComparison.Ordinal);
        Assert.Contains(takeOut, written[written.IndexOf("menu-recipe__steps", StringComparison.Ordinal)..], StringComparison.Ordinal);

        _query.Setup("pasta", pasta with { SplitPicks = null });
        Assert.Contains("nur leicht erwärmen", await MenuPage(Days(0, 1)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_OldRating_SaysSoOnTheSheet()
    {
        _query.Setup("old", _query.GetById("gratin")! with { Id = "old", HasLegacyFlags = true });
        _ = _people.Save(_robin.Id, "Robin", new IntoleranceSettings(false, true, true, AvoidLowLactose: true));
        _ = _plan.Add(_today, MealSlot.Dinner, "old", "Kartoffelgratin", _robin.Id, _today);

        Assert.Contains("Alte Bewertung: Kann", await MenuPage(Days(0, 0)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_WithoutTheShoppingArea_HasNoListAndNoSwitchForIt()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        new FeatureAreaStore(new HouseholdFolder(_dir)).Save(FeatureAreaChoice.With([FeatureArea.WeekPlan]));

        var page = await MenuPage(Days(0, 0) + "&show=menu&show=shopping");

        Assert.DoesNotContain("data-testid=\"menu-shopping\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"shopping\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_DefaultNameIsOnlyAPlaceholder_SoItFollowsTheDays()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        _ = new OccasionStore(new HouseholdFolder(_dir)).Set(_today, MealSlot.Dinner, "Geburtstag", new TimeOnly(18, 30), _today);

        var page = await MenuPage(Days(0, 0) + "&title=");

        // Only the title field: the sheet that saves the menu does start with the name.
        var field = page[page.IndexOf("id=\"menu-name\"", StringComparison.Ordinal)..];
        field = field[..field.IndexOf("/>", StringComparison.Ordinal)];
        Assert.Contains("placeholder=\"Geburtstag\"", field, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"Geburtstag\"", field, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_ShoppingList_NamesTheDayToBuyItFresh_NeverTomorrow()
    {
        _query.Setup("poulet", new RecipeDetail(
            "poulet", "Poulet", "manual", Verdict.Green, false,
            [new("400 g Poulet", "poulet", 400, "g", "Supporting")],
            [new("Poulet", "Supporting", "WellTolerated", [], true, "None", null, CanonicalName: "poulet")],
            []));
        _ = _people.Save(_robin.Id, "Robin", new IntoleranceSettings(true, true, true));
        var tomorrow = _today.AddDays(1);
        _ = _plan.Add(tomorrow, MealSlot.Dinner, "poulet", "Poulet", _robin.Id, _today);
        var weekday = CultureInfo.GetCultureInfo("de-CH").DateTimeFormat.GetDayName(tomorrow.DayOfWeek);

        Assert.Contains($"Für {weekday}: erst am Kochtag kaufen oder tiefgekühlt", await MenuPage(Days(0, 1)), StringComparison.Ordinal);
        // Over a week a weekday comes twice, so the date stands with it.
        Assert.Contains($"Für {weekday}, {tomorrow.Day}", await MenuPage(Days(0, 8)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_Leftovers_SayWhenTheyWereCooked_AndTheSheetHowToKeepThem()
    {
        const string freeze = "gleich nach dem Abkühlen einfrieren";
        var tomorrow = _today.AddDays(1);
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        _ = _plan.Add(tomorrow, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        _ = await MarkLeftoversAsync(Assert.Single(_plan.GetAll(), m => m.Day == tomorrow).Id, tomorrow);
        var cookedOn = $"Vorgekocht am {CultureInfo.GetCultureInfo("de-CH").DateTimeFormat.GetDayName(_today.DayOfWeek)}";

        var page = Sheets(await MenuPage(Days(0, 1)));
        Assert.Equal(1, Count(page, cookedOn));
        Assert.DoesNotContain(freeze, page, StringComparison.Ordinal);

        _ = _people.Save(_robin.Id, "Robin", new IntoleranceSettings(true, true, true));
        page = Sheets(await MenuPage(Days(0, 1)));
        Assert.Contains(cookedOn + ", aus dem Tiefkühler", page, StringComparison.Ordinal);
        Assert.Equal(1, Count(page, freeze));
        Assert.Equal(1, Count(page, "Am Vorabend in den Kühlschrank legen"));
    }

    [Fact]
    public async Task Menu_TwoOccasionsOnOneDay_EachNameTheirCourses()
    {
        var occasions = new OccasionStore(new HouseholdFolder(_dir));
        _ = _plan.Add(_today, MealSlot.Lunch, "gratin", "Kartoffelgratin", _robin.Id, _today);
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        _ = occasions.Set(_today, MealSlot.Lunch, "Taufe", new TimeOnly(12, 0), _today);
        _ = occasions.Set(_today, MealSlot.Dinner, "Geburtstag", new TimeOnly(18, 30), _today);

        var page = Sheets(await MenuPage(Days(0, 0) + "&show=menu"));

        Assert.Equal(2, Count(page, "class=\"menu-item__label\">Hauptgang"));
        // The menu is titled "Taufe" already, so only its meal is left to say.
        Assert.Contains("menu-day__occasion\">Mittagessen", page, StringComparison.Ordinal);
        Assert.Contains("menu-day__occasion\">Geburtstag · Abendessen", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_NamedAfterItsOccasion_StillSaysWhichDayItIs()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        _ = new OccasionStore(new HouseholdFolder(_dir)).Set(_today, MealSlot.Dinner, "Geburtstag", new TimeOnly(18, 30), _today);
        Assert.DoesNotContain("menu-day__occasion", await MenuPage(Days(0, 0)), StringComparison.Ordinal);

        _ = _plan.Add(_today.AddDays(1), MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);

        Assert.Contains("menu-day__occasion\">Abendessen", await MenuPage(Days(0, 1)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_IngredientListedTwice_HasNoExtraNote()
    {
        var gratin = _query.GetById("gratin")!;
        var cream = gratin.Ingredients.First(i => i.CanonicalName == "sahne");
        _query.Setup("twice", gratin with { Id = "twice", Ingredients = [.. gratin.Ingredients, cream], Flags = [.. gratin.Flags, gratin.Flags[0] with { }] });
        _ = _plan.Add(_today, MealSlot.Dinner, "twice", "Kartoffelgratin", _robin.Id, _today);

        var page = await MenuPage(Days(0, 0));

        Assert.Contains("statt Sahne", page, StringComparison.Ordinal);
        Assert.DoesNotContain("menu-recipe__note", page, StringComparison.Ordinal);
    }
}
