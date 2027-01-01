namespace DAOlicious.Data;

/// <summary>A day the household bought an item.</summary>
/// <param name="Day">The day.</param>
/// <param name="Own">
/// The item was on the list for its own sake. False: only recipes needed it. That says
/// something is at home again, but nothing about how often the household buys it.
/// </param>
/// <param name="Shift">
/// Days to add to the gap before it, where the app's own offer moved the purchase
/// (<see cref="Offer"/>): the app must not learn from its own reminder.
/// </param>
/// <param name="Again">
/// Further notes of the same trip, such as the tick the day after a receipt's date: taking one
/// of them back leaves the purchase.
/// </param>
/// <param name="Packs">How many usual purchases it stands for: stocked up, it lasts that many gaps.</param>
public sealed record Purchase(DateOnly Day, bool Own, int Shift = 0, int Again = 0, int Packs = 1);

/// <summary>The app put the item on the list by itself.</summary>
/// <param name="Day">The day it did.</param>
/// <param name="Late">Days it held the item back beyond the usual gap: still at home, or bought for a recipe meanwhile.</param>
public sealed record Offer(DateOnly Day, int Late);

/// <summary>What was known before the last purchase was noted, for a tick taken back.</summary>
/// <param name="Day">Day of that purchase.</param>
/// <param name="Before">The habit before it.</param>
public sealed record LastNoted(DateOnly Day, BuyingHabit Before);

/// <summary>What the household bought when, per item key (docs/features/restock.md point 7).</summary>
/// <param name="Key">Merge key of the name (<see cref="ShoppingList.KeyOf"/>), shared with list and pantry.</param>
/// <param name="Name">Name as last bought, for the restock line.</param>
/// <param name="Department">Store department (ADR 0024) of the restock line.</param>
/// <param name="Bought">The last purchases for its own sake and the last one for a recipe, oldest first.</param>
/// <param name="Paused">Day the household last took the item off the list without buying it.</param>
/// <param name="Declined">Restock lines removed in a row without a purchase in between.</param>
/// <param name="Offered">The app's last offer since the last purchase.</param>
/// <param name="Last">How to take the last purchase back.</param>
public sealed record BuyingHabit(
    string Key, string Name, string Department, IReadOnlyList<Purchase> Bought, DateOnly? Paused = null, int Declined = 0,
    Offer? Offered = null, LastNoted? Last = null);

/// <summary>
/// Learns how often the household buys an item and says when it is probably running low
/// (docs/features/restock.md point 7). Careful on purpose: a wrong line costs more trust than a
/// missing one. Pure: no I/O, the day comes in as input.
/// </summary>
public static class BuyingHabits
{
    /// <summary>Purchases needed before an item counts as bought regularly.</summary>
    public const int MinPurchases = 4;

    /// <summary>Purchases for its own sake kept per item: old ones must not outvote how the household buys today.</summary>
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
    /// for good starts from scratch. A receipt from before the item was taken off the list says
    /// nothing about that choice, so the choice stays.
    /// </summary>
    public static IReadOnlyList<BuyingHabit> Buy(
        IReadOnlyList<BuyingHabit> habits, string key, string name, string department, bool own, DateOnly day, int packs = 1)
    {
        ArgumentNullException.ThrowIfNull(habits);
        var known = habits.FirstOrDefault(h => h.Key == key) ?? new BuyingHabit(key, name, department, []);
        var beforePause = day < known.Paused;
        // Only a purchase for its own sake revives an item that was turned down for good.
        if (IsStopped(known) && (!own || beforePause))
        {
            return habits;
        }

        var bought = new BuyingHabit(key, name, department, Add(known, own, day, Math.Max(1, packs)),
            Paused: beforePause ? known.Paused : null,
            Declined: own && !beforePause ? 0 : known.Declined,
            Last: new LastNoted(day, known with { Last = null }));
        return [.. habits.Where(h => h.Key != key).Append(bought)
            .OrderBy(h => h.Bought.Count == 0 ? DateOnly.MinValue : h.Bought[^1].Day).TakeLast(MaxItems)];
    }

    /// <summary>
    /// Takes back what was noted for <paramref name="day"/>: the line was ticked off by mistake.
    /// Everything is as before the tick, also an earlier purchase of that day and a refusal.
    /// </summary>
    public static IReadOnlyList<BuyingHabit> TakeBack(IReadOnlyList<BuyingHabit> habits, string key, DateOnly day) =>
        Change(habits, key, h => h.Last is { } last && last.Day == day ? last.Before : h);

