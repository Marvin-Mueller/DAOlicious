using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;

namespace DAOlicious.Web.Tests;

/// <summary>Which look a printed menu gets (docs/features/menu-booklet.md point 8).</summary>
public sealed class MenuDesignTests
{
    [Theory]
    [InlineData("Weihnachtsessen", null, "christmas")]
    [InlineData("Cena de Navidad", "2026-12-12", "christmas")]
    [InlineData("Omas Geburtstag", "2026-12-25", "birthday")]
    [InlineData("Cumpleaños", null, "birthday")]
    [InlineData("SOMMERFEST", null, "summer")]
    [InlineData("Essen mit Freunden", "2026-12-24", "christmas")]
    [InlineData("Essen mit Freunden", "2026-12-27", "festive")]
    [InlineData("Menü", null, "plain")]
    [InlineData(null, null, "plain")]
    public void Suggest_GoesByTheName_ThenByTheDayOfTheOccasion(string? title, string? day, string expected) =>
        Assert.Equal(expected, MenuDesign.Suggest(title, day is null ? null : DateOnly.Parse(day, System.Globalization.CultureInfo.InvariantCulture)).Key);

    [Fact]
    public void Find_KnowsEveryDesign_AndNothingElse()
    {
        Assert.All(MenuDesign.All, d => Assert.Same(d, MenuDesign.Find(d.Key, [])));
        Assert.Null(MenuDesign.Find("nope", []));
        Assert.Null(MenuDesign.Find(null, []));
    }
}

/// <summary>Look and verdicts on the menu page.</summary>
public sealed partial class MealPlanEndpointsTests
{
    private const string Disclaimer = "Kein medizinisches Versprechen";

    /// <summary>What is printed: the first sheet and the ones behind it, without the previews and notices between them.</summary>
    private static string Sheets(string page)
    {
        const string mark = "class=\"menu-sheets";
        var first = page.IndexOf(mark, StringComparison.Ordinal);
        var end = page.IndexOf("</section>", first, StringComparison.Ordinal);
        var rest = page.IndexOf(mark, end, StringComparison.Ordinal);
        return page[first..end] + (rest < 0 ? "" : page[rest..]);
    }

    private void PlanUnfitDinner()
    {
        _query.Setup("shakshuka", new RecipeDetail(
            "shakshuka", "Shakshuka", "manual", Verdict.Red, true,
            [new("400 g Tomaten", "tomate", 400, "g", "Defining")],
            [new("Tomaten", "defining", "PoorlyTolerated", [], false, "High", null, CanonicalName: "tomate")],
            []));
        _ = _people.Save(_robin.Id, "Robin", new IntoleranceSettings(true, true, true));
        _ = _plan.Add(_today, MealSlot.Dinner, "shakshuka", "Shakshuka", _robin.Id, _today);
    }

