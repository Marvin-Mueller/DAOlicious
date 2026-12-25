namespace DAOlicious.Domain;

/// <summary>Where a line goes in late enough that one person's portion can be kept without it (ADR 0076).</summary>
public enum SplitKind
{
    /// <summary>Stirred into the pot or pan: the portion is taken out before and kept warm.</summary>
    Pot = 0,

    /// <summary>Goes onto a dish that is baked next: the portion goes into its own small dish.</summary>
    Dish = 1,

    /// <summary>Added at the table or on the plate: the portion is served without it.</summary>
    Serve = 2,
}

/// <summary>
/// The split point the ingest stamped on a recipe line (ADR 0076): the 1-based step that adds the
/// line, and how the portion is kept without it.
/// </summary>
/// <param name="Step">1-based index into the recipe's steps.</param>
/// <param name="At">How the portion is kept without the line.</param>
public sealed record SplitPoint(int Step, SplitKind At);

/// <summary>
/// "Take one portion out" for a line that concerns part of the table (docs/features/split-portion.md).
/// </summary>
/// <param name="Point">Step and kind of the split.</param>
/// <param name="Affected">Positions in the audience who get the separate portion.</param>
/// <param name="Portion">
/// The substitute for the separate portion (it works for the affected people; the others do not
/// eat it), or null when the portion simply goes without the line.
/// </param>
public sealed record SplitOffer(SplitPoint Point, IReadOnlyList<int> Affected, Substitution? Portion);

/// <summary>
/// Traits whose cross-contact matters (allergies): the EU allergens, the single tree nuts, the
/// legumes, wheat, rye, buckwheat and pine nuts, the same set a product label can name under "may contain" (ADR 0032 item 6), and the latex
/// cross-reactions, and lipid transfer proteins, which no label names but which can be severe. One pot,
/// one spoon and one board are never safe for them, so they never split (ADR 0076 item 3).
/// </summary>
public static class AllergyTraits
{
    /// <summary>All allergy traits as one mask.</summary>
    public const FoodTraits All =
        FoodTraits.Gluten | FoodTraits.Milk | FoodTraits.Egg | FoodTraits.TreeNuts | FoodTraits.Peanut | FoodTraits.Soy
        | FoodTraits.Fish | FoodTraits.Crustaceans | FoodTraits.Molluscs | FoodTraits.Sesame | FoodTraits.Celery
        | FoodTraits.Mustard | FoodTraits.Lupin | FoodTraits.Sulphites
        | FoodTraits.Almond | FoodTraits.Hazelnut | FoodTraits.Walnut | FoodTraits.Cashew | FoodTraits.Pistachio
        | FoodTraits.Pecan | FoodTraits.BrazilNut | FoodTraits.Macadamia | FoodTraits.Legumes | LegumeKinds.All
        | FoodTraits.Wheat | FoodTraits.Rye | FoodTraits.Buckwheat | FoodTraits.PineNuts
        | FoodTraits.LatexFruits | FoodTraits.LtpFoods;

    /// <summary>
    /// Whether the flag concerns this person through an allergy: a trait of the line's load the
    /// person avoids by their own choice (not by their diet) that is an allergy trait. A family
    /// covers its members, so avoiding "nuts" covers a hazelnut line.
    /// </summary>
    public static bool Concern(FlaggedIngredient flag, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(settings);
        var own = TraitFamilies.Expand(settings.Avoid) & All;
        return own != FoodTraits.None
            && (TraitFamilies.CouldBe(VerdictRule.LoadFor(flag, settings).AnyTraits) & own) != FoodTraits.None;
    }
}

/// <summary>
/// When "take one portion out" is offered for a flagged line (ADR 0076 item 3). Pure and
/// deterministic like <see cref="VerdictRule"/>; it never changes the verdict, it only offers a
/// second way next to the substitute.
/// </summary>
public static class SplitRule
{
    /// <summary>
    /// The split for a flagged line, or null when there is none: the line carries no split point,
    /// it is load-bearing (<see cref="StructuralRole.Defining"/>), it concerns nobody or everyone
    /// at the table, or it concerns an affected person through an allergy (cross-contact).
    /// The portion gets the first candidate that works for the affected people only
    /// (<see cref="VerdictRule.ChooseSubstitution"/> over them), else it goes without the line.
    /// </summary>
    /// <param name="flag">The flagged line.</param>
    /// <param name="point">The split point the ingest stamped on the line, or null.</param>
    /// <param name="audience">The people at the table.</param>
    public static SplitOffer? Offer(FlaggedIngredient flag, SplitPoint? point, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(audience);
        if (point is null || point.Step < 1 || flag.Role == StructuralRole.Defining || audience.Count < 2)
        {
            return null;
        }

        List<int> affected = [.. Enumerable.Range(0, audience.Count).Where(i => VerdictRule.IsProblematic(flag, audience[i]))];
        if (affected.Count == 0 || affected.Count == audience.Count
            || affected.Any(i => AllergyTraits.Concern(flag, audience[i])))
        {
            return null;
        }

        var portion = VerdictRule.ChooseSubstitution(flag, [.. affected.Select(i => audience[i])]);
        return new SplitOffer(point, affected, portion);
    }
}
