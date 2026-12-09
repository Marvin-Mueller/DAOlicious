using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>What the today card and the daily reminder say (docs/plans/reminders.md).</summary>
public sealed class ReminderDigestTests
{
    private static readonly DateOnly Today = new(2026, 12, 8);

    private static PlannedMeal Meal(string id, string day, string party = "alle", bool fromFreezer = false, string title = "R") =>
        new(id, DateOnly.Parse(day, CultureInfo.InvariantCulture), MealSlot.Dinner, id, title, party, FromFreezer: fromFreezer);

    private static RecipeDetail Recipe(string title, params string[] fresh) =>
        new("r", title, "manual", Verdict.Green, HasUnfixableCore: false, Ingredients: [],
            Flags: [.. fresh.Select(n => new FlaggedIngredientDto(n, "defining", "Uncertain", [], true, "None", null, CanonicalName: n))],
            Instructions: []);

    private static bool Everyone(PlannedMeal m) => true;

    [Fact]
    public void FishInTwoDays_IsAFreshLine_AndFrozenFishTomorrow_IsAThawLine()
    {
        var recipes = new Dictionary<string, RecipeDetail>
        {
            ["fish"] = Recipe("Fischcurry", "Kabeljau"),
            ["salmon"] = Recipe("Lachs im Ofen", "Lachs"),
        };
        IReadOnlyList<PantryItem> pantry = [new(ShoppingList.KeyOf("Lachs"), "Lachs", [], "frozen", Today)];

        var lines = ReminderDigest.For(
            [Meal("fish", "2026-12-10"), Meal("salmon", "2026-12-09")], Today, Everyone, m => recipes[m.RecipeId], pantry);

        Assert.Equal(["Lachs"], lines.Thaw);
        var fresh = Assert.Single(lines.Fresh);
        Assert.Equal(new DateOnly(2026, 12, 10), fresh.Day);
        Assert.Equal(["Kabeljau"], fresh.Items);
        Assert.False(lines.IsEmpty);
    }

    [Fact]
    public void ADishFromTheFreezer_IsThawedByItsTitle()
    {
        var lines = ReminderDigest.For(
            [Meal("bolo", "2026-12-09", fromFreezer: true, title: "Bolognese")], Today, Everyone, _ => null, []);

        Assert.Equal(["Bolognese"], lines.Thaw);
    }

    [Fact]
    public void WithoutAHistamineSensitiveParty_NothingIsSaid()
    {
        var lines = ReminderDigest.For([Meal("fish", "2026-12-10")], Today, _ => false, _ => Recipe("F", "Kabeljau"), []);

        Assert.True(lines.IsEmpty);
    }

    [Fact]
    public void APersonGetsOnlyTheMealsOfTheirParty()
    {
        IReadOnlyList<PlannedMeal> plan = [Meal("mine", "2026-12-10", party: "p1"), Meal("theirs", "2026-12-11", party: "p2")];

        var lines = ReminderDigest.For(plan, Today, Everyone, m => Recipe(m.Id, "Kabeljau"), [], m => m.AudienceKey == "p1");

        Assert.Equal([new DateOnly(2026, 12, 10)], lines.Fresh.Select(f => f.Day));
    }

    [Fact]
    public void OnlyKeepsTheChosenKinds()
    {
        var lines = new ReminderLines(["Lachs"], [new FreshLine(Today.AddDays(2), ["Kabeljau"])]);

        Assert.Empty(lines.Only([ReminderKind.Fresh]).Thaw);
        Assert.Empty(lines.Only([ReminderKind.Thaw]).Fresh);
        Assert.True(lines.Only([]).IsEmpty);
    }
}
