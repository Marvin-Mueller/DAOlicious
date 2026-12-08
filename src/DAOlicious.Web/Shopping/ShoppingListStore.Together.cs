using DAOlicious.Data;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// Shopping together (wish 42b, docs/plans/shopping-together.md point 4): the split of the current trip between the
/// people shopping along, in <c>shopping-together.json</c> next to the trip. Household-wide like
/// the trip; every change bumps the list version, so open lists reload with it. It ends with
/// "Beenden", when the list is emptied, when the trip's market changes or ends, and on its own
/// after <see cref="TogetherLifetime"/>.
/// </summary>
public sealed partial class ShoppingListStore
{
    /// <summary>The split, next to the list and the trip (also in the backup).</summary>
    public const string TogetherFileName = "shopping-together.json";

    /// <summary>A forgotten split must not shape tomorrow's list.</summary>
    public static readonly TimeSpan TogetherLifetime = TimeSpan.FromHours(6);

    /// <summary>Fewest people for a split: alone there is nothing to split.</summary>
    public const int MinShoppersTogether = 2;

    private JsonListFile<ShoppingTogether> TogetherFile =>
        field ??= new(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(FilePath))!, TogetherFileName));

    /// <summary>The running split, or null when there is none or it is older than <see cref="TogetherLifetime"/>.</summary>
    public ShoppingTogether? Together(DateTimeOffset now)
    {
        lock (_gate)
        {
            return Running(now);
        }
    }

    /// <summary>
    /// Starts (or replaces) the split for the current trip. Needs a chosen market and at least
    /// <see cref="MinShoppersTogether"/> parts; returns false otherwise and changes nothing.
    /// </summary>
    public bool StartTogether(IReadOnlyList<ShoppingPart> parts, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(parts);
        lock (_gate)
        {
            if (TripMarketId() is null || parts.Count < MinShoppersTogether)
            {
                return false;
            }

            TogetherFile.Save([new ShoppingTogether(now, [.. parts])]);
            Bump();
            return true;
        }
    }

    /// <summary>
    /// Moves a department to the next person (<see cref="ShoppingSplit.Move"/>), as a tap on its
    /// chip does. Without a running split nothing changes.
    /// </summary>
    public void MoveTogether(string? department, IReadOnlyList<string>? walkingOrder, DateTimeOffset now)
    {
        lock (_gate)
        {
            if (Running(now) is not { } running)
            {
                return;
            }

            var moved = ShoppingSplit.Move(running.Parts, department, walkingOrder);
            if (ReferenceEquals(moved, running.Parts))
            {
                return;
            }

            TogetherFile.Save([running with { Parts = [.. moved] }]);
            Bump();
        }
    }

    /// <summary>Ends the split ("Beenden"); nothing happens without one.</summary>
    public void EndTogether()
    {
        lock (_gate)
        {
            _ = EndTogetherLocked();
        }
    }

    /// <summary>Ends a split inside the lock; true when there was one (the version was bumped).</summary>
    private bool EndTogetherLocked()
    {
        if (TogetherFile.Load(t => t is not null) is not { Count: > 0 })
        {
            return false;
        }

        TogetherFile.Save([]);
        Bump();
        return true;
    }

    private ShoppingTogether? Running(DateTimeOffset now) =>
        TogetherFile.Load(t => t?.Parts is { Count: >= MinShoppersTogether })?.FirstOrDefault() is { } t
            && now - t.StartedAt < TogetherLifetime && now >= t.StartedAt
            ? t
            : null;
}

/// <summary>The split of a trip between the people shopping along (<c>shopping-together.json</c>).</summary>
/// <param name="StartedAt">When "Los geht's" was tapped; the split ends on its own after <see cref="ShoppingListStore.TogetherLifetime"/>.</param>
/// <param name="Parts">One part per person, in the order they were picked.</param>
public sealed record ShoppingTogether(DateTimeOffset StartedAt, IReadOnlyList<ShoppingPart> Parts);
