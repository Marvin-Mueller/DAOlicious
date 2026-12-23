using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>What a swap leaves of the pollen foods in a line that names more than one food.</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// Another food takes every pollen kind away with the one it replaces
    /// (<see cref="SubstitutionFixes.RemovedTraits"/>), but only that one: sunflower seeds for the nuts of
    /// "Sellerie in Haselnüssen" or "Äpfel mit Haselnüssen" leave the celery or the apples on the plate.
    /// </summary>
    private Substitution KeepingOtherPollen(Substitution swap, List<LineFood> foods, Func<string, bool> isItsFood) =>
        foods.Count > 1 && swap.Fixes is { } fixes
            ? swap with
            {
                Fixes = fixes with
                {
                    KeptPollen = foods
                        .Where(f => !isItsFood(f.Name) && !FoodInMedium.IsCutOfTheFood(f.Name))
                        .Select(f => SingleProfile(f.Name, f.Text)?.ToLoad())
                        .OfType<IngredientLoad>()
                        .Aggregate(fixes.KeptPollen, (kept, load) => kept | (load.AnyTraits & PollenKinds.All)),
                },
            }
            : swap;
}
