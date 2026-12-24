namespace DAOlicious.Domain;

/// <summary>
/// The pollen food syndrome traits (ADR 0071, docs/features/pollen-food-fit.md): birch, grass, mugwort
/// and ragweed under the parent <see cref="FoodTraits.PollenFoods"/> ("pollen allergy, kind not known").
/// Pure; the parent is a choice of the person only, foods carry the kinds.
/// </summary>
public static class PollenKinds
{
    /// <summary>The four kinds.</summary>
    public const FoodTraits Kinds =
        FoodTraits.BirchPollenFoods | FoodTraits.GrassPollenFoods | FoodTraits.MugwortPollenFoods
        | FoodTraits.RagweedPollenFoods;

    /// <summary>The parent and its kinds.</summary>
    public const FoodTraits All = FoodTraits.PollenFoods | Kinds;

    /// <summary>"Pollen allergy, kind not known" avoids every kind.</summary>
    public static FoodTraits WithKinds(FoodTraits traits) =>
        traits.HasFlag(FoodTraits.PollenFoods) ? traits | Kinds : traits;

    /// <summary>
    /// The pollen kinds that follow from foods with an allergen trait of their own, so the data
    /// says it once for every entry that carries it (celery salt, stock cubes, hazelnut flour):
    /// celery cross-reacts with birch and mugwort pollen, hazelnut with birch pollen, peanut with
    /// grass pollen. Certain stays certain; "may be hazelnut" ("Nüsse") becomes "may
    /// cross-react". Every source of the plan lists them; other foods are entries in traits.json.
    /// </summary>
    public static (FoodTraits Contains, FoodTraits MayContain) Normalize(FoodTraits contains, FoodTraits mayContain)
    {
        var fromContains = Implied(contains);
        var fromMay = Implied(mayContain) & ~(contains | fromContains);
        return (contains | fromContains, mayContain | fromMay);
    }

    /// <summary><see cref="Normalize(FoodTraits, FoodTraits)"/> for a pair from another normalisation step.</summary>
    public static (FoodTraits Contains, FoodTraits MayContain) Normalize((FoodTraits Contains, FoodTraits MayContain) traits) =>
        Normalize(traits.Contains, traits.MayContain);

    private static FoodTraits Implied(FoodTraits traits) =>
        (traits.HasFlag(FoodTraits.Celery) ? FoodTraits.BirchPollenFoods | FoodTraits.MugwortPollenFoods : FoodTraits.None)
        | (traits.HasFlag(FoodTraits.Hazelnut) ? FoodTraits.BirchPollenFoods : FoodTraits.None)
        | (traits.HasFlag(FoodTraits.Peanut) ? FoodTraits.GrassPollenFoods : FoodTraits.None);
}
