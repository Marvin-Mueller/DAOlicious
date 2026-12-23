using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// What a recipe contains, whoever eats along: the EU allergens and the strictest diet it fits.
/// Reads only the flags the ingest stored. Whatever is open (a product-dependent trait, a trait
/// a substitute would bring, a line nobody checked) stays visible as open.
/// </summary>
/// <param name="Allergens">EU allergens some line certainly has.</param>
/// <param name="MaybeAllergens">EU allergens that depend on the product, or that a suggested substitute brings.</param>
/// <param name="Diet">Vegan or vegetarian; null when a line rules both out or the data can't tell.</param>
/// <param name="NotVegetarian">What rules out a vegetarian diet for certain.</param>
/// <param name="MaybeNotVegetarian">What could rule it out, depending on the product.</param>
/// <param name="Unchecked">At least one line's allergens were never checked, so nothing can be ruled out.</param>
public sealed record RecipeContents(
    FoodTraits Allergens,
    FoodTraits MaybeAllergens,
    Diet? Diet,
    FoodTraits NotVegetarian,
    FoodTraits MaybeNotVegetarian,
    bool Unchecked)
{
    /// <summary>The 14 EU allergens in the order of the picker.</summary>
    private static readonly IReadOnlyList<FoodTraits> EuAllergens = TraitText.Groups[0].Traits;

    private static readonly FoodTraits[] NoVegetarianFood =
    [
        FoodTraits.Meat, FoodTraits.Fish, FoodTraits.Crustaceans, FoodTraits.Molluscs, FoodTraits.Insects, FoodTraits.AnimalRennet,
    ];

    /// <summary>The contents of a stored recipe.</summary>
    /// <param name="stored">The recipe as stored: once evaluated for people, it has lost the flags that concern none of them.</param>
    /// <param name="swaps">The flags evaluated for the party: their substitutes can bring an allergen the original lacks.</param>
    public static RecipeContents Of(RecipeDetail stored, IReadOnlyList<FlaggedIngredientDto> swaps)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(swaps);

        var flags = stored.Flags.Select(RecipeEvaluation.ToDomain).ToList();
        var contains = WithMeat(flags.Aggregate(FoodTraits.None, (all, f) => all | f.Contains));
        var brought = swaps.Select(f => RecipeEvaluation.ToDomain(f).SuggestedSubstitution?.Remaining?.AnyTraits ?? FoodTraits.None);
        var maybe = WithMeat(flags.Select(f => f.MayContain).Concat(brought).Aggregate(FoodTraits.None, (all, t) => all | t)) & ~contains;
        var open = stored.HasLegacyFlags || flags.Exists(f => f.Gap is KnowledgeGap.Unknown or KnowledgeGap.Allergens);

        return new(
            Only(EuAllergens, contains),
            Only(EuAllergens, maybe),
            open ? null : DietOf(contains, maybe),
            Only(NoVegetarianFood, contains),
            Only(NoVegetarianFood, maybe),
            open);
    }

    /// <summary>The single EU allergens of a set, in the order of the picker.</summary>
    public static IEnumerable<FoodTraits> AllergensIn(FoodTraits traits) => EuAllergens.Where(t => traits.HasFlag(t));

    /// <summary>The single foods of a set a vegetarian does not eat.</summary>
    public static IEnumerable<FoodTraits> NoVegetarianFoodIn(FoodTraits traits) => NoVegetarianFood.Where(t => traits.HasFlag(t));

    /// <summary>Vegan only when nothing is open: "vegetarian" is the safe word for a maybe about milk or egg.</summary>
    private static Diet? DietOf(FoodTraits contains, FoodTraits maybe) =>
        (Fits(Domain.Diet.Vegan, contains | maybe), Fits(Domain.Diet.Vegetarian, contains)) switch
        {
            (true, _) => Domain.Diet.Vegan,
            (_, true) => Domain.Diet.Vegetarian,
            _ => null,
        };

    private static bool Fits(Diet diet, FoodTraits traits) => (traits & DietRules.Excludes(diet)) == FoodTraits.None;

    private static FoodTraits WithMeat(FoodTraits traits) =>
        traits.HasFlag(FoodTraits.Pork) ? traits | FoodTraits.Meat : traits;

    private static FoodTraits Only(IReadOnlyList<FoodTraits> kinds, FoodTraits traits) =>
        kinds.Where(t => traits.HasFlag(t)).Aggregate(FoodTraits.None, (all, t) => all | t);
}
