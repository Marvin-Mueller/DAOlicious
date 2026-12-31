namespace DAOlicious.Data;

/// <summary>
/// What cooking a recipe took out of one pantry row (docs/features/pantry.md point 4).
/// </summary>
/// <param name="Key">Item key of the pantry row.</param>
/// <param name="Name">Display name of the pantry row.</param>
/// <param name="Taken">Amounts taken out automatically (same unit as at home, or g/kg, ml/l).</param>
/// <param name="Left">What stays after taking out; empty with <see cref="Unclear"/> false = all gone.</param>
/// <param name="Unclear">The recipe used some of it in an amount the app cannot take out
/// (no amount, another unit, or nothing known at home): the last cooking screen asks whether it is empty.</param>
public sealed record PantryUse(
    string Key,
    string Name,
    IReadOnlyList<PantryAmount> Taken,
    IReadOnlyList<PantryAmount> Left,
    bool Unclear)
{
    /// <summary>Everything known was taken and nothing is unclear: the row goes.</summary>
    public bool UsedUp => !Unclear && Left.Count == 0;
}

/// <summary>A line one portion goes without (docs/features/split-portion.md), as far as the pantry cares.</summary>
/// <param name="Share">The portion's share of the dish (0 to 1).</param>
/// <param name="Portion">What the portion gets instead; null = nothing.</param>
public sealed record PortionTakenOut(double Share, SubstitutionDto? Portion);

/// <summary>
/// What cooking changed in one pantry row, kept so that it can be put back (docs/features/pantry.md point 4).
/// </summary>
/// <param name="Before">The row before.</param>
/// <param name="Taken">What was taken out; everything that was there when the row went.</param>
/// <param name="Gone">The row went.</param>
/// <param name="Unclear">Some of it was used in an amount the app cannot take out, so the row stays as it was.</param>
public sealed record PantryTake(PantryItem Before, IReadOnlyList<PantryAmount> Taken, bool Gone, bool Unclear);

/// <summary>What a dish finished later changed, with the day it was cooked.</summary>
/// <param name="Take">What it changed in one row; <see cref="PantryTake.Before"/> is the row as that dish found it.</param>
/// <param name="CookedOn">The day it was cooked, which is not the day it arrived here for a tap that waited offline.</param>
public sealed record LaterTake(PantryTake Take, DateOnly CookedOn);

public static partial class Pantry
{
    /// <summary>
    /// Which pantry rows a cooked recipe used and how much of them (docs/features/pantry.md point 4). An entry
    /// (from <see cref="ShoppingList.FromRecipe"/>: substitutes applied, scaled to the party)
    /// uses the row with the same item key, without one the first row whose name covers it
    /// (<see cref="PantryCoverage.Covers"/>, "Basmatireis" for "Reis"). Amounts in the row's unit
    /// (or g/kg, ml/l) are taken out, never below zero; everything else marks the row as unclear.
    /// Staples (salt, pepper, oil, water) are left out, and so are frozen dishes
    /// (<see cref="Freezer.IsDish"/>): they are cooked portions, not ingredients, even when
    /// their title contains an ingredient word. Rows come in pantry order.
    /// </summary>
    public static IReadOnlyList<PantryUse> Used(IReadOnlyList<PantryItem> pantry, IEnumerable<ShoppingEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        ArgumentNullException.ThrowIfNull(entries);

        var lines = entries
            .Where(e => !string.IsNullOrWhiteSpace(e.Name) && !PantryCoverage.Staples.Contains(e.Name.Trim(), StringComparer.OrdinalIgnoreCase))
            .ToList();
        var uses = new List<PantryUse>();
        var claimed = new HashSet<ShoppingEntry>(ReferenceEqualityComparer.Instance);
        var rows = pantry.Where(p => !Freezer.IsDish(p)).ToList();
        // A food with a row of its own stays out of the rows that merely cover it: cream and its lactose-free
        // substitute can both be used and both be at home.
        var own = rows.Select(r => r.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var item in rows)
        {
            var used = lines.Where(e => !claimed.Contains(e)
                && (ShoppingList.KeyOf(e.Name) is var key && own.Contains(key) ? key == item.Key : PantryCoverage.Covers(item.Name, e.Name.Trim()))).ToList();
            if (used.Count == 0)
            {
                continue;
            }

            claimed.UnionWith(used);
            uses.Add(TakeOut(item, used));
        }

        return uses;
    }

