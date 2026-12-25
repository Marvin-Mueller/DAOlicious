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

    /// <summary>Told which items <see cref="RunningLow"/> just put on the list.</summary>
    public Action<IReadOnlyCollection<string>>? Offered { get; init; }

    /// <summary>Where a restock line that could not be stored is reported.</summary>
    public ILogger? Logger { get; init; }

    /// <summary>
    /// Puts what is running low on the list. The list is read here, so a write that fails (full
    /// volume) must not take the page with it: the line comes with a later read.
    /// </summary>
    private void AddRunningLow()
    {
        try
        {
            if (AddRestock(RunningLow?.Invoke() ?? []) is { Count: > 0 } added)
            {
                Offered?.Invoke([.. added.Select(s => s.Key)]);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (Logger is not null)
            {
                LogRestockFailed(Logger, ex);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Restock lines could not be stored")]
    private static partial void LogRestockFailed(ILogger logger, Exception exception);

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

    /// <summary>Takes the open restock lines of these items off the list again (cooking was undone).</summary>
    public void RemoveRestock(IReadOnlyCollection<string> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (keys.Count > 0)
        {
            Change(all => all.RemoveAll(e => !e.Done && e.Batch == Restock.Batch && keys.Contains(ShoppingList.KeyOf(e.Name))));
        }
    }

    /// <summary>Notes the items of a receipt as bought on its day; only items on the list count.</summary>
    public void NoteBought(IEnumerable<string?> names, DateOnly day)
    {
        ArgumentNullException.ThrowIfNull(names);
        lock (_gate)
        {
            var keys = names.OfType<string>().Select(ShoppingList.KeyOf).ToHashSet(StringComparer.Ordinal);
            NoteBought(Load(), keys, _ => day);
        }
    }

    /// <summary>Learns from ticks: a line ticked off was bought, one opened again was not.</summary>
    private void LearnTicks(IReadOnlyList<ShoppingEntry> before, IReadOnlyList<ShoppingEntry> after, IReadOnlyDictionary<string, TimeSpan>? ago = null)
    {
        if (Habits is null)
        {
            return;
        }

        // A tick made offline counts on its own day; one that is too old says no day at all.
        DateOnly? Day(string key)
        {
            var since = ago?.GetValueOrDefault(key) ?? TimeSpan.Zero;
            return since > ShoppingWalks.MaxAge ? null : Habits.DayBefore(since > TimeSpan.Zero ? since : TimeSpan.Zero);
        }

        var changed = before.Zip(after).Where(p => p.First.Done != p.Second.Done).Select(p => p.Second).ToList();
        NoteBought(after, changed.Where(e => e.Done).Select(e => ShoppingList.KeyOf(e.Name)).ToHashSet(StringComparer.Ordinal), Day);
        foreach (var key in changed.Where(e => !e.Done).Select(e => ShoppingList.KeyOf(e.Name)).Distinct(StringComparer.Ordinal))
        {
            Habits.TakeBack(key);
        }
    }

    private void NoteBought(IEnumerable<ShoppingEntry> all, HashSet<string> keys, Func<string, DateOnly?> dayOf) =>
        Habits?.Buy(
            ShoppingList.Bought(all)
                .GroupBy(e => ShoppingList.KeyOf(e.Name), StringComparer.Ordinal)
                .Where(line => keys.Contains(line.Key))
                .Select(line => (Line: line, Day: dayOf(line.Key)))
                .Where(bought => bought.Day is not null)
                .Select(bought => (bought.Line.Key, bought.Line.First().Name, bought.Line.Select(e => e.Department).FirstOrDefault(d => d is not null),
                    bought.Line.Any(e => e.RecipeId is null), bought.Day!.Value)));

    /// <summary>Learns that open own lines were taken off the list without buying them.</summary>
    private void LearnDeclined(IEnumerable<ShoppingEntry> removed, bool offeredCounts)
    {
        foreach (var line in removed.Where(e => e is { Done: false, RecipeId: null }).GroupBy(e => ShoppingList.KeyOf(e.Name), StringComparer.Ordinal))
        {
            Habits?.Decline(line.Key, offeredCounts && line.Any(e => e.Batch == Restock.Batch));
        }
    }
}
