using DAOlicious.Domain;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Components.UI;

/// <summary>
/// Names of diets and food traits (allergens, single nuts, pork, alcohol, fructose, sorbitol, FODMAP groups, legumes, nightshades) from the person's view, and the
/// order in which they are offered (ADR 0007). The one place for these labels: settings,
/// guest sheet and the reasons under "Why?" all use it, in sentence form (<see cref="TraitWord"/>)
/// or as a standalone name (<see cref="TraitName"/>).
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
        FoodTraits.Fructans, FoodTraits.Gos, FoodTraits.Mannitol,
        FoodTraits.Legumes,
        FoodTraits.Nightshades,
    ];

    /// <summary>Traits with a published threshold per serving: "small amounts are fine" (ADR 0028).</summary>
    public static readonly FoodTraits[] Dosable = [FoodTraits.Fructose, FoodTraits.Sorbitol];

    /// <summary>
    /// The eight single tree nuts (wish 10a), behind "more" under their own hint: for people
    /// who react to some nuts only. "Nuts" in <see cref="Common"/> still covers them all.
    /// </summary>
    public static readonly FoodTraits[] SingleNuts =
    [
        FoodTraits.Almond, FoodTraits.Hazelnut, FoodTraits.Walnut, FoodTraits.Cashew,
        FoodTraits.Pistachio, FoodTraits.Pecan, FoodTraits.BrazilNut, FoodTraits.Macadamia,
    ];

    /// <summary>Every trait a person can tick, in the order of the chips.</summary>
    public static readonly FoodTraits[] Choices = [.. Common, .. More, .. SingleNuts];

    /// <summary>Every trait in display order (incl. those only reachable via a diet).</summary>
    private static readonly FoodTraits[] DisplayOrder =
        [.. Choices, FoodTraits.Meat, FoodTraits.Honey, FoodTraits.AnimalRennet];

    /// <summary>Selectable traits a person can tick individually.</summary>
    public static FoodTraits Selectable => Choices.Aggregate(FoodTraits.None, (all, t) => all | t);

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
    /// Name of a single trait in sentence form, as it reads inside a reason ("contains egg").
    /// Use <see cref="TraitName"/> for a standalone label (chips, lists).
    /// </summary>
    public static string TraitWord(this Texts t, FoodTraits trait)
    {
        ArgumentNullException.ThrowIfNull(t);
        return trait switch
        {
            FoodTraits.Gluten => t["Trait.Gluten"],
            FoodTraits.Crustaceans => t["Trait.Crustaceans"],
            FoodTraits.Egg => t["Trait.Egg"],
            FoodTraits.Fish => t["Trait.Fish"],
            FoodTraits.Peanut => t["Trait.Peanut"],
            FoodTraits.Soy => t["Trait.Soy"],
            FoodTraits.Milk => t["Trait.Milk"],
            FoodTraits.TreeNuts => t["Trait.TreeNuts"],
            FoodTraits.Almond => t["Trait.Almond"],
            FoodTraits.Hazelnut => t["Trait.Hazelnut"],
            FoodTraits.Walnut => t["Trait.Walnut"],
            FoodTraits.Cashew => t["Trait.Cashew"],
            FoodTraits.Pecan => t["Trait.Pecan"],
            FoodTraits.BrazilNut => t["Trait.BrazilNut"],
            FoodTraits.Pistachio => t["Trait.Pistachio"],
            FoodTraits.Macadamia => t["Trait.Macadamia"],
            FoodTraits.Celery => t["Trait.Celery"],
            FoodTraits.Mustard => t["Trait.Mustard"],
            FoodTraits.Sesame => t["Trait.Sesame"],
            FoodTraits.Sulphites => t["Trait.Sulphites"],
            FoodTraits.Lupin => t["Trait.Lupin"],
            FoodTraits.Molluscs => t["Trait.Molluscs"],
            FoodTraits.Meat => t["Trait.Meat"],
            FoodTraits.Pork => t["Trait.Pork"],
            FoodTraits.Honey => t["Trait.Honey"],
            FoodTraits.AnimalRennet => t["Trait.AnimalRennet"],
            FoodTraits.Alcohol => t["Trait.Alcohol"],
            FoodTraits.Fructose => t["Trait.Fructose"],
            FoodTraits.Sorbitol => t["Trait.Sorbitol"],
            FoodTraits.Fructans => t["Trait.Fructans"],
            FoodTraits.Gos => t["Trait.Gos"],
            FoodTraits.Mannitol => t["Trait.Mannitol"],
            FoodTraits.Legumes => t["Trait.Legumes"],
            FoodTraits.Nightshades => t["Trait.Nightshades"],
            FoodTraits.None => "",
            _ => trait.ToString(),
        };
    }

    /// <summary>
    /// Label of a single trait as a standalone name (chips, lists): the sentence form from
    /// <see cref="TraitWord"/> with the first letter in upper case for the reader's
    /// culture ("egg" becomes "Egg"; German nouns stay as they are).
    /// </summary>
    public static string TraitName(this Texts t, FoodTraits trait)
    {
        ArgumentNullException.ThrowIfNull(t);
        var name = t.TraitWord(trait);
        return name.Length == 0
            ? name
            : string.Concat(name[..1].ToUpper(t.Language.Culture), name.AsSpan(1));
    }

    /// <summary>Several traits as one list in display order ("Gluten, Ei").</summary>
    public static string TraitNames(this Texts t, FoodTraits traits) =>
        string.Join(", ", DisplayOrder.Where(d => traits.HasFlag(d)).Select(t.TraitName));
}
