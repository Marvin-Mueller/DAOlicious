using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>A person the shopping list is built for (name for the "for …" hint, settings for the rule).</summary>
/// <param name="Portion">Portions the person eats from this cooking (age band times appetite,
/// docs/features/kids.md, times the meals they eat from it); splits a line between the people's
/// portions (docs/features/split-portion.md).</param>
public sealed record ShoppingPerson(string Name, IntoleranceSettings Settings, double Portion = 1.0);

/// <summary>
/// One stored entry of the shopping list: either a recipe line (already swapped for the
/// audience it was added for) or an own entry without recipe.
/// </summary>
/// <param name="Id">Stable id of the entry.</param>
/// <param name="Name">What to buy (the substitute when one was chosen).</param>
/// <param name="Amount">Amount from the recipe line, if known.</param>
/// <param name="Unit">Unit from the recipe line, if known.</param>
/// <param name="Replaces">Original ingredient when <paramref name="Name"/> is a substitute.</param>
/// <param name="ForPeople">People for whom the original is a problem (transparency: "for Robin").</param>
/// <param name="NoSubstituteKnown">The original is a problem for someone and no substitute is known.</param>
/// <param name="RecipeId">Recipe the entry comes from; null for own entries.</param>
/// <param name="Done">Ticked off.</param>
/// <param name="Batch">
/// What put the entry on the list: null for a single recipe, <c>week:&lt;monday&gt;</c> for a
/// week of the plan. Adding again replaces only entries of the same origin (see the store).
/// </param>
/// <param name="FromOldRating">
/// The recipe had an old rating (flags without line link or without per-person data) when it
/// was added: substitutes can be missing or a line can appear twice until it is re-rated.
/// </param>
/// <param name="AddedBy">Name of the signed-in account that put it on the list (display only, ADR 0015).</param>
/// <param name="Portions">
/// Portions the amounts were scaled to when the recipe was added (people + guests); null when
/// the recipe's portions are unknown and its own amounts were taken.
/// </param>
/// <param name="Department">
/// Store department of what is bought (<see cref="ShoppingDepartments"/>), from the ingest; for own
/// entries the one picked or guessed when adding. Null for entries added before departments
/// existed and own entries without a known one (shown under "other").
/// </param>
/// <param name="Hint">What to look for when buying the substitute (knowledge base); null = none.</param>
/// <param name="FreshOn">
/// Cooking day from the week plan when the line is freshness-dependent fish or meat (stored flag)
/// and the meal's party has someone histamine-sensitive: buy it on that day or frozen. Null otherwise.
/// </param>
/// <param name="Basic">Usually at home (stamped at ingest, docs/features/budget.md): left out of the shopping cost.
/// Never set for a substitute, which is bought on purpose.</param>
/// <param name="MarketId">Favourite market the line is bought at (48b, docs/features/multi-market-trip.md); null = anywhere.
/// All entries of one merged line share it.</param>
/// <param name="LeftOut">True: the recipe page leaves the line out (<see cref="LeftOutLines"/>), so it is not
/// bought, only named. False: the household put it back on the list. Null: never left out.</param>
/// <param name="DoneAt">When it was ticked off, to notice the end of a trip (<c>TripDone</c>); null = open, or ticked before this was kept.</param>
/// <param name="BoughtAt">Market the entry was ticked off at, set and cleared by the store with the tick; null = open or unknown.</param>
public sealed record ShoppingEntry(
    string Id,
    string Name,
    double? Amount,
    string? Unit,
    string? Replaces,
    IReadOnlyList<string> ForPeople,
    bool NoSubstituteKnown,
    string? RecipeId,
    string? RecipeTitle,
    bool Done,
    bool FromOldRating = false,
    string? AddedBy = null,
    string? Batch = null,
    int? Portions = null,
    string? Department = null,
    string? Hint = null,
    DateOnly? FreshOn = null,
    bool Basic = false,
    string? MarketId = null,
    bool? LeftOut = null,
    DateTimeOffset? DoneAt = null,
    string? BoughtAt = null);

/// <summary>Entries with the same name merged into one line of the list.</summary>
/// <param name="Key">Merge key (normalised name), used to tick the line off.</param>
/// <param name="Name">Display name.</param>
/// <param name="Quantity">Summed amounts per unit ("800 g + 2 Stück"), empty when none are known.</param>
/// <param name="Replaces">Originals this line stands in for.</param>
/// <param name="ForPeople">People the swap or warning is for.</param>
/// <param name="NoSubstituteKnown">At least one entry has no known substitute.</param>
/// <param name="Recipes">Titles of the recipes the line comes from.</param>
/// <param name="Done">All merged entries are ticked off.</param>
/// <param name="AddedBy">Who put the entries on the list (accounts, display only).</param>
/// <param name="Department">Store department of the line (a known key, <see cref="ShoppingDepartments.Other"/> when none is known).</param>
/// <param name="Hints">What to look for when buying it (product hints of the substitutes, no duplicates).</param>
/// <param name="FreshOn">Planned cooking days of open entries that want it bought fresh (earliest first).</param>
/// <param name="MarketId">Market the line is bought at (48b); null = anywhere.</param>
/// <param name="Icon">Id of the drawn ingredient icon (<see cref="ShoppingIcons"/>); null = none.</param>
public sealed record ShoppingLine(
    string Key,
    string Name,
    string Quantity,
    IReadOnlyList<string> Replaces,
    IReadOnlyList<string> ForPeople,
    bool NoSubstituteKnown,
    IReadOnlyList<string> Recipes,
    bool Done,
    IReadOnlyList<string>? AddedBy = null,
    string Department = ShoppingDepartments.Other,
    IReadOnlyList<string>? Hints = null,
    IReadOnlyList<DateOnly>? FreshOn = null,
    string? MarketId = null,
    string? Icon = null);