    /// <summary>
    /// The ingredient lines as the cooking mode shows them (what was really used): the
    /// recipe's own lines scaled by <paramref name="factor"/> (the party's portions, fractions
    /// kept, unlike buying), with the substitute in place of the original only where
    /// <paramref name="adapted"/> changed the line (amount × its ratio). Null
    /// <paramref name="adapted"/> = cooked as written (chosen, Red, or nothing to adapt).
    /// A line in <paramref name="takenOut"/> (by its index) is used for the others' share only, and the
    /// portion's substitute for the rest.
    /// No shopping hints: no extra substitute of a partial swap, no entry for a flag without a line.
    /// </summary>
    public static IReadOnlyList<ShoppingEntry> Cooked(RecipeDetail recipe, double factor, AdaptedRecipe? adapted,
        IReadOnlyDictionary<int, PortionTakenOut>? takenOut = null, IReadOnlySet<int>? leftOut = null)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        var entries = new List<ShoppingEntry>(recipe.Ingredients.Count);
        for (var i = 0; i < recipe.Ingredients.Count; i++)
        {
            if (leftOut?.Contains(i) == true)
            {
                continue;
            }

            var line = recipe.Ingredients[i];
            var unit = string.IsNullOrWhiteSpace(line.Unit) ? null : line.Unit.Trim();
            // The cooked form of the same food is the food itself, so the whole line was used.
            if (takenOut?.GetValueOrDefault(i) is { Portion: not { Cooks: true } } split)
            {
                entries.Add(Used(ShoppingList.NameOf(line), Portions.Scale(line.Amount, unit, factor * (1 - split.Share)), unit));
                if (split.Portion is { ToDisplay.Length: > 0 } portion)
                {
                    var own = portion.MeasureFor(unit, line.Amount);
                    entries.Add(Used(portion.ToDisplay, Portions.Scale(line.Amount, own.Unit, factor * split.Share * own.Ratio), own.Unit));
                }

                continue;
            }

            var swap = adapted?.LineAt(i) is { } changed ? adapted.Swaps.FirstOrDefault(s => s.Original == changed.Original) : null;
            var name = swap?.Substitute ?? ShoppingList.NameOf(line);
            // A substitute in its own unit ("¾ TL Agar-Agar" for "6 Blatt Gelatine") is used in that unit.
            var measure = swap?.MeasureFor(unit, line.Amount) ?? new SubstituteMeasure(1.0, unit, null);
            var amount = Portions.Scale(line.Amount, measure.Unit, factor * measure.Ratio);
            entries.Add(Used(name, amount, measure.Unit));
        }

        return entries;

