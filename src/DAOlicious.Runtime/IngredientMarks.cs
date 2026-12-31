namespace DAOlicious.Data;

/// <summary>
/// Links problematic flags to the recipe's ingredient lines, so the ingredient list can
/// mark them at a glance. Flags store the canonical name of their line; older rows only the
/// knowledge base's display name ("Sahne (Rahm)"), compared without the bracketed part.
/// Always case-insensitive. Pure string matching on stored data; no knowledge-base lookup.
/// All or nothing: if any flag finds no line (e.g. "Eier (Huhn)" vs "ei"), no line is marked,
/// because unmarked problem lines would look safe. The verdict panel always lists every flag.
/// A flag carried from the household's own recipe (<c>via</c>, ADR 0073) names a line of that
/// recipe, not of this one, so it marks no line here; <see cref="Carried"/> finds its line. A food
/// only the steps or the title name (ADR 0097) has no line at all: <see cref="Unmarked"/> lists it.
/// </summary>
public static class IngredientMarks
{
    /// <summary>For each ingredient line (same order), the flag it belongs to, or null; all null when not every flag matched.</summary>
    public static IReadOnlyList<FlaggedIngredientDto?> Match(
        IReadOnlyList<RecipeIngredientDto> ingredients,
        IReadOnlyList<FlaggedIngredientDto> flags)
    {
        ArgumentNullException.ThrowIfNull(ingredients);
        ArgumentNullException.ThrowIfNull(flags);

        var byName = new Dictionary<string, FlaggedIngredientDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var flag in flags.Where(f => f.HasLine))
        {
            _ = byName.TryAdd(NameOf(flag), flag);
        }

        var marks = ingredients.Select(i => byName.GetValueOrDefault(Normalize(i.CanonicalName))).ToList();
        var matched = marks.OfType<FlaggedIngredientDto>().Distinct().Count();
        return matched == byName.Count ? marks : [.. marks.Select(_ => (FlaggedIngredientDto?)null)];
    }

    /// <summary>
    /// The problems a line the household makes itself brings from the own recipe
    /// <paramref name="recipeId"/>, blocking ones first; empty when it brings none. A food that
    /// recipe lists twice counts once, as in <see cref="Match"/>: two openers of one name look the
    /// same. Also empty when <see cref="Match"/> gave up (<paramref name="marks"/>): one marked
    /// line would make the unmarked ones look safe.
    /// </summary>
    public static IReadOnlyList<FlaggedIngredientDto> Carried(
        IReadOnlyList<FlaggedIngredientDto?> marks, IReadOnlyList<FlaggedIngredientDto> flags, string? recipeId)
    {
        ArgumentNullException.ThrowIfNull(marks);
        ArgumentNullException.ThrowIfNull(flags);
        var gaveUp = flags.Any(f => f.HasLine) && marks.All(m => m is null);
        return recipeId is null || gaveUp ? [] : [.. OncePerFood(flags
            .Where(f => string.Equals(f.Via, recipeId, StringComparison.Ordinal)))
            .OrderByDescending(RecipeEvaluation.Blocks)];
    }

    /// <summary>
    /// One flag per food and own recipe, where the food first stands; of twins the strictest one
    /// speaks: blocking, then without a substitute.
    /// </summary>
    private static IEnumerable<FlaggedIngredientDto> OncePerFood(IEnumerable<FlaggedIngredientDto> carried) =>
        carried.GroupBy(f => (f.Via, NameOf(f))).Select(twins => twins
            .OrderByDescending(RecipeEvaluation.Blocks)
            .ThenByDescending(f => f.SuggestedSubstitution is null)
            .First());

    /// <summary>
    /// The flags no line shows, to be listed on their own. An ingredient listed twice has one flag
    /// per line but <see cref="Match"/> marks both with the first, so flags compare by name. A food
    /// an own recipe lists twice is named once, as at its line (<see cref="Carried"/>).
    /// </summary>
    /// <param name="marks">Per line, the flag it shows.</param>
    /// <param name="flags">The recipe's flags.</param>
    /// <param name="carried">What the homemade lines show (<see cref="Carried"/>); null = they show nothing.</param>
    public static IEnumerable<FlaggedIngredientDto> Unmarked(
        IReadOnlyList<FlaggedIngredientDto?> marks, IReadOnlyList<FlaggedIngredientDto> flags,
        IEnumerable<FlaggedIngredientDto>? carried = null)
    {
        ArgumentNullException.ThrowIfNull(marks);
        ArgumentNullException.ThrowIfNull(flags);
        // The same food in this recipe and in an own one are two reasons, so the origin counts too.
        var shown = marks.OfType<FlaggedIngredientDto>().Where(f => f.Via is null).Concat(carried ?? [])
            .Select(f => (f.Via, NameOf(f))).ToHashSet();
        var open = flags.Where(f => !shown.Contains((f.Via, NameOf(f)))).ToList();
        var once = OncePerFood(open.Where(f => f.Via is not null)).ToHashSet(ReferenceEqualityComparer.Instance);
        return open.Where(f => f.Via is null || once.Contains(f));
    }

    /// <summary>
    /// Whether two flags are about the same food. One evaluated for other people or read from a written
    /// version is another object and can carry another substitute, so only the food counts.
    /// </summary>
    public static bool SameFood(FlaggedIngredientDto a, FlaggedIngredientDto b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return a.Via == b.Via && string.Equals(a.CanonicalName ?? a.DisplayName, b.CanonicalName ?? b.DisplayName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Position of the reason for <paramref name="flag"/> in <paramref name="reasons"/>, or -1: the very
    /// flag first (a food listed twice has two), else the one for the same food (<see cref="SameFood"/>).
    /// </summary>
    public static int PositionOf(IReadOnlyList<FlaggedIngredientDto> reasons, FlaggedIngredientDto flag)
    {
        var own = Position(reasons, r => r == flag);
        return own >= 0 ? own : Position(reasons, r => SameFood(r, flag));
    }

    private static int Position(IReadOnlyList<FlaggedIngredientDto> reasons, Func<FlaggedIngredientDto, bool> found) =>
        reasons.Index().Where(r => found(r.Item)).Select(r => r.Index).FirstOrDefault(-1);

    /// <summary>The name <see cref="Match"/> compares a flag by.</summary>
    internal static string NameOf(FlaggedIngredientDto flag) => Normalize(flag.CanonicalName ?? flag.DisplayName);

    /// <summary>"Sahne (Rahm)" → "sahne".</summary>
    public static string Normalize(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var bracket = name.IndexOf('(', StringComparison.Ordinal);
        var core = bracket >= 0 ? name[..bracket] : name;
        return core.Trim().ToUpperInvariant();
    }
}
