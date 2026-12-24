namespace DAOlicious.Domain;

/// <summary>Diet of a person. A preset that expands to avoided <see cref="FoodTraits"/>.</summary>
public enum Diet
{
    /// <summary>Eats everything.</summary>
    Omnivore = 0,

    /// <summary>No meat, but fish and seafood.</summary>
    Pescetarian = 1,

    /// <summary>No meat, fish or seafood.</summary>
    Vegetarian = 2,

    /// <summary>No animal products.</summary>
    Vegan = 3,
}

/// <summary>Pure mapping from a diet to the traits it excludes.</summary>
public static class DietRules
{
    /// <summary>Animal flesh of any kind.</summary>
    private const FoodTraits Flesh = FoodTraits.Meat | FoodTraits.Pork;

    /// <summary>Fish and seafood.</summary>
    private const FoodTraits Seafood = FoodTraits.Fish | FoodTraits.Crustaceans | FoodTraits.Molluscs;

    /// <summary>Animal products that are not flesh.</summary>
    private const FoodTraits AnimalProducts = FoodTraits.Milk | FoodTraits.Egg | FoodTraits.Honey;

    /// <summary>
    /// Traits a diet excludes. Animal rennet comes from slaughtered calves, so it counts
    /// for every meat-free diet (vegetarian societies' definition); a person can allow it.
    /// Insects are animals too, and no seafood, so a fish-eater leaves them out as well.
    /// </summary>
    public static FoodTraits Excludes(Diet diet) => diet switch
    {
        Diet.Omnivore => FoodTraits.None,
        Diet.Pescetarian => Flesh | FoodTraits.Insects | FoodTraits.AnimalRennet,
        Diet.Vegetarian => Flesh | Seafood | FoodTraits.Insects | FoodTraits.AnimalRennet,
        Diet.Vegan => Flesh | Seafood | FoodTraits.Insects | FoodTraits.AnimalRennet | AnimalProducts,
        _ => throw new ArgumentOutOfRangeException(nameof(diet), $"Unknown diet: {diet}"),
    };
}
