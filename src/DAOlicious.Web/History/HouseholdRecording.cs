using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.History;

/// <summary>
/// The one call with which a feature puts its writes into the history (docs/features/history.md):
/// it needs no undo of its own. Works without a request too, from a background job.
/// </summary>
public static class HouseholdRecording
{
    /// <summary>
    /// Runs <paramref name="write"/> under the household's lock and remembers every row it changed
    /// in the list, the pantry, the prices and the learned products as one entry.
    /// </summary>
    /// <param name="household">The household.</param>
    /// <param name="source">What the app does.</param>
    /// <param name="now">Now.</param>
    /// <param name="write">The writes.</param>
    /// <param name="by">Name of the account.</param>
    /// <param name="title">The recipe or market it is about.</param>
    /// <param name="recipeId">The recipe.</param>
    /// <param name="group">Writes of the same walk or trip share this key and become one entry; read after the write.</param>
    /// <param name="only">Store whose changes count; null = all of them.</param>
    /// <param name="bought">What the write noted as bought; read after it.</param>
    /// <param name="withPlan">Also notes planned dishes, occasions and invitations (<see cref="HouseholdStores.PlanRows"/>).</param>
    /// <returns>The entry, or null when nothing changed.</returns>
    public static HistoryEntry? Record(
        this HouseholdStores household, HistorySource source, DateTimeOffset now, Action write,
        string? by = null, string? title = null, string? recipeId = null, Func<string?>? group = null, string? only = null,
        Func<IReadOnlyList<Shopping.BoughtItem>>? bought = null, bool withPlan = false)
    {
        ArgumentNullException.ThrowIfNull(household);
        ArgumentNullException.ThrowIfNull(write);
        lock (household.Folder.Gate)
        {
            var changes = household.Changed(now, write, only, withPlan);
            // Something learned alone is nothing a person could look up.
            return changes.All(c => household.HistoryRows.Any(r => r.Name == c.Store && r.IsQuiet))
                ? null
                : household.History.Add(new HistoryEntry(StoreText.NewId(), now, source, changes, by, title, recipeId, Group: group?.Invoke(), Bought: bought?.Invoke()), now);
        }
    }

    /// <summary>Runs <paramref name="write"/> under the household's lock and returns every row it changed.</summary>
    internal static IReadOnlyList<HistoryChange> Changed(this HouseholdStores household, DateTimeOffset now, Action write, string? only = null, bool withPlan = false)
    {
        lock (household.Folder.Gate)
        {
            var before = (withPlan ? household.AllHistoryRows : household.HistoryRows).Where(r => only is null || r.Name == only).Select(r => (Rows: r, Then: r.Snapshot())).ToList();
            write();
            return [.. before.SelectMany(b => b.Rows.Since(b.Then, now))];
        }
    }

    /// <summary>Remembers a recipe that is new in the household.</summary>
    public static HistoryEntry RecordRecipe(this HouseholdStores household, string recipeId, string title, DateTimeOffset now, string? by = null)
    {
        ArgumentNullException.ThrowIfNull(household);
        return household.History.Add(new HistoryEntry(StoreText.NewId(), now, HistorySource.RecipeAdded, [], by, title, recipeId), now);
    }

    /// <summary>Remembers a meal in one person's diary, without saying what it was.</summary>
    public static HistoryEntry RecordMeal(this HouseholdStores household, string personId, string diaryId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(household);
        return household.History.Add(new HistoryEntry(StoreText.NewId(), now, HistorySource.Meal, [], PersonId: personId, DiaryId: diaryId), now);
    }
}
