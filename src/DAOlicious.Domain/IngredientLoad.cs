namespace DAOlicious.Domain;

/// <summary>
/// Everything that can make an ingredient (or a substitute) problematic: the intrinsic
/// load on every axis. Used for the substitute's remaining load, so the runtime can check
/// whether a substitution really solves the problem for the chosen people.
/// </summary>
public sealed record IngredientLoad(
    ToleranceClass Histamine,
    bool FreshnessDependent,
    LactoseLoad Lactose,
    FoodTraits Contains,
    FoodTraits MayContain)
{
    /// <summary>A load that is problematic for nobody.</summary>
    public static readonly IngredientLoad Harmless =
        new(ToleranceClass.WellTolerated, false, LactoseLoad.None, FoodTraits.None, FoodTraits.None);

    /// <summary>All traits, certain or product-dependent.</summary>
    public FoodTraits AnyTraits => Contains | MayContain;

    /// <summary>
    /// Worst of both loads on every axis (used when a substitute brings its own load). Freshness forgives "uncertain"
    /// only when it helps every food of it; the other classes are never forgiven, there it only says what to buy fresh.
    /// </summary>
    public IngredientLoad Combine(IngredientLoad other)
    {
        ArgumentNullException.ThrowIfNull(other);
        // ToleranceClass: lower value = worse (Avoid = 0).
        var histamine = (ToleranceClass)Math.Min((int)Histamine, (int)other.Histamine);
        var contains = Contains | other.Contains;
        return new IngredientLoad(
            histamine,
            histamine == ToleranceClass.Uncertain
                ? (Histamine != histamine || FreshnessDependent) && (other.Histamine != histamine || other.FreshnessDependent)
                : FreshnessDependent || other.FreshnessDependent,
            (LactoseLoad)Math.Max((int)Lactose, (int)other.Lactose),
            contains,
            (MayContain | other.MayContain) & ~contains);
    }
}
