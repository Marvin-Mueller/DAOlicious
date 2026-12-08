namespace DAOlicious.Domain;

/// <summary>
/// The only two answers a menu may give for a dish (ADR 0033, point 2). There is no "fine":
/// a menu names too little to call any dish tolerable.
/// </summary>
public enum DishAnswer
{
    /// <summary>A described, load-bearing ingredient is a problem and cannot sensibly be replaced.</summary>
    ProbablyNot = 0,

    /// <summary>Everything else: ask about the named points, or how the dish is made.</summary>
    Ask = 1,
}

/// <summary>One point to ask about: an ingredient the menu names or one the dish type probably hides.</summary>
/// <param name="Name">Name of the ingredient as the rating names it.</param>
/// <param name="Likely">Not on the menu, only probable for this kind of dish.</param>
/// <param name="Blocking">This point alone makes the dish "probably not".</param>
/// <param name="CanonicalName">
/// The flag's canonical (German) name. It stays when <paramref name="Name"/> is replaced by a
/// display name in the UI language, so matching against dish lines and food keys does not
/// depend on the shown language.
/// </param>
public sealed record DishPoint(string Name, bool Likely, bool Blocking = false, string? CanonicalName = null)
{
    /// <summary>The name to match dish lines and food keys with: the canonical name, else <see cref="Name"/>.</summary>
    public string Key => CanonicalName ?? Name;
}

/// <summary>The estimate for one dish and a party: the answer and the points behind it, described ones first.</summary>
public sealed record DishEstimateResult(DishAnswer Answer, IReadOnlyList<DishPoint> Points);

/// <summary>
/// Narrows the normal rating of a dish to the two answers of a menu (ADR 0033). The rating
/// itself is <see cref="VerdictRule"/> on the dish's flags, exactly as for a recipe; this rule
/// only decides how much a menu can say. Pure.
/// </summary>
public static class DishEstimate
{
    /// <summary>
    /// "Probably not" only when a flag the menu itself describes would make a recipe Red;
    /// a likely (hidden) ingredient never does, because the kitchen may not use it. Anything
    /// else is "ask", also when nothing is flagged.
    /// </summary>
    /// <param name="assessment">The dish rated for the party (<see cref="VerdictRule.Evaluate(IReadOnlyList{FlaggedIngredient}, IReadOnlyList{IntoleranceSettings})"/>).</param>
    /// <param name="isLikely">Whether a flag belongs to a likely (hidden) line rather than a described one.</param>
    public static DishEstimateResult For(RecipeAssessment assessment, Func<FlaggedIngredient, bool> isLikely)
    {
        ArgumentNullException.ThrowIfNull(assessment);
        ArgumentNullException.ThrowIfNull(isLikely);
        // One point per name and kind; a name is blocking when any of its flags is ("Tomaten"
        // supporting and "Tomate" defining both name tomato: the Red one must not be dropped).
        var points = assessment.Flags
            .Select(flag =>
            {
                var likely = isLikely(flag);
                return new DishPoint(flag.CanonicalName ?? flag.DisplayName, likely, Blocking: !likely && VerdictRule.ContributionOf(flag) == Verdict.Red, flag.CanonicalName);
            })
            .GroupBy(p => (Name: p.Name.ToUpperInvariant(), p.Likely))
            .Select(g => g.First() with { Blocking = g.Any(p => p.Blocking) })
            .OrderBy(p => p.Likely)
            .ThenByDescending(p => p.Blocking)
            .ToList();
        return new DishEstimateResult(points.Any(p => p.Blocking) ? DishAnswer.ProbablyNot : DishAnswer.Ask, points);
    }
}