        ShoppingEntry Used(string name, double? amount, string? unit)
        {
            return new("", name, amount, unit, null, [], false, recipe.Id, recipe.Title, false);
        }
    }

    /// <summary>
    /// Takes out what was cooked: rows used up (automatically or ticked as "empty" in
    /// <paramref name="emptyKeys"/>) go, the other used rows keep what is left (unclear amounts
    /// stay as they were) and count as opened from
    /// <paramref name="today"/> on (the pack is open now), unless they were opened earlier.
    /// </summary>
    public static IReadOnlyList<PantryItem> TakeOut(
        IReadOnlyList<PantryItem> pantry, IReadOnlyList<PantryUse> uses, IReadOnlyCollection<string> emptyKeys, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        ArgumentNullException.ThrowIfNull(uses);
        ArgumentNullException.ThrowIfNull(emptyKeys);

        var byKey = uses.ToDictionary(u => u.Key);
        return [.. pantry
            .Where(p => !(byKey.TryGetValue(p.Key, out var use) && (use.UsedUp || emptyKeys.Contains(p.Key))))
            .Select(p => byKey.TryGetValue(p.Key, out var use) && (use.Taken.Count > 0 || p.Opened is null)
                ? p with { Amounts = use.Taken.Count > 0 ? use.Left : p.Amounts, Opened = p.Opened ?? today }
                : p)];
    }

    /// <summary>What <see cref="TakeOut(IReadOnlyList{PantryItem}, IReadOnlyList{PantryUse}, IReadOnlyCollection{string}, DateOnly)"/> does to each used row, to show it and to put it back.</summary>
    public static IReadOnlyList<PantryTake> Takes(IReadOnlyList<PantryItem> pantry, IReadOnlyList<PantryUse> uses, IReadOnlyCollection<string> emptyKeys)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        ArgumentNullException.ThrowIfNull(uses);
        ArgumentNullException.ThrowIfNull(emptyKeys);
        var rows = pantry.ToDictionary(p => p.Key);
        return [.. uses.Select(u => u.UsedUp || emptyKeys.Contains(u.Key)
            ? new PantryTake(rows[u.Key], rows[u.Key].Amounts, Gone: true, Unclear: false)
            : new PantryTake(rows[u.Key], u.Taken, Gone: false, u.Unclear))];
    }

    /// <summary>
    /// Puts back what cooking took out ("Undo"). It adds to what is there now, so what somebody
    /// bought or changed since stays. A row that went comes back; one that cooking left and somebody
    /// removed since stays away, unless a later dish used up the rest: then it comes back with what this one
    /// took, opened on the day the later dish found. The pack counts as closed again when cooking had
    /// opened it and no later dish used it; otherwise the next dish that used it opened it, on its own day.
    /// A day somebody set stays, unless it is the day of this dish: the two look the same.
    /// A dish that was put back and found the pack opened by another one moved the day to its own: undone
    /// once more, it hands back the day it found, or the day of an earlier dish that was put back after it.
    /// Not covered: a row the dishes used up between them. When the earlier dish was undone and put back, the
    /// undo of the later one brings the rest back as a closed pack although the earlier dish counts.
    /// </summary>
    /// <param name="since">What dishes finished after this one changed, in that order, and what the others
    /// took from a pack they found opened on this dish's day.</param>
    public static IReadOnlyList<PantryItem> PutBack(
        IReadOnlyList<PantryItem> pantry, IReadOnlyList<PantryTake> takes, DateOnly cookedOn, IReadOnlyList<LaterTake>? since = null)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        ArgumentNullException.ThrowIfNull(takes);
        var byKey = takes.ToDictionary(t => t.Before.Key);
        var later = (since ?? []).ToLookup(l => l.Take.Before.Key);
        var there = pantry.Select(p => p.Key).ToHashSet(StringComparer.Ordinal);
        return [.. pantry.Select(p => byKey.TryGetValue(p.Key, out var take)
                ? p with
                {
                    Amounts = Sum(p.Amounts, take.Taken),
                    Opened = take switch
                    {
                        { Before.Opened: null } when p.Opened == cookedOn && !later.Contains(p.Key) => null,
                        { Gone: true } => p.Opened ?? take.Before.Opened,
                        { Before.Opened: null } when p.Opened == cookedOn => NextOpened(p.Key) ?? p.Opened,
                        { Before.Opened: { } found } when p.Opened == cookedOn => NextOpened(p.Key) is { } next && next < found ? next : found,
                        _ => p.Opened,
                    },
                }
                : p),
            .. takes.Where(t => t.Gone && !there.Contains(t.Before.Key)).Select(t => t.Before),
            .. takes.Where(t => !t.Gone && t.Taken.Count > 0 && !there.Contains(t.Before.Key) && later[t.Before.Key].Any(l => l.Take.Gone))
                .Select(t => t.Before with { Amounts = t.Taken, Opened = OpenedBeforeItWent(t) })];

        DateOnly? NextOpened(string key)
        {
            // The earliest of them, not the first that took: a dish that was put back took late.
            return later[key].Where(l => l.Take.Before.Opened == cookedOn).Min(l => (DateOnly?)l.CookedOn);
        }

        DateOnly? OpenedBeforeItWent(PantryTake take)
        {
            var found = later[take.Before.Key].First(l => l.Take.Gone).Take.Before.Opened ?? take.Before.Opened ?? cookedOn;
            return take.Before.Opened is null && found == cookedOn ? NextOpened(take.Before.Key) ?? found : found;
        }
    }

    /// <summary>
    /// What a cooking that was put back took this time, read from the rows as they were and as they are:
    /// another dish may have used the same food meanwhile, so it can take the last of it now. A row that
    /// did not change stays only when nobody knew how much was used and the pack was open already: undoing
    /// that changes nothing, but it can still be said to be empty.
    /// </summary>
    public static IReadOnlyList<PantryTake> TakesAgain(IReadOnlyList<PantryItem> before, IReadOnlyList<PantryItem> after, IReadOnlyList<PantryTake> takes)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        ArgumentNullException.ThrowIfNull(takes);
        List<PantryTake> again = [];
        foreach (var take in takes)
        {
            var row = before.FirstOrDefault(p => p.Key == take.Before.Key);
            var left = after.FirstOrDefault(p => p.Key == take.Before.Key);
            if (row is not null && left is null)
            {
                again.Add(new PantryTake(row, row.Amounts, Gone: true, Unclear: false));
            }
            else if (row is not null && Differs([row], [left!]))
            {
                again.Add(new PantryTake(row, [.. row.Amounts.Select(a => a with { Amount = Math.Round(a.Amount - In(left, a.Unit), 6) }).Where(a => a.Amount > Rounding)], Gone: false, take.Unclear));
            }
            else if (take is { Gone: false, Unclear: true, Taken.Count: 0, Before.Opened: not null })
            {
                again.Add(take);
            }
        }

        return again;
    }

    /// <summary>Whether two states of the pantry differ in a row, an amount or an opened pack.</summary>
    public static bool Differs(IReadOnlyList<PantryItem> before, IReadOnlyList<PantryItem> after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        return before.Count != after.Count
            || before.Zip(after).Any(p => p.First.Key != p.Second.Key || p.First.Opened != p.Second.Opened || !p.First.Amounts.SequenceEqual(p.Second.Amounts));
    }

    /// <summary>
    /// Rows cooking left because nobody knew how much was used, and that somebody says are empty
    /// afterwards. Each take then covers the whole row, so putting it back brings all of it.
    /// </summary>
    public static IReadOnlyList<PantryTake> Emptied(IReadOnlyList<PantryItem> pantry, IReadOnlyList<PantryTake> takes, IReadOnlyCollection<string> emptyKeys)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        ArgumentNullException.ThrowIfNull(takes);
        ArgumentNullException.ThrowIfNull(emptyKeys);
        return [.. takes.Select(t => t is { Unclear: true, Gone: false } && emptyKeys.Contains(t.Before.Key) && pantry.FirstOrDefault(p => p.Key == t.Before.Key) is { } row
            ? All(t, Sum(row.Amounts, t.Taken))
            : t)];

        static PantryTake All(PantryTake take, IReadOnlyList<PantryAmount> amounts)
        {
            return new(take.Before with { Amounts = amounts }, amounts, Gone: true, Unclear: false);
        }
    }

    private static PantryUse TakeOut(PantryItem item, IReadOnlyList<ShoppingEntry> used)
    {
        var left = item.Amounts.ToList();
        var taken = new List<PantryAmount>();
        var unclear = left.Count == 0;
        foreach (var entry in used)
        {
            var at = entry.Amount is > 0 ? left.FindIndex(a => Factor(entry.Unit, a.Unit) is not null) : -1;
            if (at < 0)
            {
                unclear = true;
                continue;
            }

            var have = left[at];
            var take = Math.Min(have.Amount, entry.Amount!.Value * Factor(entry.Unit, have.Unit)!.Value);
            taken = [.. Sum(taken, [have with { Amount = take }])];
            var rest = Math.Round(have.Amount - take, 3);
            if (rest > 0)
            {
                left[at] = have with { Amount = rest };
            }
            else
            {
                left.RemoveAt(at);
            }
        }

        return new PantryUse(item.Key, item.Name, taken, left, unclear);
    }

    /// <summary>
    /// Factor from the recipe unit into the pantry unit: 1 for the same unit (or both none),
    /// 1000 for kg into g or l into ml and back; null when they do not convert.
    /// </summary>
    internal static double? Factor(string? from, string? to)
    {
        var a = Unit(from);
        var b = Unit(to);
        return a == b ? 1 : Convert(a, b);
    }

    private static double? Convert(string from, string to) =>
        Base.TryGetValue(from, out var x) && Base.TryGetValue(to, out var y) && x.Dimension == y.Dimension
            ? x.Size / y.Size
            : null;

    /// <summary>"3 Stück" and a plain "3" are the same count.</summary>
    private static string Unit(string? unit) => (unit ?? "").Trim().TrimEnd('.').ToUpperInvariant() is var name && Pieces.Contains(name) ? "" : name;

    private static readonly string[] Pieces = ["STÜCK", "STUECK", "STK", "ST"];

    private static readonly Dictionary<string, (char Dimension, double Size)> Base = new()
    {
        ["G"] = ('m', 1),
        ["KG"] = ('m', 1000),
        ["ML"] = ('v', 1),
        ["CL"] = ('v', 10),
        ["DL"] = ('v', 100),
        ["L"] = ('v', 1000),
    };
}
