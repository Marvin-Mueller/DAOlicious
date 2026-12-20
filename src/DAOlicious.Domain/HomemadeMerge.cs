namespace DAOlicious.Domain;

/// <summary>
/// A household's own recipe standing in for every line of one ingredient (ADR 0073): the
/// stored flags of that recipe, the strongest role the ingredient has in the host recipe and
/// how the amounts per serving scale from the homemade recipe to the host.
/// </summary>
/// <param name="Scale">
/// Factor from grams per serving of the homemade recipe to grams per serving of the host
/// (<see cref="HomemadeMerge.ScaleOf"/>); null when the amounts do not convert.
/// </param>
public sealed record HomemadeLink(
    string CanonicalName,
    string RecipeId,
    IReadOnlyList<FlaggedIngredient> Flags,
    StructuralRole HostRole,
    decimal? Scale);

/// <summary>A flag after the merge and where it came from (<see cref="HomemadeMerge.Trace"/>).</summary>
public sealed record MergedFlag(FlaggedIngredient Flag, int? Link, int Index);

/// <summary>
/// Merges homemade links into a recipe's flags at ingest (ADR 0073, point 3). Pure: no
/// knowledge base, no scoring; the homemade recipe's flags were rated when it was stored.
/// </summary>
public static class HomemadeMerge
{
    private static readonly Dictionary<string, decimal> ToBase = new(StringComparer.OrdinalIgnoreCase)
    {
        ["g"] = 1m,
        ["kg"] = 1000m,
        ["ml"] = 1m,
        ["cl"] = 10m,
        ["dl"] = 100m,
        ["l"] = 1000m,
    };

