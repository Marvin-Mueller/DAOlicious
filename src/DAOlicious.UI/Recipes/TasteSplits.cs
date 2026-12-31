using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Recipes;

/// <summary>Everything part of the table does not like (or finds too hot) and that goes in late enough to keep their portion without it.</summary>
/// <param name="Originals">Canonical names of the lines.</param>
/// <param name="Foods">What the lines are called in the recipe.</param>
/// <param name="Point">Step and kind of the split: before the first of the lines goes in.</param>
/// <param name="Affected">The people whose portion is taken out.</param>
/// <param name="Picked">
/// The household does it for this recipe (<see cref="RecipeDetail.TastePicks"/>). Kept for the person, not the
/// lines: these change with a new dislike or with who else eats, the portion stays.
/// </param>
public sealed record TasteSplit(
    IReadOnlyList<string> Originals, IReadOnlyList<string> Foods, SplitPoint Point, IReadOnlyList<PersonProfile> Affected, bool Picked)
{
    /// <summary>The affected people's names, as the texts name them.</summary>
    public string Names => string.Join(", ", Affected.Select(p => p.Name));

    /// <summary>"Die Portion für Lena abnehmen, bevor Chili oder Sambal dazukommt."</summary>
    public string TakeOutText(Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return SplitLines.TakeOut(t, Point.At, Names, AnyFood(t));
    }

    /// <summary>"Sambal oder Chili": any of the foods.</summary>
    internal string AnyFood(Texts t) =>
        Foods.Count == 1 ? Foods[0] : t["Common.ListOr", string.Join(", ", Foods.SkipLast(1)), Foods[^1]];

    /// <summary>"Sambal und Chili": all of the foods.</summary>
    internal string AllFoods(Texts t) =>
        Foods.Count == 1 ? Foods[0] : t["Common.ListLast", string.Join(", ", Foods.SkipLast(1)), Foods[^1]];
}

/// <summary>
/// "Take one portion out" for tastes (docs/features/split-portion.md): dislikes and "likes it mild".
/// Only for lines nobody at the table has a problem with: those have their own split or substitute.
/// Changes no amount and no verdict; runtime only compares stored facts.
/// </summary>
public static class TasteSplits
{
    /// <summary>
    /// The splits a recipe already evaluated for <paramref name="people"/> allows, the earliest first. One per
    /// person, or per group that minds the same lines: a portion is taken out once, before the first of them.
    /// </summary>
    public static IReadOnlyList<TasteSplit> For(RecipeDetail recipe, IReadOnlyList<PersonProfile> people)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(people);
        var lines = recipe.Ingredients;
        if (people.Count < 2 || !lines.Any(l => l.Split is not null))
        {
            return [];
        }

        var marks = IngredientMarks.Match(lines, recipe.Flags);
        if (IngredientMarks.Unmarked(marks, recipe.Flags).Any(f => f.NamedIn is null))
        {
            // A problem that finds no line could be any of these lines. One only the steps or the title name is none.
            return [];
        }

        // By name: a second line of the same food that goes in early would still reach the portion.
        var late = lines.Index()
            .GroupBy(l => l.Item.CanonicalName, StringComparer.OrdinalIgnoreCase)
            .Where(same => same.All(l => IsLate(l.Item, marks[l.Index])))
            .SelectMany(same => same.Select(l => l.Index))
            .ToHashSet();
        var minded = people.Select(p => Concerns(p, recipe).Where(late.IsSupersetOf).SelectMany(c => c).ToHashSet()).ToList();
        return
        [
            .. people.Index()
                .Where(p => minded[p.Index].Any(line => !minded.TrueForAll(m => m.Contains(line))))
                .GroupBy(p => KeyOf(minded[p.Index].Select(i => lines[i].CanonicalName)), p => p, StringComparer.OrdinalIgnoreCase)
                .Select(who => Split(recipe, [.. minded[who.First().Index].Order().Select(i => lines[i])], [.. who.Select(p => p.Item)]))
                .OrderBy(s => s.Point.Step),
        ];
    }

    /// <summary>The splits of <see cref="For"/> the household chose for this recipe.</summary>
    public static IReadOnlyList<TasteSplit> Picked(RecipeDetail recipe, IReadOnlyList<PersonProfile> people) =>
        [.. For(recipe, people).Where(s => s.Picked)];

    private static string KeyOf(IEnumerable<string> originals) =>
        string.Join('|', originals.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase));

    private static TasteSplit Split(RecipeDetail recipe, List<RecipeIngredientDto> lines, List<PersonProfile> affected) => new(
        [.. lines.Select(l => l.CanonicalName).Distinct(StringComparer.OrdinalIgnoreCase)],
        [.. lines.Select(ShoppingList.NameOf).Distinct(StringComparer.OrdinalIgnoreCase)],
        lines.Select(l => l.Split!).OrderBy(p => p.Step).ThenBy(Rank).First(),
        affected,
        // One portion for all of them, so whoever joins is in it.
        recipe.TastePicks is { } picks && affected.Exists(p => picks.Contains(p.Id, StringComparer.Ordinal)));

    /// <summary>Within one step the way that suits all lines: an own dish also stays without what is stirred in, serving apart does not.</summary>
    private static int Rank(SplitPoint point) => point.At switch
    {
        SplitKind.Dish => 0,
        SplitKind.Pot => 1,
        SplitKind.Serve or _ => 2,
    };

    private static bool IsLate(RecipeIngredientDto line, FlaggedIngredientDto? flag) =>
        flag is null && line.Split is { Step: >= 1 } && line.CanonicalName.Length > 0
        && !string.Equals(line.Role, nameof(StructuralRole.Defining), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The lines behind each thing the person does not want, together: the portion only helps when all
    /// of them go in late (a dish with chili in step 1 is not mild because the chili oil comes last).
    /// </summary>
    private static IEnumerable<List<int>> Concerns(PersonProfile person, RecipeDetail recipe)
    {
        foreach (var dislike in person.Dislikes ?? [])
        {
            yield return [.. recipe.Ingredients.Index()
                .Where(l => TasteRule.Matches(dislike, l.Item.CanonicalName)
                    || (recipe.IsTranslated && TasteRule.MatchesTranslated(dislike, l.Item.Item)))
                .Select(l => l.Index)];
        }

        if (person.LikesMild())
        {
            yield return [.. recipe.Ingredients.Index().Where(l => l.Item.Hot).Select(l => l.Index)];
        }
    }
}
