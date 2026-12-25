namespace DAOlicious.Data;

/// <summary>A day the household bought an item.</summary>
/// <param name="Day">The day.</param>
/// <param name="Own">
/// The item was on the list for its own sake. False: only recipes needed it. That says
/// something is at home again, but nothing about how often the household buys it.
/// </param>
public sealed record Purchase(DateOnly Day, bool Own);

/// <summary>What the household bought when, per item key (docs/features/restock.md point 7).</summary>
/// <param name="Key">Merge key of the name (<see cref="ShoppingList.KeyOf"/>), shared with list and pantry.</param>
/// <param name="Name">Name as last bought, for the restock line.</param>
/// <param name="Department">Store department (ADR 0024) of the restock line.</param>
/// <param name="Bought">The last purchases, oldest first.</param>
/// <param name="Paused">Day the household last took the item off the list without buying it.</param>
/// <param name="Declined">Restock lines removed in a row without a purchase in between.</param>
public sealed record BuyingHabit(
    string Key, string Name, string Department, IReadOnlyList<Purchase> Bought, DateOnly? Paused = null, int Declined = 0);

/// <summary>
/// Learns how often the household buys an item and says when it is probably running low
/// (docs/features/restock.md point 7). Careful on purpose: a wrong line costs more trust than a
/// missing one. Pure: no I/O, the day comes in as input.
/// </summary>
public static class BuyingHabits
{
    /// <summary>Purchases needed before an item counts as bought regularly.</summary>
    public const int MinPurchases = 4;

    /// <summary>Purchases kept per item: old ones must not outvote how the household buys today.</summary>
    public const int KeptPurchases = 6;

    /// <summary>Restock lines removed in a row after which the app stops offering the item.</summary>
    public const int MaxDeclined = 2;

    /// <summary>Most items kept; the ones not bought for longest go first.</summary>
    public const int MaxItems = 500;

    /// <summary>More often than this is bought on nearly every trip, and nobody needs reminding.</summary>
    private const int ShortestRhythm = 3;

    /// <summary>Rarer than this, a few purchases are chance rather than a rhythm.</summary>
    private const int LongestRhythm = 60;

    /// <summary>
    /// Notes that an item was bought. Ticking on one day and a receipt dated the day before are
    /// the same trip, so a neighbouring day adds nothing. An item the household had turned down
    /// for good starts from scratch.
    /// </summary>
    public static IReadOnlyList<BuyingHabit> Buy(
        IReadOnlyList<BuyingHabit> habits, string key, string name, string department, bool own, DateOnly day)
    {
        ArgumentNullException.ThrowIfNull(habits);
        var known = habits.FirstOrDefault(h => h.Key == key);
        var before = known is null || IsStopped(known) ? [] : known.Bought;
        var same = before.FirstOrDefault(p => Math.Abs(p.Day.DayNumber - day.DayNumber) <= 1);
        IReadOnlyList<Purchase> bought = same is null
            ? [.. before.Append(new Purchase(day, own)).OrderBy(p => p.Day).TakeLast(KeptPurchases)]
            : [.. before.Select(p => p == same ? p with { Own = p.Own || own } : p)];
        // Only a purchase for its own sake revives an item that was turned down for good.
        return known is not null && IsStopped(known) && !own
            ? habits
            : [.. habits.Where(h => h.Key != key).Append(new BuyingHabit(key, name, department, bought, Declined: own ? 0 : known?.Declined ?? 0))
                .OrderBy(h => h.Bought.Count == 0 ? DateOnly.MinValue : h.Bought[^1].Day).TakeLast(MaxItems)];
    }

    /// <summary>Takes back what was noted on <paramref name="day"/>: the line was ticked off by mistake.</summary>
    public static IReadOnlyList<BuyingHabit> TakeBack(IReadOnlyList<BuyingHabit> habits, string key, DateOnly day) =>
        Change(habits, key, h => h with { Bought = [.. h.Bought.Where(p => p.Day != day)] });

    /// <summary>
    /// The household took the item off the list without buying it: it waits a whole rhythm again.
    /// <paramref name="offered"/> = the line had come by itself; <see cref="MaxDeclined"/> of those in a row stop it.
    /// </summary>
    public static IReadOnlyList<BuyingHabit> Decline(IReadOnlyList<BuyingHabit> habits, string key, bool offered, DateOnly day) =>
        Change(habits, key, h => h with { Paused = day, Declined = h.Declined + (offered ? 1 : 0) });

