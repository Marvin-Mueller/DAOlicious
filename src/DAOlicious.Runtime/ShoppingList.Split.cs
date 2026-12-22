using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>"Take one portion out" on the shopping list (docs/plans/split-portion.md stage 2b).</summary>
public static partial class ShoppingList
{
    /// <summary>
    /// "Take one portion out" picked for the line (docs/plans/split-portion.md stage 2b): the original
    /// is bought for the others' share, the substitute for the affected people's share, both by
    /// portion weights out of the <paramref name="scaledTo"/> portions the amount is for (guests and freezer
    /// portions get the original); a portion without the line buys only the others' share. Null when
    /// the line is not split for this audience.
    /// </summary>
    private static List<ShoppingEntry>? Split(
        RecipeDetail recipe, ShoppingEntry entry, FlaggedIngredientDto dto, IReadOnlyList<ShoppingPerson> audience,
        Func<string> newId, RecipeIngredientDto line, double factor, int? scaledTo)
    {
        if (RecipeEvaluation.PickedSplitFor(
                recipe, dto, [.. audience.Select(p => p.Settings)], [.. audience.Select(p => p.Portion)], scaledTo ?? 0) is not { } split)
        {
            return null;
        }

        var affected = split.Affected.Select(i => audience[i].Name).ToList();

        // The cooked form of the same food is bought as the food itself; the portion's cooking is in the recipe.
        if (split.Portion is { Cooks: true })
        {
            return [entry with { ForPeople = affected }];
        }

        var unit = Clean(line.Unit);
        List<ShoppingEntry> bought = [entry with { Amount = DAOlicious.Data.Portions.Scale(line.Amount, unit, factor * (1 - split.Share)) }];
        if (split.Portion is { } portion && !string.IsNullOrWhiteSpace(portion.ToDisplay))
        {
            var measure = portion.MeasureFor(unit, line.Amount);
            var extra = entry with { Id = newId(), Amount = DAOlicious.Data.Portions.Scale(line.Amount, measure.Unit, factor * split.Share * measure.Ratio), Unit = measure.Unit };
            bought.Add(Swapped(extra, dto, portion, affected));
        }

        return bought;
    }
}
