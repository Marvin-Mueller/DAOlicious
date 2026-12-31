namespace DAOlicious.Domain;

/// <summary>
/// Foods a recipe names in its steps or title but not among its ingredients (ADR 0097): which of them
/// the ingredient lines already explain. A line may be replaced or left out, and then says nothing about
/// another food with the same trait: gluten-free flour leaves the spaghetti of the step a problem. So a
/// food is only explained by itself, and a load alone decides where a word means the lines themselves.
/// </summary>
public static class MentionedFoods
{
    /// <summary>Whether <paramref name="lines"/> account for everything <paramref name="mention"/> brings.</summary>
    /// <param name="mention">The flag of the mentioned food.</param>
    /// <param name="lines">
    /// The flags of the recipe's lines. With a household's homemade recipes in place, but as bought for a
    /// <see cref="MentionKind.Kind"/>: that is the line itself, so what stands in for the line does for it too.
    /// </param>
    /// <param name="kind">How much of the lines may explain it.</param>
    /// <param name="among">Canonical names of the only lines a <see cref="MentionKind.Kind"/> can mean; null = all.</param>
    public static bool IsExplained(
        FlaggedIngredient mention, IReadOnlyList<FlaggedIngredient> lines, MentionKind kind, IReadOnlyCollection<string>? among = null)
    {
        ArgumentNullException.ThrowIfNull(mention);
        ArgumentNullException.ThrowIfNull(lines);
        return kind switch
        {
            MentionKind.Food => lines.Any(l => l.Via is null && IsSameFood(l, mention) && Covers([l], mention)),
            MentionKind.Kind => Covers(
                among is null ? lines : [.. lines.Where(l => among.Contains(l.CanonicalName ?? ""))],
                // It names the lines themselves, so their amount and their cooking hold for it too.
                mention with { MayContain = FoodTraits.None }, asUsed: false),
            MentionKind.Part or _ => Covers(lines, mention),
        };
    }

    /// <summary>Whether <paramref name="first"/> warns everybody whom <paramref name="second"/>, another wording for the same food, would.</summary>
    public static bool SaysAsMuch(FlaggedIngredient first, FlaggedIngredient second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return Covers([first], second);
    }

    /// <summary>Spellings of one food share the name the knowledge base shows.</summary>
    public static bool IsSameFood(FlaggedIngredient first, FlaggedIngredient second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return string.Equals(first.DisplayName, second.DisplayName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Whether the mention is worth a flag at all: of a food no list knows, a step says too little to call
    /// it a gap. Often it is only another word for a line.
    /// </summary>
    public static bool HasLoad(FlaggedIngredient mention)
    {
        ArgumentNullException.ThrowIfNull(mention);
        return !Covers([], mention);
    }

    /// <summary>The same flag with everything it contains only possible: a title is no ingredient list.</summary>
    public static FlaggedIngredient OnlyPossible(FlaggedIngredient mention)
    {
        ArgumentNullException.ThrowIfNull(mention);
        return mention with { Contains = FoodTraits.None, MayContain = mention.Load.AnyTraits };
    }

    /// <summary>
    /// Whether everybody the mention concerns is concerned by one of the lines. With <paramref name="asUsed"/> a line
    /// that brings a trait in a small amount only, or cooked, does not stand for more of it or for the raw food.
    /// </summary>
    private static bool Covers(IReadOnlyList<FlaggedIngredient> lines, FlaggedIngredient mention, bool asUsed = true)
    {
        var load = mention.Load;
        var traits = lines.Aggregate(FoodTraits.None, (all, line) => all | (line.Load.AnyTraits & ~(asUsed ? Weaker(line, mention) : FoodTraits.None)));
        return (load.Histamine == ToleranceClass.WellTolerated || lines.Any(l => IsAsBad(l, mention)))
            && (load.Lactose == LactoseLoad.None || lines.Any(l => l.Lactose >= load.Lactose))
            && (load.AnyTraits & ~traits) == FoodTraits.None;
    }

    private static FoodTraits Weaker(FlaggedIngredient line, FlaggedIngredient mention) =>
        (line.SmallDose & ~mention.SmallDose) | (line.CookedAway & ~mention.CookedAway);

    /// <summary>A lower class is the worse one; freshness forgives only "uncertain".</summary>
    private static bool IsAsBad(FlaggedIngredient line, FlaggedIngredient mention) =>
        line.HistamineClass < mention.HistamineClass
        || (line.HistamineClass == mention.HistamineClass
            && (line.HistamineClass != ToleranceClass.Uncertain || mention.FreshnessDependent || !line.FreshnessDependent));
}

/// <summary>How much of the ingredient list may explain a mentioned food.</summary>
public enum MentionKind
{
    /// <summary>A single food: only a line with the same food, however alike the loads of others are.</summary>
    Food = 0,

    /// <summary>A part of the dish ("the ice cream" of cream and eggs): all lines together, with what it may hold.</summary>
    Part = 1,

    /// <summary>The dish itself, a general word or one that reads like a line ("the nuts"): the lines it means, only what it surely holds.</summary>
    Kind = 2,
}