    /// <summary>
    /// Takes back the purchase of <paramref name="day"/>, also when later ones were noted since: the
    /// gap after its own-sake purchase is a new one then, so the next <see cref="Purchase.Shift"/> no
    /// longer fits. A trip noted twice only loses one note.
    /// </summary>
    public static IReadOnlyList<BuyingHabit> Forget(IReadOnlyList<BuyingHabit> habits, string key, DateOnly day) =>
        Change(habits, key, h => h.Last is { } last && last.Day == day
            ? last.Before
            : Without(h, day) with { Last = h.Last is { } later ? later with { Before = Without(later.Before, day) } : null });

    private static BuyingHabit Without(BuyingHabit habit, DateOnly day)
    {
        if (habit.Bought.FirstOrDefault(p => p.Day == day) is not { } gone)
        {
            return habit;
        }

        if (gone.Again > 0)
        {
            return habit with { Bought = [.. habit.Bought.Select(p => p == gone ? p with { Again = p.Again - 1 } : p)] };
        }

        var next = gone.Own ? habit.Bought.FirstOrDefault(p => p.Own && p.Day > day) : null;
        return habit with { Bought = [.. habit.Bought.Where(p => p != gone).Select(p => p == next ? p with { Shift = 0 } : p)] };
    }

    /// <summary>
    /// Notes that these items just came onto the list by themselves, so that a purchase the offer
    /// brought forward or held back does not count as a new rhythm.
    /// </summary>
    public static IReadOnlyList<BuyingHabit> Offered(
        IReadOnlyList<BuyingHabit> habits, IReadOnlyCollection<string> keys, IReadOnlyList<PantryItem> pantry, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(pantry);
        return keys.Aggregate(habits, (all, key) => Change(all, key, h =>
        {
            if (Rhythm(h) is not { } rhythm)
            {
                return h;
            }

            var own = h.Bought.Last(p => p.Own);
            var heldBack = pantry.Any(p => p.Key == key) || h.Bought[^1].Day > own.Day;
            var usual = h.Paused > own.Day ? h.Paused.Value.AddDays(rhythm) : own.Day.AddDays(Usual(own, rhythm));
            return h with { Offered = new Offer(today, heldBack ? Math.Max(0, today.DayNumber - usual.DayNumber) : 0) };
        }));
    }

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
        Purchase[] own = [.. habit.Bought.Where(p => p.Own)];
        if (IsStopped(habit) || own.Length < MinPurchases)
        {
            return null;
        }

        int[] gaps = [.. own.Zip(own.Skip(1), (a, b) => (b.Day.DayNumber - a.Day.DayNumber + b.Shift - Carried(a)) / a.Packs).Order()];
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
    /// at home. A staple marked by hand wins with its threshold; a habit that has ended is none.
    /// </summary>
    public static IReadOnlyList<Staple> WithStaples(IReadOnlyList<BuyingHabit> habits, IReadOnlyList<Staple> staples, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(habits);
        ArgumentNullException.ThrowIfNull(staples);
        var marked = staples.Select(s => s.Key).ToHashSet(StringComparer.Ordinal);
        return [.. staples, .. habits.Where(h => !marked.Contains(h.Key) && Rhythm(h) is { } rhythm && !HasEnded(h, rhythm, today)).Select(AsStaple)];
    }

    private static bool IsDue(BuyingHabit habit, bool atHome, DateOnly today)
    {
        if (Rhythm(habit) is not { } rhythm)
        {
            return false;
        }

        var over = Lasts(habit, rhythm);
        over = habit.Paused is { } paused && paused.AddDays(rhythm) > over ? paused.AddDays(rhythm) : over;
        return today >= over.AddDays(atHome ? rhythm / 2 : -1) && !HasEnded(habit, rhythm, today);
    }

    /// <summary>
    /// How many more packs make sense when stocking up: as many gaps as fit into <paramref name="days"/>, without what
    /// is still there: <paramref name="atHome"/> packs when somebody counted them, else what earlier purchases last for. Null while
    /// no rhythm shows, the habit has ended, the item was just taken off the list, or a stock still lasts longer than one usual gap.
    /// </summary>
    public static (int Packs, int Rhythm)? Ahead(BuyingHabit habit, int days, DateOnly today, int? atHome = null)
    {
        ArgumentNullException.ThrowIfNull(habit);
        if (Rhythm(habit) is not { } rhythm || HasEnded(habit, rhythm, today) || habit.Paused?.AddDays(rhythm) > today)
        {
            return null;
        }

        var left = Math.Max(0, Lasts(habit, rhythm).DayNumber - today.DayNumber);
        return left > rhythm && habit.Bought.Any(p => p.Packs > 1)
            ? null
            : (Math.Max(0, days - ((atHome * rhythm) ?? left)) / rhythm, rhythm);
    }

