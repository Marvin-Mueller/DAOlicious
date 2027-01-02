using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.History;

/// <summary>An entry as this request may see it.</summary>
/// <param name="Entry">The entry.</param>
/// <param name="Undone">Whether it is undone right now, by whatever way.</param>
/// <param name="CanMove">Whether the undo, or putting it back, would do something.</param>
/// <param name="Kept">What stays because somebody changed it since.</param>
/// <param name="Meal">The meal's title from the diary; null for every other entry.</param>
/// <param name="Unreadable">The recipe DB could not be read, so nothing is known about the recipe right now.</param>
public sealed record HistoryItem(
    HistoryEntry Entry, bool Undone, bool CanMove, IReadOnlyList<string> Kept, string? Meal = null, bool Unreadable = false);

/// <summary>
/// Reads the household's history for the signed-in person and undoes one entry
/// (docs/features/history.md). A meal is only there for who may see that diary (ADR 0025).
/// </summary>
public sealed class HistoryUndo(
    IHttpContextAccessor http, IRecipeQuery recipes, RecipeTrash trash, AudienceResolver audiences, TimeProvider time,
    ILogger<HistoryUndo> logger)
{
    private readonly FailSafeRecipeQuery _recipes = new(recipes, logger);

    private HttpContext Context => http.HttpContext ?? throw new InvalidOperationException("The history is read within a request.");

    private HouseholdStores Household => Context.RequestServices.CurrentHousehold();

    /// <summary>The newest entry this request may see; cheap, for the picture beside the shutter.</summary>
    public HistoryEntry? Last() => Visible(Household.History.Recent(time.GetUtcNow())).FirstOrDefault();

    /// <summary>All entries this request may see, newest first.</summary>
    public IReadOnlyList<HistoryItem> Items()
    {
        var household = Household;
        lock (household.Folder.Gate)
        {
            var now = time.GetUtcNow();
            var all = household.History.Recent(now);
            var planner = new HistoryPlanner(household.AllHistoryRows, all);
            return [.. Visible(all).Select(e => Look(household, e, planner, now).Item).OfType<HistoryItem>()];
        }
    }

    /// <summary>Whether undoing this entry would still do something, for a page that offers it on its own.</summary>
    public bool CanUndo(HistoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var household = Household;
        lock (household.Folder.Gate)
        {
            var now = time.GetUtcNow();
            return Look(household, entry, new HistoryPlanner(household.AllHistoryRows, household.History.Recent(now)), now).Item is { CanMove: true, Undone: false };
        }
    }

    /// <summary>
    /// Undoes an entry (<paramref name="undo"/>) or puts it back. False when it already is so, is
    /// not this person's, or when everything in it changed since: then nothing changes.
    /// </summary>
    public bool Move(string? id, bool undo)
    {
        var household = Household;
        lock (household.Folder.Gate)
        {
            var now = time.GetUtcNow();
            var all = household.History.Recent(now);
            if (Visible(all).FirstOrDefault(e => e.Id == id) is not { } entry
                || Look(household, entry, new HistoryPlanner(household.AllHistoryRows, all), now) is not ({ CanMove: true } item, var plan)
                || item.Undone == undo)
            {
                return false;
            }

            switch (entry)
            {
                case { Source: HistorySource.RecipeAdded, RecipeId: { } recipe } when undo:
                    trash.Delete(recipe);
                    return true;
                case { Source: HistorySource.RecipeAdded, RecipeId: { } recipe }:
                    trash.Restore(recipe);
                    return true;
                case { DiaryId: { } meal } when undo:
                    household.Diary.Remove(meal, entry.PersonId, now);
                    return true;
                case { DiaryId: { } meal }:
                    return household.Diary.Restore(meal, entry.PersonId, now);
                // A cooking knows more than its rows: the answers it stored and what later dishes used.
                case { Source: HistorySource.Cooked, Group: { } dish } when undo && CookFinish.Undo(household, dish, now, audiences) is not null:
                    return true;
                default:
                    var pantry = household.Pantry.All();
                    foreach (var store in household.AllHistoryRows)
                    {
                        var rows = plan!.Rows.Where(r => r.Store == store.Name).ToDictionary(r => r.Key, r => r.After, StringComparer.Ordinal);
                        if (rows.Count > 0)
                        {
                            store.Store(rows);
                        }
                    }

                    // Before the cooking reads what it took this time: a pack it opens again is its own.
                    var again = !undo && entry.Source == HistorySource.Cooked;
                    var moved = again ? CookFinish.OpenAgain(household, entry, all, plan!.Rows, now, d => audiences.LocalDate(d.At)) : plan!.Rows;
                    household.History.SetMove(entry.Id, new HistoryMove(now, undo, moved), now);
                    Teach(household, entry, moved, undo, now);
                    if (again)
                    {
                        household.Cooked.Redo(entry.Group, now, pantry, household.Pantry.All());
                    }

                    return true;
            }
        }
    }

    /// <summary>Undoes the entry of a walk or trip and returns its id; null when there is none left to undo.</summary>
    public string? UndoGroup(string group) =>
        Household.History.Recent(time.GetUtcNow()).FirstOrDefault(e => e.Group == group && !e.IsUndone) is { } entry && Move(entry.Id, undo: true) ? entry.Id : null;

    /// <summary>
    /// What the app learns about regular purchases (docs/features/restock.md point 7). Without it, a
    /// line the app had added would be back with the next look at the list.
    /// </summary>
    private static void Teach(HouseholdStores household, HistoryEntry entry, IReadOnlyList<HistoryChange> rows, bool undo, DateTimeOffset now)
    {
        if (entry.Source == HistorySource.Restock)
        {
            foreach (var key in rows.Where(r => r.Store == "list").Select(r => ShoppingList.KeyOf(HistoryPlanner.NameOf(r))).Distinct(StringComparer.Ordinal))
            {
                if (undo)
                {
                    household.Habits.Decline(key, offered: true);
                }
                else
                {
                    household.Habits.Undecline(key, offered: true);
                }
            }
        }

        if (entry.Bought is not { Count: > 0 } bought)
        {
            return;
        }

        if (undo)
        {
            foreach (var item in bought)
            {
                household.Habits.TakeBack(item);
            }
        }
        else
        {
            // Noted anew, the purchases may meet other days than the first time: the next undo goes by these.
            household.History.SetBought(entry.Id, household.Habits.Buy(bought), now);
        }
    }

    private IEnumerable<HistoryEntry> Visible(IReadOnlyList<HistoryEntry> entries)
    {
        var areas = Household.Areas;
        var diaries = areas.Shows(FeatureArea.Diary)
            ? DiaryAccess.Visible(Context, Household.People.GetAll()).Select(p => p.Id).ToHashSet(StringComparer.Ordinal)
            : [];
        var shopping = areas.Shows(FeatureArea.Shopping);
        return entries.Where(e => e.PersonId is { } person ? diaries.Contains(person) : e.Source is HistorySource.RecipeAdded or HistorySource.Evening or HistorySource.MenuRefit || shopping);
    }

    private (HistoryItem? Item, HistoryPlan? Plan) Look(HouseholdStores household, HistoryEntry entry, HistoryPlanner planner, DateTimeOffset now)
    {
        switch (entry)
        {
            case { Source: HistorySource.RecipeAdded }:
                return (LookAtRecipe(household, entry), null);
            case { DiaryId: { } meal }:
                var there = household.Diary.For(entry.PersonId).FirstOrDefault(d => d.Id == meal);
                return (new HistoryItem(entry, there is null, there is not null || household.Diary.CanRestore(meal, entry.PersonId), [], there?.Title), null);
            default:
                var plan = WithoutGoneRecipes(household, planner.Plan(entry, now));
                var canMove = plan.Rows.Count > 0;
                if (entry is { Source: HistorySource.Cooked, IsUndone: true })
                {
                    canMove = canMove && household.Cooked.CanRedo(entry.Group, now);
                }
                else if (entry.Source == HistorySource.Cooked && household.Cooked.Find(entry.Group, now) is { } dish)
                {
                    canMove = CookFinish.GivesBack(household, dish, d => audiences.LocalDate(d.At));
                }

                // Once undone, the row says what had stayed, as long as it is there.
                var kept = entry.Move is { Undone: true } move
                    ? [.. entry.Changes.Where(c => !move.Rows.Any(r => (r.Store, r.Key) == (c.Store, c.Key)) && planner.IsThere(c)).Select(HistoryPlanner.NameOf)
                        .Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)]
                    : plan.Kept;
                return (new HistoryItem(entry, entry.IsUndone, canMove, kept), plan);
        }
    }

    /// <summary>
    /// Open lines of a recipe that is gone do not come back onto the list: nobody could cook from them.
    /// Bought ones do, they are food somebody has.
    /// </summary>
    private HistoryPlan WithoutGoneRecipes(HouseholdStores household, HistoryPlan plan)
    {
        var returning = plan.Rows.Where(r => r is { Store: "list", Before: null }).Select(r => (Row: r, Recipe: OpenLineOf(r))).Where(r => r.Recipe is not null).ToList();
        if (returning.Count == 0)
        {
            return plan;
        }

        var gone = returning.Select(r => r.Recipe!).Distinct(StringComparer.Ordinal).Where(id => IsGone(household, id)).ToHashSet(StringComparer.Ordinal);
        var stay = returning.Where(r => gone.Contains(r.Recipe!)).Select(r => r.Row).ToHashSet();
        return plan with { Rows = [.. plan.Rows.Where(r => !stay.Contains(r))] };
    }

    /// <summary>In the trash, or no longer in the DB; an unreadable DB says nothing.</summary>
    private bool IsGone(HouseholdStores household, string recipe) =>
        household.Extras.Get(recipe).DeletedAt is not null || (_recipes.GetById(recipe) is null && !_recipes.Failed);

    private static string? OpenLineOf(HistoryChange change) =>
        change.After is { } line
        && !(line.TryGetProperty("done", out var done) && done.ValueKind == JsonValueKind.True)
        && line.TryGetProperty("recipeId", out var recipe)
            ? recipe.GetString()
            : null;

    /// <summary>
    /// The trash knows whether the recipe is undone, so deleting it on its page counts too. Once the
    /// household planned, listed, rated, annotated or rewrote it, or made it stand for an ingredient, it
    /// is no longer a mere addition: then only its own page deletes it (which also takes its lines off
    /// the shopping list and ends what it stands for).
    /// </summary>
    private HistoryItem? LookAtRecipe(HouseholdStores household, HistoryEntry entry)
    {
        if (entry.RecipeId is not { } id)
        {
            return null;
        }

        var extras = household.Extras.Get(id);
        if (extras.DeletedAt is not null)
        {
            return new HistoryItem(entry, Undone: true, CanMove: true, []);
        }

        var there = _recipes.GetById(id) is not null;
        var rewritten = there && _recipes.Variants(id).Any(v => v.IsOwnVersion);
        var standsIn = there && _recipes.HomemadeLinks().Any(l => l.RecipeId == id);
        if (_recipes.Failed)
        {
            return new HistoryItem(entry, Undone: false, CanMove: false, [], Unreadable: true);
        }

        if (!there)
        {
            return new HistoryItem(entry, Undone: true, CanMove: false, []);
        }

        var used = !(extras with { Book = null, Comeback = null, SharedFrom = null, Servings = null, Variants = null, Cover = null }).IsEmpty
            || household.MealPlan.GetAll().Any(m => m.RecipeId == id)
            || household.ShoppingList.HasRecipe(id)
            || rewritten
            || standsIn;
        return new HistoryItem(entry, Undone: false, CanMove: !used, []);
    }
}
