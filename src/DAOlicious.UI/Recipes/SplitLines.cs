using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// A line whose portion the household takes out for this table (docs/features/split-portion.md).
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
    /// <summary>The picked splits per flag of a recipe already evaluated for <paramref name="people"/>.</summary>
    /// <param name="recipe">The recipe.</param>
    /// <param name="people">Who eats.</param>
    /// <param name="guests">Guests eating along.</param>
    /// <param name="weights">Portions each of <paramref name="people"/> eats, when they eat more than one meal of it; null = one meal.</param>
    /// <param name="total">Portions the amounts are for; null = one meal for everyone.</param>
    public static IReadOnlyDictionary<FlaggedIngredientDto, PickedSplit> Picked(
        RecipeDetail recipe, IReadOnlyList<PersonProfile> people, int guests = 0, IReadOnlyList<double>? weights = null, double? total = null)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(people);
        if (recipe.SplitPicks is not { Count: > 0 })
        {
            return new Dictionary<FlaggedIngredientDto, PickedSplit>();
        }

        weights ??= [.. people.Select(PortionFactors.Default.For)];
        var picked = new Dictionary<FlaggedIngredientDto, PickedSplit>(ReferenceEqualityComparer.Instance);
        foreach (var flag in recipe.Flags)
        {
            if (RecipeEvaluation.PickedSplitFor(recipe, flag, [.. people.Select(p => p.Settings)], weights, total ?? PortionFactors.Default.Sum(people, guests)) is { } split)
            {
                picked[flag] = new PickedSplit(split.Point, [.. split.Affected.Select(i => people[i])], split.Portion, split.Share);
            }
        }

        return picked;
    }

    /// <summary>
    /// The recipe without the flags whose portion is taken out, for the adapted view
    /// (<see cref="AdaptedRecipe.For"/>): the others keep the original line and steps.
    /// </summary>
    public static RecipeDetail WithoutPicked(RecipeDetail recipe, IReadOnlyList<PersonProfile> people, int guests = 0)
    {
        var picked = Picked(recipe, people, guests);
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
    public static string PortionText(Texts t, RecipeIngredientDto line, FlaggedIngredientDto flag, PickedSplit split, double factor) =>
        Portion(t, line, flag, split, factor, gets => t["Split.Portion.With", Names(split), gets, flag.DisplayName]);

    /// <summary>"Für Robin: 50 g Laktosefreie Crème fraîche.", right under the line or the sentence that already names the original.</summary>
    public static string PortionGets(Texts t, RecipeIngredientDto line, FlaggedIngredientDto flag, PickedSplit split, double factor) =>
        Portion(t, line, flag, split, factor, gets => t["Split.Portion.Gets", Names(split), gets]);

    private static string Portion(
        Texts t, RecipeIngredientDto line, FlaggedIngredientDto flag, PickedSplit split, double factor, Func<string, string> with)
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
        return with(amount + portion.ToDisplay);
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
        var how = TakeOut(t, split.Point.At, Names(split), flag.DisplayName);
        return split.Portion is null ? how : $"{how} {PortionText(t, line, flag, split, factor)}";
    }

    /// <summary>"Die Portion für Robin abnehmen, bevor Crème fraîche dazukommt.": how a portion stays without <paramref name="food"/>.</summary>
    public static string TakeOut(Texts t, SplitKind at, string names, string food)
    {
        ArgumentNullException.ThrowIfNull(t);
        return at switch
        {
            SplitKind.Dish => t["Split.Take.Dish", names, food],
            SplitKind.Serve => t["Split.Take.Serve", names, food],
            SplitKind.Pot or _ => t["Split.Take.Pot", names, food],
        };
    }

    /// <summary>
    /// Whether the split's step exists in a text of <paramref name="steps"/> steps, so the step can say
    /// when to take the portion out; otherwise its ingredient line has to.
    /// </summary>
    public static bool SaidAtStep(PickedSplit split, int steps)
    {
        ArgumentNullException.ThrowIfNull(split);
        return SaidAtStep(split.Point, steps);
    }

    /// <inheritdoc cref="SaidAtStep(PickedSplit, int)"/>
    public static bool SaidAtStep(SplitPoint point, int steps)
    {
        ArgumentNullException.ThrowIfNull(point);
        return point.Step >= 1 && point.Step <= steps;
    }

    /// <summary>
    /// Per line, the flag it shows: <see cref="IngredientMarks.Match"/>, plus the picked splits' own lines
    /// when it gave up. The shopping list buys both amounts of a split, so its line always says so.
    /// </summary>
    public static IReadOnlyList<FlaggedIngredientDto?> Marks(
        RecipeDetail recipe, IReadOnlyDictionary<FlaggedIngredientDto, PickedSplit> splits)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(splits);
        return
        [
            .. IngredientMarks.Match(recipe.Ingredients, recipe.Flags).Zip(recipe.Ingredients, (mark, line) =>
                mark ?? splits.Keys.FirstOrDefault(f => string.Equals(f.CanonicalName, line.CanonicalName, StringComparison.OrdinalIgnoreCase))),
        ];
    }

    /// <summary>The split lines whose portion is taken out before <paramref name="step"/> (1-based), in list order.</summary>
    /// <param name="lines">The recipe's lines.</param>
    /// <param name="marks">Per line, the flag it shows (<see cref="Marks"/>).</param>
    /// <param name="splits">The picked splits per flag.</param>
    /// <param name="step">The step about to be cooked.</param>
    public static IEnumerable<(RecipeIngredientDto Line, FlaggedIngredientDto Flag, PickedSplit Split)> TakenOutAt(
        IReadOnlyList<RecipeIngredientDto> lines, IReadOnlyList<FlaggedIngredientDto?> marks,
        IReadOnlyDictionary<FlaggedIngredientDto, PickedSplit> splits, int step) =>
        from marked in lines.Index()
        let flag = marks[marked.Index]
        where flag is not null && splits.ContainsKey(flag)
        let split = splits[flag]
        where split.Point.Step == step
        select (marked.Item, flag, split);

    /// <summary>The affected people's names, as the split line and its portion name them.</summary>
    public static string Names(PickedSplit split)
    {
        ArgumentNullException.ThrowIfNull(split);
        return string.Join(", ", split.Affected.Select(p => p.Name));
    }

    /// <summary>
    /// The split line as plain text for the share text (<c>RecipeShareText</c>): the others'
    /// line, then the portion on its own indented line, as the page shows them.
    /// </summary>
    public static string ShareText(Texts t, RecipeIngredientDto line, FlaggedIngredientDto flag, PickedSplit split, double factor)
    {
        ArgumentNullException.ThrowIfNull(t);
        return $"{OthersLine(line, split, factor)} ({t["Split.Line.Others", Names(split)]})\n  {PortionText(t, line, flag, split, factor)}";
    }
}
