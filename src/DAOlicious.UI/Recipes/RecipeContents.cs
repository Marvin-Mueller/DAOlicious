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
    /// <param name="table">The people <paramref name="swaps"/> were evaluated for: a substitute can also be offered to only some of them.</param>
    /// <param name="splittable">The lines a portion can be taken out for, with a substitute of its own.</param>
    /// <param name="written">The written version as stored, when it is the text shown: it can add an ingredient the stored recipe lacks.</param>
    public static RecipeContents Of(
        RecipeDetail stored, IReadOnlyList<FlaggedIngredientDto> swaps, IReadOnlyList<IntoleranceSettings> table,
        IReadOnlyList<RecipeIngredientDto> splittable, RecipeDetail? written = null)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(swaps);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(splittable);

        var flags = stored.Flags.Concat(written?.Flags ?? []).Select(RecipeEvaluation.ToDomain).ToList();
        var contains = WithMeat(flags.Aggregate(FoodTraits.None, (all, f) => all | f.Contains));
        var brought = swaps.SelectMany(f => OfferedFor(f, table, splittable)).Select(s => RecipeEvaluation.ToDomain(s).Remaining?.AnyTraits ?? FoodTraits.None);
        var maybe = WithMeat(flags.Select(f => f.MayContain).Concat(brought).Aggregate(FoodTraits.None, (all, t) => all | t)) & ~contains;
        // A recipe without lines has nothing that could have been checked.
        var open = stored.HasLegacyFlags || written?.HasLegacyFlags == true || stored.Ingredients.Count == 0
            || flags.Exists(f => f.Gap is KnowledgeGap.Unknown or KnowledgeGap.Allergens);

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

    /// <summary>Every substitute the page names for a line: for everyone, else for part of the table, and for a portion taken out.</summary>
    private static IEnumerable<SubstitutionDto> OfferedFor(
        FlaggedIngredientDto flag, IReadOnlyList<IntoleranceSettings> table, IReadOnlyList<RecipeIngredientDto> splittable) =>
        new[]
        {
            flag.SuggestedSubstitution ?? RecipeEvaluation.PartialSubstitutionFor(flag, table)?.Substitution,
            RecipeEvaluation.SplitOfferFor(flag, splittable, table)?.Portion,
        }.OfType<SubstitutionDto>();

    /// <summary>
    /// A diet only when nothing open could break it: a maybe about milk leaves "vegetarian", a maybe
    /// about meat or animal rennet leaves neither, so the open part speaks alone.
    /// </summary>
    private static Diet? DietOf(FoodTraits contains, FoodTraits maybe) =>
        (Fits(Domain.Diet.Vegan, contains | maybe), Fits(Domain.Diet.Vegetarian, contains | maybe)) switch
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