    private static readonly HashSet<string> Mass = new(["g", "kg"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The host's flags with every line of a linked ingredient replaced by the linked recipe's
    /// flags, each marked with <see cref="FlaggedIngredient.Via"/>. Links are matched on the
    /// flag's canonical name, case-insensitively.
    /// </summary>
    public static IReadOnlyList<FlaggedIngredient> Merge(
        IReadOnlyList<FlaggedIngredient> hostFlags, IReadOnlyList<HomemadeLink> links) =>
        [.. Trace(hostFlags, links).Select(m => m.Flag)];

    /// <summary>
    /// <see cref="Merge"/> with where each flag came from: <see cref="MergedFlag.Link"/> is the
    /// index of the link that carried it (null = the host's own flag) and
    /// <see cref="MergedFlag.Index"/> its index in that list, so stored details travel along.
    /// </summary>
    public static IReadOnlyList<MergedFlag> Trace(
        IReadOnlyList<FlaggedIngredient> hostFlags, IReadOnlyList<HomemadeLink> links)
    {
        ArgumentNullException.ThrowIfNull(hostFlags);
        ArgumentNullException.ThrowIfNull(links);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var used = new List<int>();
        for (var i = 0; i < links.Count; i++)
        {
            if (names.Add(links[i].CanonicalName.Trim()))
            {
                used.Add(i);
            }
        }

        List<MergedFlag> merged =
        [
            .. hostFlags
                .Select((f, i) => new MergedFlag(f, null, i))
                .Where(m => m.Flag.CanonicalName is null || !names.Contains(m.Flag.CanonicalName.Trim())),
        ];
        foreach (var l in used)
        {
            merged.AddRange(links[l].Flags.Select((f, i) => new MergedFlag(Carry(f, links[l]), l, i)));
        }

        return merged;
    }

    /// <summary>
    /// Factor from grams per serving of the homemade recipe to the host's: the share of the
    /// homemade batch the host uses, times the homemade servings, over the host servings.
    /// Null when the host amount and the homemade yield do not convert into each other or a
    /// count is missing; the amount class then becomes unknown (ADR 0028: nothing turns small
    /// by guessing).
    /// </summary>
    /// <param name="hostAmount">Amount on the host line ("100" of "100 ml Gemüsebouillon").</param>
    /// <param name="hostUnit">Unit on the host line; "portion" counts homemade servings.</param>
    /// <param name="yieldAmount">What the homemade recipe makes in <paramref name="yieldUnit"/>; null = only servings.</param>
    public static decimal? ScaleOf(
        decimal? hostAmount,
        string? hostUnit,
        int? hostServings,
        decimal? yieldAmount,
        string? yieldUnit,
        int? homemadeServings)
    {
        if (hostAmount is not > 0 || hostServings is not > 0 || homemadeServings is not > 0)
        {
            return null;
        }

        var share = Share(hostAmount.Value, hostUnit?.Trim() ?? "", yieldAmount, yieldUnit?.Trim() ?? "", homemadeServings.Value);
        return share is null ? null : share * homemadeServings.Value / hostServings.Value;
    }

    /// <summary>
    /// All host lines of one ingredient together ("100 ml" and later "400 ml" Gemüsebouillon
    /// make 500 ml), in their shared unit or, when they differ but convert, in ml or g. Null
    /// when a line has no amount or the units do not convert; the scale is then unknown
    /// (ADR 0028: nothing turns small by guessing).
    /// </summary>
    public static (decimal Amount, string Unit)? TotalOf(IReadOnlyList<(decimal? Amount, string? Unit)> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count == 0 || lines.Any(l => l.Amount is not > 0))
        {
            return null;
        }

        var units = lines.Select(l => l.Unit?.Trim() ?? "").ToList();
        if (units.All(u => u.Equals(units[0], StringComparison.OrdinalIgnoreCase)))
        {
            return (lines.Sum(l => l.Amount!.Value), units[0]);
        }

        var mass = Mass.Contains(units[0]);
        return units.All(u => ToBase.ContainsKey(u) && Mass.Contains(u) == mass)
            ? (lines.Select((l, i) => l.Amount!.Value * ToBase[units[i]]).Sum(), mass ? "g" : "ml")
            : null;
    }

    private static decimal? Share(decimal amount, string unit, decimal? yieldAmount, string yieldUnit, int servings) =>
        unit.Equals("portion", StringComparison.OrdinalIgnoreCase) ? amount / servings : ShareOfYield(amount, unit, yieldAmount, yieldUnit);

    private static decimal? ShareOfYield(decimal amount, string unit, decimal? yieldAmount, string yieldUnit) =>
        yieldAmount is not > 0
        || !ToBase.TryGetValue(unit, out var hostFactor)
        || !ToBase.TryGetValue(yieldUnit, out var yieldFactor)
        || Mass.Contains(unit) != Mass.Contains(yieldUnit)
            ? null
            : amount * hostFactor / (yieldAmount.Value * yieldFactor);

    private static FlaggedIngredient Carry(FlaggedIngredient flag, HomemadeLink link)
    {
        var role = link.HostRole == StructuralRole.Defining && flag.Role == StructuralRole.Defining
            ? StructuralRole.Defining
            : Min(Min(flag.Role, StructuralRole.Supporting), link.HostRole);
        var grams = link.Scale is { } scale && flag.Grams is { } g ? Math.Round(g * scale, 1) : (decimal?)null;
        return flag with
        {
            Role = role,
            Grams = grams,
            Doses = Doses(flag.Doses, link.Scale),
            Via = link.RecipeId,
        };
    }

    /// <summary>
    /// A small amount stays small only when the host uses no more per serving than the
    /// homemade recipe does; a large one stays large. Without a scale nothing is decided.
    /// </summary>
    private static Dictionary<FoodTraits, DoseClass>? Doses(
        IReadOnlyDictionary<FoodTraits, DoseClass>? doses, decimal? scale)
    {
        return doses is null || scale is null
            ? null
            : doses.ToDictionary(
                d => d.Key,
                d => d.Value == DoseClass.Small && scale > 1m ? DoseClass.Unknown : d.Value);
    }

    private static StructuralRole Min(StructuralRole a, StructuralRole b) => a < b ? a : b;
}
