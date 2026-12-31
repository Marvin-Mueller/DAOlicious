using DAOlicious.Data;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// Puts the ticked lines away once a trip is over (<see cref="TripDone"/>, docs/features/pantry.md
/// point 3), for households that use the pantry and new ones with their first shopping. Noted in the history, one entry per day, so it
/// can be undone as a whole.
/// </summary>
public static class TripPutAway
{
    /// <summary>How long the shopping page mentions it.</summary>
    public static readonly TimeSpan Mentioned = TimeSpan.FromHours(3);

    /// <summary>How long a receipt still finds the lines that went home.</summary>
    public static readonly TimeSpan ReceiptDays = TimeSpan.FromDays(3);

    private static readonly TimeSpan BorderAhead = TimeSpan.FromDays(1);

    /// <summary>Query key of the shopping page after the undo: the lines that came back are shown.</summary>
    public const string BackParam = "back";

    private const string Group = "trip:";

    /// <summary>Puts away what is due. Returns the history entry, or null when nothing was.</summary>
    public static HistoryEntry? Run(HouseholdStores household, DateTimeOffset now, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(household);
        lock (household.Folder.Gate)
        {
            if (!KeepsAtHome(household))
            {
                return null;
            }

            var due = TripDone.Due(household.ShoppingList.Stored(), now, today, Undone(household, now));
            if (due.Count == 0)
            {
                return null;
            }

            var entry = household.Record(HistorySource.PutAway, now,
                () => household.Pantry.PutAway(household.ShoppingList.Take(due), today),
                group: () => Group + today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));

            // Reading the areas notes that "At home" has joined, before an undo can empty it again: that is what makes the undo last.
            _ = household.Areas.Get();
            return entry;
        }
    }

    /// <summary>
    /// Whether bought lines belong at home here: the household has something there, or it is still
    /// settling in and "At home" has never held anything, so its first shopping starts it (ADR 0099).
    /// </summary>
    private static bool KeepsAtHome(HouseholdStores household) =>
        household.Pantry.All().Count > 0 || !household.Areas.Get().Shows(SettlingPart.Pantry);

    /// <summary>True while every ticked line still goes home by itself; after an undo they wait for a tap.</summary>
    public static bool GoesByItself(HouseholdStores household, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(household);
        var entries = household.ShoppingList.Stored();
        return KeepsAtHome(household) && TripDone.Waiting(entries, Undone(household, now)).Count == entries.Count(e => e.Done);
    }

    /// <summary>What an entry took off the list to have it at home; what a recipe leaves out was never bought.</summary>
    internal static IEnumerable<ShoppingEntry> Lines(HistoryEntry entry) => ShoppingList.Bought(ShoppingListStore.TakenBy(entry));

    /// <summary>What went home by itself a short while ago, to say so on the shopping page.</summary>
    public static HistoryEntry? Latest(HouseholdStores household, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(household);
        return household.History.Recent(now).FirstOrDefault(e => IsTrip(e) && !e.IsUndone && now - e.At < Mentioned);
    }

    /// <summary>
    /// List entries put away in the last days, so a receipt read at home still finds them
    /// although they have left the list.
    /// </summary>
    public static IReadOnlyList<ShoppingEntry> Bought(HouseholdStores household, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(household);
        return [.. household.History.Recent(now)
            .Where(e => e.Source == HistorySource.PutAway && !e.IsUndone && now - e.At < ReceiptDays)
            .SelectMany(Lines)];
    }

    /// <summary>
    /// What went home by itself although the trip still runs: it may not have crossed the border yet
    /// (<see cref="Abroad.BorderCount"/>). Also from an earlier trip, because the allowances are per day:
    /// the count keeps what was ticked off today. Only the last 24 hours are read here.
    /// </summary>
    public static IReadOnlyList<ShoppingEntry> OfRunningTrip(ShoppingListStore list, HistoryStore history, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(history);
        return list.TripMarketId() is null
            ? []
            : [.. history.Recent(now)
                .Where(e => IsTrip(e) && !e.IsUndone)
                .SelectMany(Lines)
                .Where(e => e.DoneAt is { } at && now - at < BorderAhead)];
    }

    /// <summary>
    /// Ticks what a receipt says was paid for although nobody ticked it. What already went home stays
    /// untouched: it may be on the list again, for the next time.
    /// </summary>
    /// <param name="household">The household.</param>
    /// <param name="paid">Names of the lines with a price.</param>
    /// <param name="now">Now.</param>
    public static void TickForgotten(HouseholdStores household, IEnumerable<string?> paid, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(household);
        var home = Bought(household, now).Select(e => ShoppingList.KeyOf(e.Name)).ToHashSet(StringComparer.Ordinal);
        var forgotten = paid.OfType<string>().Select(ShoppingList.KeyOf).Where(key => !home.Contains(key)).ToHashSet(StringComparer.Ordinal);

        // Ticks without a day: the receipt has already noted the purchase, and undoing it must leave no second note.
        household.ShoppingList.SetDone([.. forgotten.Select(key => (key, true))], forgotten.ToDictionary(key => key, _ => TimeSpan.MaxValue, StringComparer.Ordinal));
    }

    private static DateTimeOffset? Undone(HouseholdStores household, DateTimeOffset now) =>
        household.History.Recent(now).Where(e => IsTrip(e) && e.IsUndone).Max(e => e.Move?.At);

    private static bool IsTrip(HistoryEntry entry) => entry.Group?.StartsWith(Group, StringComparison.Ordinal) == true;
}
