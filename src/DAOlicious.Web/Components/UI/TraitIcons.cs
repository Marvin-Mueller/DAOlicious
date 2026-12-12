using DAOlicious.Domain;

namespace DAOlicious.Web.Components.UI;

/// <summary>
/// Small line icons on the chips of the person page and the guest sheet (wish 49l stage 3,
/// docs/plans/settings-as-sheets.md): the common allergens and the diets, so the chips scan at a
/// glance. Rarer traits have none and show their name only; the icons live in <c>Icon.razor</c>.
/// </summary>
public static class TraitIcons
{
    private static readonly Dictionary<FoodTraits, string> ByTrait = new()
    {
        [FoodTraits.Gluten] = "wheat",
        [FoodTraits.Milk] = "milk",
        [FoodTraits.Egg] = "egg",
        [FoodTraits.TreeNuts] = "nut",
        [FoodTraits.Peanut] = "peanut",
        [FoodTraits.Soy] = "bean",
        [FoodTraits.Fish] = "fish",
    };

    /// <summary>Icon name for a trait chip, or null for a name-only chip.</summary>
    public static string? For(FoodTraits trait) => ByTrait.GetValueOrDefault(trait);

    /// <summary>Icon name for a diet chip and the diet row.</summary>
    public static string For(Diet diet) => diet switch
    {
        Diet.Pescetarian => "fish",
        Diet.Vegetarian => "leaf",
        Diet.Vegan => "sprout",
        Diet.Omnivore => "utensils",
        _ => "utensils",
    };
}

/// <summary>Which half of <see cref="TraitFields"/> to render.</summary>
public enum TraitPart
{
    /// <summary>Allergies and diet (the guest sheet).</summary>
    All = 0,

    /// <summary>The allergy picker with its extras and <c>AfterAllergies</c>.</summary>
    Allergies = 1,

    /// <summary>The diet chips with <c>DietExtra</c>.</summary>
    Diet = 2,
}