    /// <summary>Undoes a <see cref="Decline"/>: the line is back on the list.</summary>
    public static IReadOnlyList<BuyingHabit> Undecline(IReadOnlyList<BuyingHabit> habits, string key, bool offered) =>
        Change(habits, key, h => h with { Paused = null, Declined = Math.Max(0, h.Declined - (offered ? 1 : 0)) });

    /// <summary>Stops offering the item until the household has bought it regularly anew.</summary>
    public static IReadOnlyList<BuyingHabit> Stop(IReadOnlyList<BuyingHabit> habits, string key) =>
        Change(habits, key, h => h with { Declined = MaxDeclined });

    /// <summary>
    /// Days between two purchases, or null while no rhythm shows: too few purchases for the
    /// item's own sake, gaps that differ too much (one in four may, for a holiday), or turned down.
    /// </summary>
    public static int? Rhythm(BuyingHabit habit)
    {
        ArgumentNullException.ThrowIfNull(habit);
        int[] days = [.. habit.Bought.Where(p => p.Own).Select(p => p.Day.DayNumber)];
        if (IsStopped(habit) || days.Length < MinPurchases)
        {
            return null;
        }

        int[] gaps = [.. days.Zip(days.Skip(1), (a, b) => b - a).Order()];
        var usual = gaps[gaps.Length / 2];
        var slack = Math.Max(2, usual * 0.4);
        return usual is >= ShortestRhythm and <= LongestRhythm && gaps.Count(g => Math.Abs(g - usual) > slack) <= gaps.Length / 4
            ? usual
            : null;
    }

    /// <summary>
    /// Items probably running low on <paramref name="today"/>, as staples for <see cref="Restock.Lines"/>.
    /// Due a day before the usual gap is over, so the line is there when the list gets written.
    /// An item still in the pantry waits half a gap longer, but not for ever: things like milk are
    /// rarely marked as used up. A staple at home follows its own rule (<see cref="Restock.Due"/>).
    /// Long after the usual gap the habit has ended, and nothing comes any more.
    /// </summary>
    public static IReadOnlyList<Staple> Due(
        IReadOnlyList<BuyingHabit> habits, IReadOnlyList<PantryItem> pantry, IReadOnlyList<Staple> staples, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(habits);
        ArgumentNullException.ThrowIfNull(pantry);
        ArgumentNullException.ThrowIfNull(staples);
        var home = pantry.Select(p => p.Key).ToHashSet(StringComparer.Ordinal);
        var marked = staples.Select(s => s.Key).ToHashSet(StringComparer.Ordinal);
        return [.. habits.Where(h => !(home.Contains(h.Key) && marked.Contains(h.Key)) && IsDue(h, home.Contains(h.Key), today)).Select(AsStaple)];
    }

    /// <summary>
    /// The household's staples and the items it buys regularly, for the moment something runs out
    /// at home. A staple marked by hand wins with its threshold.
    /// </summary>
    public static IReadOnlyList<Staple> WithStaples(IReadOnlyList<BuyingHabit> habits, IReadOnlyList<Staple> staples)
    {
        ArgumentNullException.ThrowIfNull(habits);
        ArgumentNullException.ThrowIfNull(staples);
        var marked = staples.Select(s => s.Key).ToHashSet(StringComparer.Ordinal);
        return [.. staples, .. habits.Where(h => !marked.Contains(h.Key) && Rhythm(h) is not null).Select(AsStaple)];
    }

    private static bool IsDue(BuyingHabit habit, bool atHome, DateOnly today)
    {
        if (Rhythm(habit) is not { } rhythm)
        {
            return false;
        }

        var last = habit.Bought[^1].Day.DayNumber;
        var since = today.DayNumber - Math.Max(last, habit.Paused?.DayNumber ?? last);
        return since >= (atHome ? rhythm * 3 / 2 : rhythm - 1) && today.DayNumber - last <= rhythm * 3;
    }

    private static bool IsStopped(BuyingHabit habit) => habit.Declined >= MaxDeclined;

    private static Staple AsStaple(BuyingHabit habit) => new(habit.Key, habit.Name, habit.Department);

    private static IReadOnlyList<BuyingHabit> Change(IReadOnlyList<BuyingHabit> habits, string key, Func<BuyingHabit, BuyingHabit> change)
    {
        ArgumentNullException.ThrowIfNull(habits);
        return habits.Any(h => h.Key == key) ? [.. habits.Select(h => h.Key == key ? change(h) : h)] : habits;
    }
}
