namespace DAOlicious.Data;

/// <summary>How the freezer's row of a dish stood when portions were put in, so exactly these can be taken back.</summary>
/// <param name="On">The day they went in.</param>
/// <param name="Before">Portions that were there already.</param>
/// <param name="Since">The day those were frozen; null when there were none.</param>
public sealed record FreezerPut(DateOnly On, int Before = 0, DateOnly? Since = null);

/// <summary>
/// What is in the freezer (docs/features/meal-prep.md point 5): cooked portions are pantry rows, not a
/// list of their own. A row per dish (key <c>dish:&lt;recipe id&gt;</c>, department
/// <see cref="Department"/>, source <see cref="Cooked"/>) counts portions; a batch puts its
/// freezer portions in, a meal eaten from the freezer takes its party's portions out. Pure
/// rules, no I/O; dates come in as input.
/// </summary>
public static class Freezer
{
    /// <summary>Source of a row put into the freezer from a cooked batch.</summary>
    public const string Cooked = "cooked";

    /// <summary>Store department of the rows (ADR 0024): frozen goods.</summary>
    public const string Department = "frozen";

    private const string Prefix = "dish:";

    /// <summary>Pantry key of a frozen dish.</summary>
    public static string Key(string recipeId) => Prefix + recipeId;

    /// <summary>Whether a pantry row holds frozen portions of a cooked dish.</summary>
    public static bool IsDish(PantryItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Key.StartsWith(Prefix, StringComparison.Ordinal) && item.Key.Length > Prefix.Length;
    }

    /// <summary>Recipe id of a frozen dish row, null for any other row.</summary>
    public static string? RecipeId(PantryItem item) => IsDish(item) ? item.Key[Prefix.Length..] : null;

    /// <summary>Portions in a row (a count without unit; 0 when unknown).</summary>
    public static int Portions(PantryItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return (int)Math.Round(item.Amounts.Where(a => a.Unit is null).Sum(a => a.Amount));
    }

    /// <summary>Frozen dishes with at least one portion, the longest frozen first (eat those first).</summary>
    public static IReadOnlyList<PantryItem> Dishes(IEnumerable<PantryItem> pantry)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        return [.. pantry.Where(p => IsDish(p) && Portions(p) > 0).OrderBy(p => p.Added).ThenBy(p => p.Name, StringComparer.Ordinal)];
    }

    /// <summary>Portions of one dish in the freezer.</summary>
    public static int PortionsOf(IEnumerable<PantryItem> pantry, string recipeId)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        return pantry.Where(p => p.Key == Key(recipeId)).Sum(Portions);
    }

    /// <summary>
    /// Puts cooked portions in: a new row frozen today, or more portions on the dish's row (the
    /// frozen date becomes today, as for a pack bought again). Nothing changes for no portions.
    /// </summary>
    public static IReadOnlyList<PantryItem> PutIn(IReadOnlyList<PantryItem> pantry, string recipeId, string title, int portions, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        if (portions <= 0 || string.IsNullOrWhiteSpace(recipeId))
        {
            return pantry;
        }

        var key = Key(recipeId);
        var at = pantry.ToList().FindIndex(p => p.Key == key);
        return at < 0
            ? [.. pantry, new PantryItem(key, (title ?? "").Trim(), [new PantryAmount(portions, null)], Department, today, Source: Cooked)]
            : [.. pantry.Select((p, i) => i == at ? p with { Amounts = [new PantryAmount(Portions(p) + portions, null)], Added = today } : p)];
    }

    /// <summary>
    /// Takes portions out, never below zero: the row goes when none are left. An unknown dish
    /// or no portions leave the pantry as it is.
    /// </summary>
    public static IReadOnlyList<PantryItem> TakeOut(IReadOnlyList<PantryItem> pantry, string recipeId, int portions)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        var key = Key(recipeId ?? "");
        return portions <= 0 || !pantry.Any(p => p.Key == key)
            ? pantry
            : [.. pantry
                .Select(p => p.Key == key ? p with { Amounts = [new PantryAmount(Math.Max(0, Portions(p) - portions), null)] } : p)
                .Where(p => p.Key != key || Portions(p) > 0)];
    }

    /// <summary>
    /// Takes portions back that <see cref="PutIn"/> added. Nothing happens once the row is gone or was
    /// filled again on another day: then those portions were eaten and these are others. The day the
    /// older portions were frozen comes back, unless more came in on the same day.
    /// </summary>
    public static IReadOnlyList<PantryItem> TakeBack(IReadOnlyList<PantryItem> pantry, string recipeId, int portions, FreezerPut put)
    {
        ArgumentNullException.ThrowIfNull(pantry);
        ArgumentNullException.ThrowIfNull(put);
        var key = Key(recipeId ?? "");
        if (pantry.FirstOrDefault(p => p.Key == key) is not { } row || row.Added != put.On)
        {
            return pantry;
        }

        var rest = TakeOut(pantry, recipeId ?? "", portions);
        return put.Since is { } since && Portions(row) <= put.Before + portions
            ? [.. rest.Select(p => p.Key == key ? p with { Added = since } : p)]
            : rest;
    }

    /// <summary>
    /// Whether the batch's freezer portions can go in now: it has some, they are not in yet,
    /// and its cooking day has come.
    /// </summary>
    public static bool CanPutIn(PlannedMeal meal, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(meal);
        return meal is { FreezerPortions: > 0, FreezerDone: false, FromFreezer: false } && meal.Day <= today;
    }

    /// <summary>
    /// Whether a meal eaten from the freezer can take its portions out now: not yet done, and
    /// from the evening before (thaw in the fridge overnight, then eat that day).
    /// </summary>
    public static bool CanTakeOut(PlannedMeal meal, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(meal);
        return meal is { FromFreezer: true, FreezerDone: false } && meal.Day <= today.AddDays(1);
    }

    /// <summary>Marks the freezer step of one meal as done; a copy of the plan, unchanged for an unknown id.</summary>
    public static IReadOnlyList<PlannedMeal> MarkDone(IReadOnlyList<PlannedMeal> plan, string? id)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return [.. plan.Select(m => m.Id == id ? m with { FreezerDone = true } : m)];
    }
}