    /// <summary>
    /// The day everything bought so far is probably used up. A stock adds to what is left; a single purchase before
    /// that day more likely means it ran out early, so it adds nothing.
    /// </summary>
    private static DateOnly Lasts(BuyingHabit habit, int rhythm) => habit.Bought.Aggregate(DateOnly.MinValue, (until, p) =>
    {
        var start = p.Packs > 1 && until > p.Day ? until : p.Day;
        var end = start.AddDays(rhythm * p.Packs);
        return end > until ? end : until;
    });

    /// <summary>Days of supply that were still there when a stock was bought; its shift says so.</summary>
    private static int Carried(Purchase purchase) => purchase.Packs > 1 ? Math.Max(0, purchase.Shift) : 0;

    /// <summary>Days from this purchase to the next one at the usual pace.</summary>
    private static int Usual(Purchase purchase, int rhythm) => (rhythm * purchase.Packs) + Carried(purchase);

    /// <summary>Three gaps without a purchase: the household buys it no more.</summary>
    private static bool HasEnded(BuyingHabit habit, int rhythm, DateOnly today) =>
        today > Lasts(habit, rhythm).AddDays(rhythm * 2);

    /// <summary>
    /// The purchases with one more. Recipe purchases never push out the item's own: only the
    /// last one is kept, which is all the wait needs.
    /// </summary>
    private static IReadOnlyList<Purchase> Add(BuyingHabit habit, bool own, DateOnly day, int packs)
    {
        var before = IsStopped(habit) ? [] : habit.Bought;
        if (before.FirstOrDefault(p => Math.Abs(p.Day.DayNumber - day.DayNumber) <= 1) is { } same)
        {
            return [.. before.Select(p => p == same ? p with { Own = p.Own || own, Again = p.Again + 1, Packs = Math.Max(p.Packs, packs) } : p)];
        }

        // An older receipt splits the gap of the next purchase, so its shift no longer fits.
        var next = before.FirstOrDefault(p => p.Own && p.Day > day);
        List<Purchase> all = [.. before.Select(p => own && p == next ? p with { Shift = 0 } : p),
            new Purchase(day, own, own && next is null ? ShiftOf(habit, day, packs) : 0, Packs: packs)];
        return [.. all.Where(p => p.Own).OrderBy(p => p.Day).TakeLast(KeptPurchases)
            .Concat(all.Where(p => !p.Own).OrderBy(p => p.Day).TakeLast(1)).OrderBy(p => p.Day)];
    }

    /// <summary>
    /// How far the app's offer moved a purchase on <paramref name="day"/>. Bought early because the
    /// line was already there: the usual gap counts. Held back: the days the app waited do not
    /// count, nor those until the next trip. Without an offer the gap counts as it is, so a
    /// household that buys more often than before still shortens its rhythm. A stock is bought when the
    /// trip is, not when the item runs out, so what was left then does not count either.
    /// </summary>
    private static int ShiftOf(BuyingHabit habit, DateOnly day, int packs)
    {
        if (packs > 1 && Rhythm(habit) is { } pace)
        {
            var before = habit.Bought.Last(p => p.Own);
            var left = Math.Min(Lasts(habit, pace).DayNumber, before.Day.DayNumber + Usual(before, pace)) - day.DayNumber;
            if (left > 0)
            {
                return left;
            }
        }

        if (habit.Offered is not { } offer || offer.Day > day || habit.Paused >= offer.Day || Rhythm(habit) is not { } rhythm)
        {
            return 0;
        }

        var last = habit.Bought.Last(p => p.Own);
        var gap = day.DayNumber - last.Day.DayNumber;
        var open = day.DayNumber - offer.Day.DayNumber;
        var waited = offer.Late == 0 ? 0 : offer.Late + (open <= rhythm ? open : 0);
        return Math.Max(Usual(last, rhythm), gap - waited) - gap;
    }

    private static bool IsStopped(BuyingHabit habit) => habit.Declined >= MaxDeclined;

    private static Staple AsStaple(BuyingHabit habit) => new(habit.Key, habit.Name, habit.Department);

    private static IReadOnlyList<BuyingHabit> Change(IReadOnlyList<BuyingHabit> habits, string key, Func<BuyingHabit, BuyingHabit> change)
    {
        ArgumentNullException.ThrowIfNull(habits);
        return habits.Any(h => h.Key == key) ? [.. habits.Select(h => h.Key == key ? change(h) : h)] : habits;
    }
}
