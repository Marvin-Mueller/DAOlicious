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

    /// <summary>Runs the write that adds them, so that the history can note it; null = just runs it.</summary>
    public Action<Action>? Noting { get; init; }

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
            if (RunningLow?.Invoke() is not { Count: > 0 } due)
            {
                return;
            }

            void Add()
            {
                if (AddRestock(due) is { Count: > 0 } added)
                {
                    Offered?.Invoke([.. added.Select(s => s.Key)]);
                }
            }

            if (Noting is null)
            {
                Add();
            }
            else
            {
                Noting(Add);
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
    /// The entries to buy as they are stored, for work in the background: unlike <see cref="GetAll"/>
    /// it adds nothing that is running low, which only happens when somebody reads the list.
    /// </summary>
    public IReadOnlyList<ShoppingEntry> Stored()
    {
        lock (_gate)
        {
            return [.. ShoppingList.Bought(Load())];
        }
    }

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

    /// <summary>
    /// Puts several packs on the list (<see cref="Abroad.StockUp"/>). The open line of the item becomes that many: a second
    /// entry beside one without an amount would leave the amount of the line, and with it its cost, unknown.
    /// </summary>
    public void AddStock(Abroad.StockSuggestion suggestion, string? addedBy)
    {
        ArgumentNullException.ThrowIfNull(suggestion);
        var stock = suggestion.ToEntry(StoreText.NewId(), addedBy);
        Change(all =>
        {
            var at = all.FindIndex(e => IsOpenOwn(e, suggestion.Key));
            if (at < 0)
            {
                all.Add(stock);
                return;
            }

            var id = all[at].Id;
            all[at] = all[at] with { Amount = stock.Amount, Unit = stock.Unit, Batch = stock.Batch, MarketId = stock.MarketId };
            _ = all.RemoveAll(e => e.Id != id && IsOpenOwn(e, suggestion.Key));
            for (var i = 0; i < all.Count; i++)
            {
                // One shop per line, also for what was ticked off before (as in SetLineMarkets).
                all[i] = ShoppingList.KeyOf(all[i].Name) == suggestion.Key ? all[i] with { MarketId = stock.MarketId } : all[i];
            }
        });
    }

    private static bool IsOpenOwn(ShoppingEntry entry, string key) => !entry.Done && entry.RecipeId is null && ShoppingList.KeyOf(entry.Name) == key;

    /// <summary>Takes the open restock lines of these items off the list again (cooking was undone).</summary>
    public void RemoveRestock(IReadOnlyCollection<string> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (keys.Count > 0)
        {
            Change(all => all.RemoveAll(e => !e.Done && e.Batch == Restock.Batch && keys.Contains(ShoppingList.KeyOf(e.Name))));
        }
    }

    /// <summary>Notes the items of a receipt as bought on its day, and returns them; only items on the list count.</summary>
    public IReadOnlyList<BoughtItem> NoteBought(IEnumerable<string?> names, DateOnly day)
    {
        ArgumentNullException.ThrowIfNull(names);
        lock (_gate)
        {
            var keys = names.OfType<string>().Select(ShoppingList.KeyOf).ToHashSet(StringComparer.Ordinal);
            return NoteBought(Load(), keys, _ => day, e => !e.Done);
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
        _ = NoteBought(after, changed.Where(e => e.Done).Select(e => ShoppingList.KeyOf(e.Name)).ToHashSet(StringComparer.Ordinal), Day, changed.Contains);
        foreach (var key in changed.Where(e => !e.Done).Select(e => ShoppingList.KeyOf(e.Name)).Distinct(StringComparer.Ordinal))
        {
            Habits.TakeBack(key);
        }
    }

    /// <param name="all">The list.</param>
    /// <param name="keys">The items that were bought.</param>
    /// <param name="dayOf">The day each was bought; null when nobody can tell.</param>
    /// <param name="isNow">The entries bought now: a stock ticked off earlier is no part of this purchase.</param>
    private IReadOnlyList<BoughtItem> NoteBought(IEnumerable<ShoppingEntry> all, HashSet<string> keys, Func<string, DateOnly?> dayOf, Func<ShoppingEntry, bool> isNow)
    {
        IReadOnlyList<BoughtItem> bought = [.. ShoppingList.Bought(all)
            .GroupBy(e => ShoppingList.KeyOf(e.Name), StringComparer.Ordinal)
            .Where(line => keys.Contains(line.Key))
            .Select(line => (Line: line, Day: dayOf(line.Key)))
            .Where(b => b.Day is not null)
            .Select(b => new BoughtItem(b.Line.Key, b.Line.First().Name, b.Line.Select(e => e.Department).FirstOrDefault(d => d is not null),
                b.Line.Any(e => e.RecipeId is null), b.Day!.Value, Packs: b.Line.Where(isNow).Select(StockBatch.Packs).DefaultIfEmpty(1).Max()))];
        return Habits?.Buy(bought) ?? bought;
    }

    /// <summary>Learns that open own lines were taken off the list without buying them.</summary>
    private void LearnDeclined(IEnumerable<ShoppingEntry> removed, bool offeredCounts)
    {
        foreach (var line in removed.Where(e => e is { Done: false, RecipeId: null }).GroupBy(e => ShoppingList.KeyOf(e.Name), StringComparer.Ordinal))
        {
            Habits?.Decline(line.Key, offeredCounts && line.Any(e => e.Batch == Restock.Batch));
        }
    }
}
