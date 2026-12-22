using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// A line whose portion the household takes out for this table (docs/plans/split-portion.md stage 2b).
/// </summary>
/// <param name="Point">Step and kind of the split.</param>
/// <param name="Affected">The people who get the separate portion.</param>
/// <param name="Portion">The substitute in their portion, or null when it goes without the line.</param>
/// <param name="Share">The affected people's share of the dish by portion weights, guests counted
/// with the others (0 to 1).</param>
public sealed record PickedSplit(SplitPoint Point, IReadOnlyList<PersonProfile> Affected, SubstitutionDto? Portion, double Share);

/// <summary>
/// The split picks of a recipe (<see cref="RecipeDetail.SplitPicks"/>) applied to "Today for": the
/// recipe page shows such a line as the original for the others plus the portion, so the adapted
/// view neither replaces nor leaves it out. Same rule as the shopping list
/// (<see cref="RecipeEvaluation.PickedSplitFor"/>); runtime only compares stored facts.
/// </summary>
public static class SplitLines
{
    /// <summary>The picked splits per flag of a recipe already evaluated for <paramref name="audience"/>.</summary>
    /// <param name="recipe">The recipe.</param>
    /// <param name="audience">Who eats.</param>
    /// <param name="weights">Portions each of <paramref name="audience"/> eats, when they eat more than one meal of it; null = one meal.</param>
    /// <param name="total">Portions the amounts are for; null = the audience's own.</param>
    public static IReadOnlyDictionary<FlaggedIngredientDto, PickedSplit> Picked(
        RecipeDetail recipe, ActiveAudience audience, IReadOnlyList<double>? weights = null, double? total = null)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(audience);
        if (recipe.SplitPicks is not { Count: > 0 })
        {
            return new Dictionary<FlaggedIngredientDto, PickedSplit>();
        }

        weights ??= [.. audience.People.Select(PortionFactors.Default.For)];
        var picked = new Dictionary<FlaggedIngredientDto, PickedSplit>(ReferenceEqualityComparer.Instance);
        foreach (var flag in recipe.Flags)
        {
            if (RecipeEvaluation.PickedSplitFor(recipe, flag, audience.Settings, weights, total ?? audience.Portions) is { } split)
            {
                picked[flag] = new PickedSplit(split.Point, [.. split.Affected.Select(i => audience.People[i])], split.Portion, split.Share);
            }
        }

        return picked;
    }

    /// <summary>
    /// The recipe without the flags whose portion is taken out, for the adapted view
    /// (<see cref="AdaptedRecipe.For"/>): the others keep the original line and steps.
    /// </summary>
    public static RecipeDetail WithoutPicked(RecipeDetail recipe, ActiveAudience audience)
    {
        var picked = Picked(recipe, audience);
        return picked.Count == 0 ? recipe : recipe with { Flags = [.. recipe.Flags.Where(f => !picked.ContainsKey(f))] };
    }

    /// <summary>The others' share of the line: the recipe's own wording with the amount scaled down.</summary>
    public static string OthersLine(RecipeIngredientDto line, PickedSplit split, double factor)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(split);
        return Portions.ScaleLine(line.RawText, line.Amount, line.Unit, factor * (1 - split.Share));
    }

    /// <summary>"Für Robin: 50 g Laktosefreie Crème fraîche statt Crème fraîche." or "Für Robin: ohne Crème fraîche."</summary>
    public static string PortionText(Texts t, RecipeIngredientDto line, FlaggedIngredientDto flag, PickedSplit split, double factor)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(split);
        if (split.Portion is not { } portion)
        {
            return t["Split.Portion.Without", Names(split), flag.DisplayName];
        }

        var measure = portion.MeasureFor(line.Unit, line.Amount);
        var amount = line.Amount is > 0
            ? $"{Portions.FormatAmount(line.Amount.Value * factor * split.Share * measure.Ratio, measure.Unit)} {(measure.Unit is { Length: > 0 } unit ? unit + " " : "")}"
            : "";
        return t["Split.Portion.With", Names(split), amount + portion.ToDisplay, flag.DisplayName];
    }

    /// <summary>
    /// What to do so the portion stays without the line, and what goes into it instead: "Die Portion
    /// für Robin abnehmen, bevor Crème fraîche dazukommt. Für Robin: 50 g ...". Names no step, so it
    /// can stand at the step or at the line.
    /// </summary>
    public static string TakeOutText(Texts t, RecipeIngredientDto line, FlaggedIngredientDto flag, PickedSplit split, double factor)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(split);
        var how = split.Point.At switch
        {
            SplitKind.Dish => t["Split.Take.Dish", Names(split), flag.DisplayName],
            SplitKind.Serve => t["Split.Take.Serve", Names(split), flag.DisplayName],
            SplitKind.Pot or _ => t["Split.Take.Pot", Names(split), flag.DisplayName],
        };
        return split.Portion is null ? how : $"{how} {PortionText(t, line, flag, split, factor)}";
    }

    /// <summary>The affected people's names, as the split line and its portion name them.</summary>
    public static string Names(PickedSplit split)
    {
        ArgumentNullException.ThrowIfNull(split);
        return string.Join(", ", split.Affected.Select(p => p.Name));
    }

    /// <summary>
    /// The split line as plain text for the share text (<see cref="RecipeShareText"/>): the others'
    /// line, then the portion on its own indented line, as the page shows them.
    /// </summary>
    public static string ShareText(Texts t, RecipeIngredientDto line, FlaggedIngredientDto flag, PickedSplit split, double factor)
    {
        ArgumentNullException.ThrowIfNull(t);
        return $"{OthersLine(line, split, factor)} ({t["Split.Line.Others", Names(split)]})\n  {PortionText(t, line, flag, split, factor)}";
    }
}
