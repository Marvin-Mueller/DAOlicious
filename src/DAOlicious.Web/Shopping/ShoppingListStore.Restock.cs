using DAOlicious.Data;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>Restock lines and what they are learnt from (docs/features/restock.md points 3 and 7).</summary>
public sealed partial class ShoppingListStore
{
    /// <summary>What the household buys how often; null = nothing is learnt.</summary>
    public BuyingHabitStore? Habits { get; init; }

    /// <summary>Items bought regularly that are probably running low today; asked on every read of the list.</summary>
    public Func<IReadOnlyList<Staple>>? RunningLow { get; init; }

    /// <summary>
    /// Adds one restock line per due staple that has no open line yet (<see cref="Restock.Lines"/>).
    /// Returns the staples that got a line.
    /// </summary>
    public IReadOnlyList<Staple> AddRestock(IReadOnlyList<Staple> due)
    {
        ArgumentNullException.ThrowIfNull(due);
        if (due.Count == 0)
        {
            return [];
        }

        IReadOnlyList<ShoppingEntry> added = [];
        Change(all =>
        {
            added = [.. WithLineMarkets(all, Restock.Lines(due, all, StoreText.NewId))];
            all.AddRange(added);
        });
        return [.. due.Where(s => added.Any(e => ShoppingList.KeyOf(e.Name) == s.Key))];
    }

    /// <summary>Notes the items of a receipt as bought on its day; only items on the list count.</summary>
    public void NoteBought(IEnumerable<string?> names, DateOnly day)
    {
        ArgumentNullException.ThrowIfNull(names);
        lock (_gate)
        {
            var keys = names.OfType<string>().Select(ShoppingList.KeyOf).ToHashSet(StringComparer.Ordinal);
            NoteBought(Load(), keys, day);
        }
    }

    /// <summary>Learns from ticks: a line ticked off was bought, one opened again was not.</summary>
    private void LearnTicks(IReadOnlyList<ShoppingEntry> before, IReadOnlyList<ShoppingEntry> after)
    {
        var changed = before.Zip(after).Where(p => p.First.Done != p.Second.Done).Select(p => p.Second).ToList();
        NoteBought(after, changed.Where(e => e.Done).Select(e => ShoppingList.KeyOf(e.Name)).ToHashSet(StringComparer.Ordinal), null);
        foreach (var key in changed.Where(e => !e.Done).Select(e => ShoppingList.KeyOf(e.Name)).Distinct(StringComparer.Ordinal))
        {
            Habits?.TakeBack(key);
        }
    }

    private void NoteBought(IEnumerable<ShoppingEntry> all, HashSet<string> keys, DateOnly? day) =>
        Habits?.Buy(
            ShoppingList.Bought(all)
                .GroupBy(e => ShoppingList.KeyOf(e.Name), StringComparer.Ordinal)
                .Where(line => keys.Contains(line.Key))
                .Select(line => (line.Key, line.First().Name, line.Select(e => e.Department).FirstOrDefault(d => d is not null),
                    line.Any(e => e.RecipeId is null))),
            day);

    /// <summary>Learns that open own lines were taken off the list without buying them.</summary>
    private void LearnDeclined(IEnumerable<ShoppingEntry> removed, bool offeredCounts)
    {
        foreach (var line in removed.Where(e => e is { Done: false, RecipeId: null }).GroupBy(e => ShoppingList.KeyOf(e.Name), StringComparer.Ordinal))
        {
            Habits?.Decline(line.Key, offeredCounts && line.Any(e => e.Batch == Restock.Batch));
        }
    }
}
