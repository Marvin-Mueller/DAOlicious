#if (ANDROID || IOS) && APP_SCREENS
using DAOlicious.App.Demo;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Widgets;

namespace DAOlicious.App.Widgets;

/// <summary>Made-up content for the pictures of the widgets (<c>scripts/app-screens.sh</c>). Store builds do not contain this.</summary>
internal static class WidgetSamples
{
    /// <summary>The address that shows the widgets at their usual sizes.</summary>
    public const string Path = "/widgets";

    /// <summary>The address that shows them where room is short, in German, which has the longest words.</summary>
    public const string SmallPath = "/widgets/small";

    /// <summary>Two dishes and a list.</summary>
    /// <param name="texts">The words.</param>
    public static HomeGlance Usual(Texts texts)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var recipes = DemoRecipes.Samples.Recipes.Select(stored => stored.Recipe).ToList();
        var meals = recipes.Take(2).Select((recipe, i) =>
            new PlannedMeal($"{i}", today, i == 0 ? MealSlot.Lunch : MealSlot.Dinner, recipe.Id, recipe.Title, i == 0 ? "robin" : PartySelection.AllKey));
        PersonProfile[] people = [new("robin", "Robin", IntoleranceSettings.Default), new("alex", "Alex", IntoleranceSettings.Default)];
        (string Name, string Quantity)[] lines =
            [("Hirse", "200 g"), ("Zucchini", "2"), ("Karotten", "2"), ("Laktosefreier Rahm", "2 dl"), ("Olivenöl", ""), ("Kürbis", "800 g"), ("Reis", "")];
        return HomeGlance.Of(
            [.. meals],
            [.. lines.Select(line => new ShoppingLine(line.Name, line.Name, line.Quantity, [], line.Name == "Zucchini" ? ["Robin"] : [], line.Name == "Zucchini", [], Done: false))],
            today, people.Length, key => PartySelection.Resolve(key, null, people, []), id => recipes.Find(recipe => recipe.Id == id), texts);
    }

    /// <summary>The longest verdict for the longest party, and a warned line first.</summary>
    /// <param name="texts">The words.</param>
    public static HomeGlance Tight(Texts texts)
    {
        var usual = Usual(texts);
        var red = usual.Dishes[0] with { Title = "Shakshuka mit Feta", Tone = "stop", Verdict = texts["Verdict.Red"], Party = texts["Audience.Everyone"] };
        return usual with { Dishes = [red, usual.Dishes[1]], Lines = [.. usual.Lines.OrderByDescending(line => line.Warning is not null)] };
    }

    /// <summary>The second line in several units.</summary>
    /// <param name="glance">The glance to change.</param>
    public static HomeGlance LongQuantity(HomeGlance glance) =>
        glance with { Lines = [.. glance.Lines.Select((line, i) => i == 1 ? line with { Quantity = "200 g + 2 EL + 1 Bund" } : line)] };
}
#endif
