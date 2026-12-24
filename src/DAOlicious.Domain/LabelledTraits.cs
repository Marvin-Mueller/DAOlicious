namespace DAOlicious.Domain;

/// <summary>
/// The traits an ingredient list has to name wherever they come from, also in a flavouring or its
/// carrier (Regulation (EU) No 1169/2011, Art. 21 with Annex II): the 14 allergens, with the cereal
/// and the nut by name. Lactose belongs to milk there. Everything else may stay unsaid.
/// </summary>
public static class LabelledTraits
{
    /// <summary>All traits a label has to name.</summary>
    public const FoodTraits All =
        FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Rye | FoodTraits.Crustaceans | FoodTraits.Egg | FoodTraits.Fish
        | FoodTraits.Peanut | FoodTraits.Soy | FoodTraits.Milk | FoodTraits.TreeNuts | TreeNutKinds.All | FoodTraits.Celery
        | FoodTraits.Mustard | FoodTraits.Sesame | FoodTraits.Sulphites | FoodTraits.Lupin | FoodTraits.Molluscs;
}