    [Fact]
    public async Task Menu_TakesTheLookOfItsName_UntilAnotherIsPicked()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);

        Assert.Contains("menu-look--petrol", Sheets(await MenuPage(Days(0, 0) + "&title=Geburtstag")), StringComparison.Ordinal);
        Assert.Contains("menu-look--leaf", Sheets(await MenuPage(Days(0, 0) + "&title=Geburtstag&design=summer")), StringComparison.Ordinal);
        Assert.Contains("menu-look--petrol", Sheets(await MenuPage(Days(0, 0) + "&title=Geburtstag&design=nope")), StringComparison.Ordinal);
        Assert.DoesNotContain("menu-look--", Sheets(await MenuPage(Days(0, 0) + "&title=Geburtstag&design=plain")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_PrintsTheDisclaimerOnce_AndOnlyWithVerdicts()
    {
        _ = _plan.Add(_today, MealSlot.Lunch, "gratin", "Kartoffelgratin", _robin.Id, _today);
        PlanUnfitDinner();

        var booklet = Sheets(await MenuPage(Days(0, 0)));
        Assert.Equal(1, Count(booklet, Disclaimer));
        Assert.Contains("Mit Anpassung", booklet, StringComparison.Ordinal);

        var without = Sheets(await MenuPage(Days(0, 0) + "&tolerance=on"));
        Assert.DoesNotContain(Disclaimer, without, StringComparison.Ordinal);
        Assert.DoesNotContain("Mit Anpassung", without, StringComparison.Ordinal);
        Assert.DoesNotContain("Passt nicht", without, StringComparison.Ordinal);
        // Who cooks from it still needs the right version.
        Assert.Contains("statt Sahne", without, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_CardForTheTable_HasNoVerdicts_ButThePageSaysWhatDoesNotFit()
    {
        const string unfit = "Passt nicht für alle: Shakshuka";
        PlanUnfitDinner();

        var card = await MenuPage(Days(0, 0) + "&show=menu");
        Assert.Contains(unfit, card, StringComparison.Ordinal);
        Assert.DoesNotContain("Passt nicht", Sheets(card), StringComparison.Ordinal);
        Assert.DoesNotContain(Disclaimer, Sheets(card), StringComparison.Ordinal);

        var chosen = await MenuPage(Days(0, 0) + "&show=menu&tolerance=off&tolerance=yes");
        Assert.DoesNotContain(unfit, chosen, StringComparison.Ordinal);
        Assert.Contains("Passt nicht", Sheets(chosen), StringComparison.Ordinal);
        Assert.Equal(1, Count(Sheets(chosen), Disclaimer));
    }

    [Fact]
    public async Task Menu_LeftoversCookedBeforeTheMenu_SayOnTheOverviewThatTheyDoNotFit()
    {
        var tomorrow = _today.AddDays(1);
        PlanUnfitDinner();
        _ = _plan.Add(tomorrow, MealSlot.Dinner, "shakshuka", "Shakshuka", _robin.Id, _today);
        _ = await MarkLeftoversAsync(Assert.Single(_plan.GetAll(), m => m.Day == tomorrow).Id, tomorrow);

        // No sheet of its own on that day, so the overview is the only place left.
        var alone = Sheets(await MenuPage(Days(1, 1)));
        Assert.DoesNotContain("data-testid=\"menu-recipe\"", alone, StringComparison.Ordinal);
        Assert.Contains("Passt nicht", alone, StringComparison.Ordinal);
        Assert.Equal(1, Count(alone, Disclaimer));

        // Beside a recipe with a sheet the disclaimer still prints once.
        _ = _plan.Add(tomorrow, MealSlot.Lunch, "gratin", "Kartoffelgratin", _robin.Id, _today);
        var both = Sheets(await MenuPage(Days(1, 1)));
        Assert.Contains("Passt nicht", both, StringComparison.Ordinal);
        Assert.Equal(1, Count(both, Disclaimer));
    }

    [Fact]
    public async Task Menu_RecipeOverSeveralPages_HasTheDisclaimerInItsText()
    {
        _query.Setup("gratin", _query.GetById("gratin")! with { Instructions = [.. Enumerable.Repeat("Sahne erhitzen.", 30)] });
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);

        var sheets = Sheets(await MenuPage(Days(0, 0)));

        Assert.Contains("menu-paper--flow", sheets, StringComparison.Ordinal);
        Assert.Matches($"menu-recipe__disclaimer\">[^<]*{Disclaimer}", sheets);
        Assert.Equal(1, Count(sheets, Disclaimer));
    }

    [Theory]
    // The switch was not touched, only the recipes were: the verdicts follow them.
    [InlineData("&show=menu&tolerance=on&tolerance=yes", false)]
    [InlineData("&show=menu&show=recipes&tolerance=off", true)]
    // Moved by hand, it stays.
    [InlineData("&show=menu&show=recipes&tolerance=on", false)]
    [InlineData("&show=menu&tolerance=off&tolerance=yes", true)]
    public async Task Menu_VerdictSwitch_CountsOnlyWhenMoved(string query, bool printed)
    {
        PlanUnfitDinner();

        Assert.Equal(printed, Sheets(await MenuPage(Days(0, 0) + query)).Contains(Disclaimer, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Menu_RecipeWithoutAPhoto_OpensWithTheDrawing()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);

        Assert.Contains("menu-paper__art", Sheets(await MenuPage(Days(0, 0) + "&design=christmas")), StringComparison.Ordinal);
        var plain = Sheets(await MenuPage(Days(0, 0) + "&design=plain"));
        Assert.DoesNotContain("menu-paper__art", plain, StringComparison.Ordinal);
        Assert.Contains("menu-recipe--brief", plain, StringComparison.Ordinal);
        Assert.Contains("menu-paper__numeral", plain, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_Step_NamesTheSubstituteFirst()
    {
        _query.Setup("gratin", _query.GetById("gratin")! with { Instructions = ["Sahne erhitzen."] });
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);

        Assert.Matches("<mark class=\"adapted\">[^<]+</mark> \\(statt Sahne\\) erhitzen", await MenuPage(Days(0, 0)));
    }

    [Fact]
    public async Task Menu_ShoppingList_LeavesOutWhatTheSheetLeavesOut()
    {
        _ = _people.Save(_robin.Id, "Robin", new IntoleranceSettings(true, true, true));
        var gratin = _query.GetById("gratin")!;
        _query.Setup("gratin", gratin with
        {
            Ingredients = [.. gratin.Ingredients, new RecipeIngredientDto("1 Knoblauchzehe", "knoblauch", 1, null, "Supporting")],
            Flags = [.. gratin.Flags, new("Knoblauch frisch", "Supporting", "PoorlyTolerated", [], false, "None", null, CanonicalName: "knoblauch")],
        });
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);

        var page = await MenuPage(Days(0, 0));
        var list = page.IndexOf("data-testid=\"menu-shopping\"", StringComparison.Ordinal);

        Assert.Contains("Weggelassen: Knoblauchzehe", page[..list], StringComparison.Ordinal);
        Assert.DoesNotContain("Knoblauch", page[list..], StringComparison.Ordinal);
    }

    [Fact]
    public void Menu_Address_KeepsLookAndVerdictChoice()
    {
        var range = new MenuRange(_today, _today, null);

        var href = DAOlicious.Web.Components.Pages.MenuBookletPage.Href(range, "Fest", ["menu"], "summer", ["off", "yes"]);

        Assert.EndsWith("&title=Fest&show=menu&tolerance=off&tolerance=yes&design=summer", href, StringComparison.Ordinal);
        Assert.DoesNotContain("design", DAOlicious.Web.Components.Pages.MenuBookletPage.Href(range, null, design: "nope"), StringComparison.Ordinal);
    }
}
