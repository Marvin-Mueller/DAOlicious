namespace DAOlicious.Domain;

/// <summary>
/// Foods a recipe names in its steps or title but not among its ingredients (ADR 0097): which of them
/// the ingredient lines already explain. Compared by load, not by name: "nuts" are the walnuts of the
/// list but not its nutmeg. Whoever an explained mention would concern is concerned by a line anyway.
/// </summary>
public static class MentionedFoods
{
    /// <summary>Whether <paramref name="lines"/> account for everything <paramref name="mention"/> brings.</summary>
    /// <param name="mention">The flag of the mentioned food.</param>
    /// <param name="lines">The flags of the recipe's lines.</param>
    /// <param name="kind">How much of the lines may explain it.</param>
    public static bool IsExplained(FlaggedIngredient mention, IReadOnlyList<FlaggedIngredient> lines, MentionKind kind)
    {
        ArgumentNullException.ThrowIfNull(mention);
        ArgumentNullException.ThrowIfNull(lines);
        var load = mention.Load;
        if (kind == MentionKind.Food)
        {
            return !load.AnyTraits.HasFlag(FoodTraits.Milk) && lines.Any(l => Covers(l.Load, load));
        }

        var all = lines.Aggregate(IngredientLoad.Harmless, (sum, line) => sum.Combine(line.Load));
        return Covers(all, kind == MentionKind.Kind ? load with { MayContain = FoodTraits.None } : load);
    }

    /// <summary>
    /// Whether the mention is worth a flag at all: of a food no list knows, a step says too little to call
    /// it a gap. Often it is only another word for a line.
    /// </summary>
    public static bool HasLoad(FlaggedIngredient mention)
    {
        ArgumentNullException.ThrowIfNull(mention);
        return !Covers(IngredientLoad.Harmless, mention.Load);
    }

    /// <summary>The same flag with everything it contains only possible: a title is no ingredient list.</summary>
    public static FlaggedIngredient OnlyPossible(FlaggedIngredient mention)
    {
        ArgumentNullException.ThrowIfNull(mention);
        return mention with { Contains = FoodTraits.None, MayContain = mention.Load.AnyTraits };
    }

    /// <summary>Whether <paramref name="load"/> adds nothing to <paramref name="carried"/> (a lower tolerance class is the worse one).</summary>
    private static bool Covers(IngredientLoad carried, IngredientLoad load) =>
        carried.Histamine <= load.Histamine
        && carried.Lactose >= load.Lactose
        && (load.AnyTraits & ~carried.AnyTraits) == FoodTraits.None;
}

/// <summary>How much of the ingredient list may explain a mentioned food.</summary>
public enum MentionKind
{
    /// <summary>A single food: one line alone has to carry its load, and no milk product stands for another (milk leaves the cream a problem).</summary>
    Food = 0,

    /// <summary>A part of the dish ("the ice cream" of cream and eggs): all lines together, with what it may hold.</summary>
    Part = 1,

    /// <summary>A general word or one that reads like a line ("the nuts"): all lines together, only what it surely holds.</summary>
    Kind = 2,
}
