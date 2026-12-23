using DAOlicious.Data;
using DAOlicious.Domain;

// The contract kept the namespace it had in DAOlicious.Web (ADR 0072 point 2), so no caller
// changes; the assembly is the boundary.
#pragma warning disable IDE0130 // Namespace does not match folder structure
namespace DAOlicious.Web.Api;
#pragma warning restore IDE0130

// Contract of the app API's household data with writes (ADR 0037 point 4).
// The app keeps a local outbox and sends its changes in order once it is online; every change
// is safe to send twice (explicit states, ids made on the device), like the PWA's shopping
// sync (ADR 0017). Every sync answers with the fresh state, so the app replaces its cache in
// the same round trip.

/// <summary>The shopping list as the app shows it: merged lines, as on the web page.</summary>
/// <param name="Version">Changes whenever the list changes; the app may skip a download when it is the same.</param>
/// <param name="TripMarketId">The household's market for this trip, or null.</param>
/// <param name="Lines">Merged lines; tick one off by its <see cref="ShoppingLine.Key"/>.</param>
/// <param name="LeftOut">Foods the recipes on the list go without, to name under it; null from an older server.</param>
public sealed record AppShoppingListResponse(
    string Version, string? TripMarketId, IReadOnlyList<ShoppingLine> Lines, IReadOnlyList<string>? LeftOut = null);

/// <summary>A line ticked off or opened again on the device.</summary>
public sealed record AppShoppingTick(string? Key, bool Done);

/// <summary>An own line typed in on the device; <paramref name="Id"/> is made on the device (8 to 64 letters, digits or hyphens).</summary>
public sealed record AppShoppingOwn(string? Id, string? Name, string? Department);

/// <summary>"Immer im Haus" switched on the device for a line (explicit state, never a toggle).</summary>
public sealed record AppShoppingStaple(string? Name, string? Department, bool On);

/// <summary>What the device changed on the shopping list since its last sync; <paramref name="Staples"/> is optional.</summary>
public sealed record AppShoppingSyncRequest(
    IReadOnlyList<AppShoppingTick>? Ticks, IReadOnlyList<AppShoppingOwn>? Own, IReadOnlyList<AppShoppingStaple>? Staples = null);

/// <summary>The week plan: every stored meal (the plan keeps past days for a while) and the planning window.</summary>
/// <param name="Today">The household's date today.</param>
/// <param name="LastDay">The last day that can be planned.</param>
/// <param name="Meals">Planned meals; the party is a "Today for" key the app resolves with the household's people and groups.</param>
public sealed record AppWeekPlanResponse(DateOnly Today, DateOnly LastDay, IReadOnlyList<PlannedMeal> Meals);

/// <summary>Kinds of week-plan changes.</summary>
public enum AppPlanChangeKind
{
    /// <summary>Plan a recipe for a day, meal and party (the same recipe on the same meal again only changes the party).</summary>
    Plan = 0,

    /// <summary>Remove a planned meal by its id.</summary>
    Remove = 1,

    /// <summary>Mark a planned meal as leftovers of the day before, or as cooked fresh.</summary>
    Leftovers = 2,

    /// <summary>Move a planned meal to another day and meal; its party goes with it.</summary>
    Move = 3,
}

/// <summary>One change to the week plan, applied in the order sent.</summary>
/// <param name="Kind">What to do.</param>
/// <param name="Id">The planned meal (remove, leftovers, move).</param>
/// <param name="Day">Day (plan, move).</param>
/// <param name="Meal">Meal of the day (plan, move).</param>
/// <param name="RecipeId">Recipe (plan).</param>
/// <param name="Party">"Today for" key of the party (plan); unknown or empty means the default.</param>
/// <param name="Leftovers">Leftovers or fresh (leftovers).</param>
public sealed record AppPlanChange(
    AppPlanChangeKind Kind,
    string? Id = null,
    DateOnly? Day = null,
    MealSlot? Meal = null,
    string? RecipeId = null,
    string? Party = null,
    bool Leftovers = false);

