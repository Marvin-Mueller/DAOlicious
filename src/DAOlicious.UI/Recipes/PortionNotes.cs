using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Recipes;

/// <summary>What the step says about a portion taken out (docs/features/split-portion.md).</summary>
/// <param name="Text">What to do, or what the portion already taken out gets.</param>
/// <param name="Gets">What goes into the portion instead; null when nothing does or <paramref name="Text"/> says it.</param>
public sealed record PortionNote(string Text, string? Gets);

/// <summary>
/// The portions taken out, told in cooking order for the cooking mode and the printed menu. A person's
/// portion leaves the pot once: at a later step it is already out, and the pot holds what came before,
/// so that step only says what this portion gets.
/// </summary>
public static class PortionNotes
{
    /// <summary>The notes per step (1-based), first for what somebody does not tolerate, then for tastes.</summary>
    /// <param name="t">The reader's texts.</param>
    /// <param name="recipe">The shown text.</param>
    /// <param name="marks">Per line, the flag it shows (<see cref="SplitLines.Marks"/>).</param>
    /// <param name="splits">The picked splits per flag.</param>
    /// <param name="tastes">The portions chosen for a taste.</param>
    /// <param name="factor">What the amounts are multiplied by.</param>
    public static ILookup<int, PortionNote> ByStep(
        Texts t, RecipeDetail recipe, IReadOnlyList<FlaggedIngredientDto?> marks,
        IReadOnlyDictionary<FlaggedIngredientDto, PickedSplit> splits, IReadOnlyList<TasteSplit> tastes, double factor)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(tastes);
        var apart = new Dictionary<string, Apart>(StringComparer.Ordinal);
        var notes = new List<(int Step, PortionNote Note)>();
        for (var step = 1; step <= recipe.Instructions.Count; step++)
        {
            foreach (var (line, flag, split) in SplitLines.TakenOutAt(recipe.Ingredients, marks, splits, step))
            {
                notes.Add((step, Note(t, apart, split.Point.At, split.Affected, flag.DisplayName,
                    SplitLines.PortionText(t, line, flag, split, factor),
                    split.Portion is null ? null : SplitLines.PortionGets(t, line, flag, split, factor))));
            }

            foreach (var taste in tastes.Where(s => s.Point.Step == step))
            {
                notes.Add((step, Note(t, apart, taste.Point.At, taste.Affected, taste.FoodList(t, "Common.ListOr"),
                    t["Split.Portion.Without", taste.Names, taste.FoodList(t, "Common.ListLast")], null)));
            }
        }

        return notes.ToLookup(n => n.Step, n => n.Note);
    }

    private static PortionNote Note(
        Texts t, Dictionary<string, Apart> apart, SplitKind at, IReadOnlyList<PersonProfile> affected, string food, string whenOut, string? gets)
    {
        // A portion only taken out of the pot still needs its own dish; one in its dish needs nothing more.
        var needed = at == SplitKind.Dish ? Apart.InDish : Apart.TakenOut;
        var still = affected.Where(p => apart.GetValueOrDefault(p.Id) < needed).ToList();
        // Serving apart takes nothing out before the table.
        foreach (var person in at == SplitKind.Serve ? [] : still)
        {
            apart[person.Id] = needed;
        }

        return still.Count == 0
            ? new(whenOut, null)
            : new(SplitLines.TakeOut(t, at, string.Join(", ", still.Select(p => p.Name)), food), still.Count == affected.Count ? gets : whenOut);
    }

    /// <summary>Where a person's portion is so far.</summary>
    private enum Apart
    {
        WithTheOthers = 0,
        TakenOut = 1,
        InDish = 2,
    }
}
