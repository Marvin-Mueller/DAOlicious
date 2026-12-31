namespace DAOlicious.Data;

/// <summary>
/// When a shopping trip is evidently over, so its ticked lines go home by themselves
/// (docs/features/pantry.md point 3). Pure: the time comes in as input.
/// </summary>
public static class TripDone
{
    /// <summary>Quiet time once nothing is left to buy: long enough to take a wrong tick back.</summary>
    public static readonly TimeSpan AllBought = TimeSpan.FromMinutes(15);

    /// <summary>Quiet time while lines are still open: longer than the way between two shops.</summary>
    public static readonly TimeSpan SomeOpen = TimeSpan.FromMinutes(90);

    /// <summary>
    /// The entries to put away now, or none while the trip may still go on. Entries ticked before
    /// <paramref name="settled"/> stay: somebody undid putting them away, and it is not repeated.
    /// </summary>
    /// <param name="entries">The list's entries to buy.</param>
    /// <param name="now">Now.</param>
    /// <param name="today">The household's today; lines to buy fresh on a later day do not keep the trip open.</param>
    /// <param name="settled">When putting away was last undone; null = never.</param>
    public static IReadOnlyList<ShoppingEntry> Due(
        IReadOnlyList<ShoppingEntry> entries, DateTimeOffset now, DateOnly today, DateTimeOffset? settled = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var ticked = Waiting(entries, settled);
        if (ticked.Count == 0)
        {
            return [];
        }

        var open = entries.Any(e => !e.Done && !(e.FreshOn > today));
        return now - ticked.Max(e => e.DoneAt!.Value) >= (open ? SomeOpen : AllBought) ? ticked : [];
    }

    /// <summary>The ticked entries that go home by themselves once the trip is over.</summary>
    /// <param name="entries">The list's entries to buy.</param>
    /// <param name="settled">When putting away was last undone; null = never.</param>
    public static IReadOnlyList<ShoppingEntry> Waiting(IReadOnlyList<ShoppingEntry> entries, DateTimeOffset? settled) =>
        [.. entries.Where(e => e.Done && e.DoneAt is { } at && (settled is null || at > settled))];
}