/// <summary>The device's week-plan changes, oldest first.</summary>
public sealed record AppPlanSyncRequest(IReadOnlyList<AppPlanChange>? Changes);

/// <summary>The week plan after a sync, with the positions of changes that could not be applied (day full, past or out of the window, unknown recipe).</summary>
public sealed record AppPlanSyncResponse(AppWeekPlanResponse Plan, IReadOnlyList<int> Rejected);

/// <summary>What the household can change on a recipe from the app.</summary>
public enum AppRecipeChangeKind
{
    /// <summary>Mark or unmark as a favourite.</summary>
    Favorite = 0,

    /// <summary>Correct the portions the recipe is written for.</summary>
    Servings = 1,

    /// <summary>Write, change or remove the note.</summary>
    Note = 2,
}

/// <summary>One change to a recipe, applied in the order sent. Each one names the state wanted, so sent twice it changes nothing.</summary>
/// <param name="Kind">What to change; the other values are ignored.</param>
/// <param name="RecipeId">The recipe.</param>
/// <param name="Favorite">Favourite or not.</param>
/// <param name="Servings">The household's number of portions; null goes back to the recipe's own.</param>
/// <param name="Note">The note; null or empty removes it.</param>
public sealed record AppRecipeChange(
    AppRecipeChangeKind Kind,
    string? RecipeId,
    bool Favorite = false,
    int? Servings = null,
    string? Note = null);

/// <summary>The device's changes to recipes, oldest first.</summary>
public sealed record AppRecipeSyncRequest(IReadOnlyList<AppRecipeChange>? Changes);

/// <summary>What the household keeps with a recipe after a sync.</summary>
/// <param name="RecipeId">The recipe.</param>
/// <param name="Extras">Its additions; null when there are none.</param>
public sealed record AppRecipeKept(string RecipeId, AppRecipeExtras? Extras);

/// <summary>The changed recipes after a sync, with the positions of changes that could not be applied (unknown recipe, impossible number of portions).</summary>
public sealed record AppRecipeSyncResponse(IReadOnlyList<AppRecipeKept> Recipes, IReadOnlyList<int> Rejected);

/// <summary>A person whose diary this account may read and write (ADR 0025).</summary>
public sealed record AppDiaryPerson(string Id, string Name);

/// <summary>The diaries this account may see: its own person first, then people without an account.</summary>
public sealed record AppDiaryResponse(IReadOnlyList<AppDiaryPerson> People, IReadOnlyList<DiaryEntry> Entries);

/// <summary>
/// A meal or complaint logged on the device. A meal names a stored recipe or free text; the
/// server takes the recipe's foods and nutrition as the web diary does.
/// </summary>
/// <param name="Id">Made on the device (8 to 64 letters, digits or hyphens); the same id is stored once.</param>
/// <param name="PersonId">Whose diary.</param>
/// <param name="At">When it was eaten or felt; a time in the future counts as now.</param>
/// <param name="Kind">Meal or complaint.</param>
/// <param name="RecipeId">Recipe eaten (meals).</param>
/// <param name="Text">Free text of a meal without recipe.</param>
/// <param name="Complaints">Kinds of complaints (complaints).</param>
/// <param name="Strength">1 mild, 2 medium, 3 strong (complaints).</param>
/// <param name="Note">Short note.</param>
public sealed record AppDiaryAdd(
    string? Id,
    string? PersonId,
    DateTimeOffset At,
    DiaryKind Kind,
    string? RecipeId = null,
    string? Text = null,
    Complaints Complaints = Complaints.None,
    int Strength = 0,
    string? Note = null);

/// <summary>The device's diary changes: entries to add and ids of entries to remove.</summary>
public sealed record AppDiarySyncRequest(IReadOnlyList<AppDiaryAdd>? Add, IReadOnlyList<string>? Remove);
