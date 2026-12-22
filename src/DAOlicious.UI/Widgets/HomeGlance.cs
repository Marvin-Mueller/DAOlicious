using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Widgets;

/// <summary>A planned dish on the home screen, in the words the app uses.</summary>
/// <param name="Day">The day it is planned for.</param>
/// <param name="Meal">Breakfast, lunch or dinner.</param>
/// <param name="Title">The recipe's title.</param>
/// <param name="Tone">The verdict's colour (<see cref="VerdictText.Tone"/>); null when the recipe is not on the device.</param>
/// <param name="Verdict">The verdict for the meal's own party in words; null like <paramref name="Tone"/>.</param>
/// <param name="Party">Whom the verdict is for; null when only one person ever eats, so that it can only be them.</param>
/// <param name="Path">The page a tap opens.</param>
public sealed record GlanceDish(DateOnly Day, string Meal, string Title, string? Tone, string? Verdict, string? Party, string Path);

/// <summary>An open shopping line on the home screen.</summary>
/// <param name="Name">What to buy.</param>
/// <param name="Quantity">How much, may be empty.</param>
/// <param name="Warning">"No substitute known, for Luca": somebody does not tolerate it; null without one.</param>
public sealed record GlanceLine(string Name, string Quantity, string? Warning);

/// <summary>
/// What the native app's home screen widgets show. The app writes it whenever the household on the
/// device changes. A widget only reads it: the system wakes it without the app, so it starts no
/// sync, rates nothing and holds no more of the household than it shows.
/// </summary>
/// <param name="Dishes">The dishes of today and the next days, so that a new day needs no app.</param>
/// <param name="Lines">The first open shopping lines, in the list's own order.</param>
/// <param name="Open">How many lines are open in all.</param>
/// <param name="Bought">Nothing is open because everything is ticked off, not because the list is empty.</param>
/// <param name="Until">The last day <paramref name="Dishes"/> covers; nothing is known about the days after it.</param>
/// <param name="SignedOut">Nobody is signed in, so there is nothing to show.</param>
public sealed partial record HomeGlance(
    IReadOnlyList<GlanceDish> Dishes, IReadOnlyList<GlanceLine> Lines, int Open, bool Bought, DateOnly Until, bool SignedOut = false)
{
    /// <summary>What the widgets get while nobody is signed in.</summary>
    public static HomeGlance ForNobody { get; } = new([], [], Open: 0, Bought: false, DateOnly.MaxValue, SignedOut: true);

    /// <summary>Dishes are kept for a week, like the plan's page; after that an unopened app shows none rather than old verdicts.</summary>
    private const int Days = 7;

    /// <summary>More than the tallest widget has room for.</summary>
    private const int MaxLines = 30;

    /// <summary>Puts the glance together from the household on the device.</summary>
    /// <param name="plan">The week plan.</param>
    /// <param name="list">The shopping list.</param>
    /// <param name="today">Today on this device.</param>
    /// <param name="eaters">How many people there are to plan for, guests included.</param>
    /// <param name="partyOf">Resolves a meal's "Today for" key.</param>
    /// <param name="recipeOf">The stored recipe by id, not rated; null when the device does not have it.</param>
    /// <param name="texts">The words in the device's language.</param>
    public static HomeGlance Of(
        IReadOnlyList<PlannedMeal> plan,
        IReadOnlyList<ShoppingLine> list,
        DateOnly today,
        int eaters,
        Func<string, PartySelection> partyOf,
        Func<string, RecipeDetail?> recipeOf,
        Texts texts)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(partyOf);
        ArgumentNullException.ThrowIfNull(recipeOf);
        ArgumentNullException.ThrowIfNull(texts);
        var open = ShoppingList.InWalkingOrder([.. list.Where(line => !line.Done)], walkingOrder: null);
        return new(
            [.. plan.Where(meal => meal.Day >= today && meal.Day < today.AddDays(Days))
                .OrderBy(meal => meal.Day)
                .ThenBy(meal => meal.Meal)
                .Select(meal => Dish(meal, eaters > 1, partyOf(meal.AudienceKey), recipeOf(meal.RecipeId), texts))],
            [.. ShoppingList.ByDepartment(open).SelectMany(group => group.Lines).Take(MaxLines).Select(line => Line(line, texts))],
            open.Count,
            Bought: open.Count == 0 && list.Count > 0,
            today.AddDays(Days - 1));
    }

    /// <summary>The dishes of one day, breakfast first.</summary>
    /// <param name="day">The day.</param>
    public IReadOnlyList<GlanceDish> On(DateOnly day) => [.. Dishes.Where(dish => dish.Day == day)];

    /// <summary>Whether a day without dishes really has none planned; false when the app was not open for too long.</summary>
    /// <param name="day">The day.</param>
    public bool Knows(DateOnly day) => day <= Until;

    /// <summary>Reads what <see cref="Write"/> wrote; null when there is nothing or another version wrote it.</summary>
    /// <param name="json">The written glance, may be empty.</param>
    public static HomeGlance? Read(string json)
    {
        try
        {
            return JsonSerializer.Deserialize(json, GlanceJson.Default.HomeGlance);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Writes the glance for the widgets.</summary>
    public string Write() => JsonSerializer.Serialize(this, GlanceJson.Default.HomeGlance);

    private static GlanceDish Dish(PlannedMeal meal, bool sayForWhom, PartySelection party, RecipeDetail? recipe, Texts texts)
    {
        var rated = recipe?.EvaluatedFor(party.Settings);
        return new(
            meal.Day,
            PlanDates.Meal(meal.Meal, texts),
            rated?.Title ?? meal.RecipeTitle,
            rated is null ? null : VerdictText.Tone(rated.Verdict),
            rated is null ? null : texts.Label(rated.Verdict, rated.Uncertain),
            sayForWhom ? texts.Text(PartyText.Label(party)) : null,
            rated is null ? "/week" : $"/recipe/{Uri.EscapeDataString(meal.RecipeId)}");
    }

    private static GlanceLine Line(ShoppingLine line, Texts texts) =>
        new(line.Name, line.Quantity, line.NoSubstituteKnown && line.Replaces.Count == 0 ? texts.ShoppingHint(line) : null);

    /// <summary>Source generated: the app is trimmed, reflection would find nothing.</summary>
    [JsonSourceGenerationOptions(JsonSerializerDefaults.Web, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true)]
    [JsonSerializable(typeof(HomeGlance))]
    private sealed partial class GlanceJson : JsonSerializerContext;
}
