using DAOlicious.Domain;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Components.UI;

/// <summary>
/// Names of diets and food traits (allergens, pork, alcohol, fructose, sorbitol) from the person's view, and the
/// order in which they are offered (ADR 0007). The one place for these labels: settings,
/// guest sheet and "why?" view all use it.
/// </summary>
public static class TraitText
{
    /// <summary>Diets in the order of the segmented control.</summary>
    public static readonly Diet[] Diets = [Diet.Omnivore, Diet.Pescetarian, Diet.Vegetarian, Diet.Vegan];

    /// <summary>The most frequent allergies and intolerances, offered first.</summary>
    public static readonly FoodTraits[] Common =
        [
            FoodTraits.Gluten, FoodTraits.Milk, FoodTraits.Egg, FoodTraits.TreeNuts, FoodTraits.Peanut, FoodTraits.Soy,
            FoodTraits.Fructose, FoodTraits.Sorbitol,
        ];

    /// <summary>The remaining EU allergens and further avoidable traits, behind "more".</summary>
    public static readonly FoodTraits[] More =
    [
        FoodTraits.Fish, FoodTraits.Crustaceans, FoodTraits.Molluscs, FoodTraits.Sesame, FoodTraits.Celery,
        FoodTraits.Mustard, FoodTraits.Lupin, FoodTraits.Sulphites, FoodTraits.Pork, FoodTraits.Alcohol,
    ];

    /// <summary>Every trait in display order (incl. those only reachable via a diet).</summary>
    private static readonly FoodTraits[] DisplayOrder =
        [.. Common, .. More, FoodTraits.Meat, FoodTraits.Honey, FoodTraits.AnimalRennet];

    /// <summary>Selectable traits a person can tick individually.</summary>
    public static FoodTraits Selectable => Common.Concat(More).Aggregate(FoodTraits.None, (all, t) => all | t);

    /// <summary>Label of a diet.</summary>
    public static string DietName(this Texts t, Diet diet)
    {
        ArgumentNullException.ThrowIfNull(t);
        return diet switch
        {
            Diet.Pescetarian => t["Diet.Pescetarian"],
            Diet.Vegetarian => t["Diet.Vegetarian"],
            Diet.Vegan => t["Diet.Vegan"],
            Diet.Omnivore => t["Diet.Omnivore"],
            _ => t["Diet.Omnivore"],
        };
    }

    /// <summary>
    /// Label of a single trait as a standalone name (chips, lists): the sentence form from
    /// <see cref="FlagText.Trait"/> with the first letter in upper case for the reader's
    /// culture ("egg" becomes "Egg"; German nouns stay as they are).
    /// </summary>
    public static string TraitName(this Texts t, FoodTraits trait)
    {
        ArgumentNullException.ThrowIfNull(t);
        var name = t.Trait(trait);
        return name.Length == 0
            ? name
            : string.Concat(name[..1].ToUpper(t.Language.Culture), name.AsSpan(1));
    }

    /// <summary>Several traits as one list in display order ("Gluten, Ei").</summary>
    public static string TraitNames(this Texts t, FoodTraits traits) =>
        string.Join(", ", DisplayOrder.Where(d => traits.HasFlag(d)).Select(t.TraitName));
}
