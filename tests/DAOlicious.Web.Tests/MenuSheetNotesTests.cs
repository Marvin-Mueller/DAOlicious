using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Tests;

/// <summary>What a printed recipe sheet says besides its lines (docs/features/menu-booklet.md point 4).</summary>
public sealed partial class MealPlanEndpointsTests
{
    [Fact]
    public async Task Menu_UnknownPortions_SaysHowOftenToCook_AsTheListBuysIt()
    {
        var tomorrow = _today.AddDays(1);
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        Assert.DoesNotContain("Koch das Rezept", await MenuPage(Days(0, 0)), StringComparison.Ordinal);

        _ = _plan.Add(tomorrow, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        _plan.SetLeftovers(Assert.Single(_plan.GetAll(), m => m.Day == tomorrow).Id, true, _today);

        var page = await MenuPage(Days(0, 1));
        Assert.Contains("Koch das Rezept 2-mal", page, StringComparison.Ordinal);
        Assert.Contains("1600 g", page[page.IndexOf("data-testid=\"menu-shopping\"", StringComparison.Ordinal)..], StringComparison.Ordinal);

        _query.Setup("gratin", _query.GetById("gratin")! with { Servings = 2 });
        Assert.DoesNotContain("Koch das Rezept", await MenuPage(Days(0, 1)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_UnknownPortions_CountsTheFreezerAsOneMoreCooking()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        _plan.SaveBatch(Assert.Single(_plan.GetAll()).Id, [], 2, _today);

        var page = await MenuPage(Days(0, 0));

        Assert.Contains("Koch das Rezept 2-mal", page, StringComparison.Ordinal);
        Assert.Contains("1600 g", page[page.IndexOf("data-testid=\"menu-shopping\"", StringComparison.Ordinal)..], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Menu_CookedAWeekBefore_NamesTheDate()
    {
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", _robin.Id, _today);
        _plan.SaveBatch(Assert.Single(_plan.GetAll()).Id, [_today.AddDays(7)], 0, _today);

        var date = _today.ToString("M", CultureInfo.GetCultureInfo("de-CH"));
        var page = await MenuPage(Days(7, 7));

        Assert.Matches($"Vorgekocht am [A-Za-z]+, {date}", page);
    }

    [Fact]
    public async Task Menu_SubstituteForSomeOfTheTable_SaysForWhom()
    {
        var kim = _people.Save(null, "Kim", new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Milk));
        var cream = new SubstitutionDto("Laktosefreie Sahne", "Any", "Acceptable", "", Remaining: new LoadDto("WellTolerated", false, "None", ["Milk"], []));
        var gratin = _query.GetById("gratin")!;
        _query.Setup("gratin", gratin with
        {
            Flags = [new("Sahne", "Supporting", "WellTolerated", [], false, "High", cream, Contains: ["Milk"], Alternatives: [cream], CanonicalName: "sahne")],
        });
        _ = _plan.Add(_today, MealSlot.Dinner, "gratin", "Kartoffelgratin", $"{_robin.Id},{kim.Id}", _today);

        Assert.Contains("Für Robin geht Laktosefreie Sahne, für Kim bleibt es ein Problem.", await MenuPage(Days(0, 0)), StringComparison.Ordinal);
    }
}
