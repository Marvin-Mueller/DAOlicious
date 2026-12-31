using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Planning;

/// <summary>Who eats a planned meal.</summary>
/// <param name="People">The people of its "Today for" key.</param>
/// <param name="Label">What they are called together.</param>
public sealed record MealParty(IReadOnlyList<PersonProfile> People, TextRef Label)
{
    /// <summary>Whether someone among them watches histamine.</summary>
    public bool HistamineActive => People.Any(p => p.Settings.HistamineActive);

    /// <summary>The party a "Today for" key resolved to.</summary>
    /// <param name="party">The resolved key.</param>
    public static MealParty Of(PartySelection party)
    {
        ArgumentNullException.ThrowIfNull(party);
        return new(party.People, PartyText.Label(party));
    }
}

/// <summary>A planned dish as the week shows it: rated for its own party, with what to know before cooking it.</summary>
/// <param name="Entry">The planned meal.</param>
/// <param name="Title">The recipe's title, or the stored one when the recipe is gone.</param>
/// <param name="Verdict">For the meal's party; null when the recipe is gone or cannot be read.</param>
/// <param name="Party">Label of the party.</param>
/// <param name="Leftover">Its place among leftovers, for a party that watches histamine.</param>
public sealed record ShownMeal(PlannedMeal Entry, string Title, Verdict? Verdict, TextRef Party, LeftoverRole? Leftover)
{
    /// <summary>Yellow only because of lines no list knows: "Ungeprüft" (ADR 0074).</summary>
    public bool Uncertain { get; init; }

    /// <summary>The party's people, for the day's avatars.</summary>
    public IReadOnlyList<PersonProfile> Eaters { get; init; } = [];

    /// <summary>Fish and meat to buy on the cooking day (histamine-sensitive party only).</summary>
    public IReadOnlyList<string> Fresh { get; init; } = [];

    /// <summary>Eaten from an earlier cooking (meal prep, docs/features/meal-prep.md).</summary>
    public bool FromLeftovers { get; init; }

    /// <summary>Day of that cooking, when it is not the day before.</summary>
    public DateOnly? CookedOn { get; init; }

    /// <summary>Portions to cook when later meals or the freezer eat from it; null once it is cooked.</summary>
    public int? CookFor { get; init; }

    /// <summary>The cooking feeds only the next day and no freezer portions.</summary>
    public bool ForTomorrow { get; init; }

    /// <summary>The photo the household sees everywhere else; null without one.</summary>
    public string? Image { get; init; }

    /// <summary>The stored recipe, when it could be read.</summary>
    public RecipeDetail? Detail { get; init; }

    /// <summary>
    /// The meals of one week. The runtime rule only compares stored flags with each meal's party
    /// (ADR 0001), so the server and the device show the same.
    /// </summary>
    /// <param name="plan">The whole plan: leftovers and batches reach across weeks.</param>
    /// <param name="weekStart">Monday of the week.</param>
    /// <param name="partyOf">Resolves a "Today for" key.</param>
    /// <param name="recipeOf">The stored recipe by id, not rated; null when it is gone.</param>
    public static IReadOnlyList<ShownMeal> Week(
        IReadOnlyList<PlannedMeal> plan, DateOnly weekStart, Func<string, MealParty> partyOf, Func<string, RecipeDetail?> recipeOf)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(partyOf);
        ArgumentNullException.ThrowIfNull(recipeOf);
        // Same dish on consecutive days, eaten by someone histamine-sensitive.
        var leftovers = Leftovers.Roles(plan, m => partyOf(m.AudienceKey).HistamineActive);
        var cookedIn = CookOnce.CookedIn(plan);
        return [.. MealPlan.InWeek(plan, weekStart).Select(entry =>
            Rated(entry, partyOf(entry.AudienceKey), recipeOf(entry.RecipeId), leftovers.TryGetValue(entry.Id, out var role) ? role : null)
                .WithCooking(plan, cookedIn, partyOf))];
    }

    private static ShownMeal Rated(PlannedMeal entry, MealParty party, RecipeDetail? recipe, LeftoverRole? leftover)
    {
        var rated = recipe?.EvaluatedFor([.. party.People.Select(p => p.Settings)]);
        return new(entry, recipe?.Title ?? entry.RecipeTitle, rated?.Verdict, party.Label, leftover)
        {
            Eaters = party.People,
            Uncertain = rated?.Uncertain == true,
            Fresh = recipe is not null && party.HistamineActive ? FreshBuying.Items(recipe) : [],
            Detail = recipe,
        };
    }

    /// <summary>Meal prep (docs/features/meal-prep.md): eaten from an earlier cooking, or cooking for later meals and the freezer.</summary>
    private ShownMeal WithCooking(IReadOnlyList<PlannedMeal> plan, IReadOnlyDictionary<string, PlannedMeal> cookedIn, Func<string, MealParty> partyOf)
    {
        var fed = plan.Where(l => cookedIn.TryGetValue(l.Id, out var batch) && batch.Id == Entry.Id).ToList();
        var source = cookedIn.GetValueOrDefault(Entry.Id);
        return this with
        {
            FromLeftovers = source is not null,
            CookedOn = source is not null && source.Day != Entry.Day.AddDays(-1) ? source.Day : null,
            CookFor = !Entry.Cooked && (fed.Count > 0 || Entry.FreezerPortions > 0)
                ? Portions.ToBuy(fed.Prepend(Entry).Sum(m => PortionFactors.Default.Sum(partyOf(m.AudienceKey).People)) + Math.Max(0, Entry.FreezerPortions))
                : null,
            ForTomorrow = fed.All(m => m.Day == Entry.Day.AddDays(1)),
        };
    }
}
