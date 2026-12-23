using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Recipes;

/// <summary>A line part of the table does not like (or finds too hot) that goes in late enough to keep their portion without it.</summary>
/// <param name="Original">Canonical name of the line, under which the pick is kept.</param>
/// <param name="Food">What the line is called in the recipe.</param>
/// <param name="Point">Step and kind of the split.</param>
/// <param name="Affected">The people whose portion is taken out.</param>
/// <param name="Picked">The household does it for this recipe (<see cref="RecipeDetail.SplitPicks"/>).</param>
public sealed record TasteSplit(string Original, string Food, SplitPoint Point, IReadOnlyList<PersonProfile> Affected, bool Picked)
{
    /// <summary>The affected people's names, as the texts name them.</summary>
    public string Names => string.Join(", ", Affected.Select(p => p.Name));
}

/// <summary>
/// "Take one portion out" for tastes (docs/features/split-portion.md): dislikes and "likes it mild".
/// Only for lines nobody at the table has a problem with: those have their own split or substitute.
/// Changes no amount and no verdict; runtime only compares stored facts.
/// </summary>
public static class TasteSplits
{
    /// <summary>The splits a recipe already evaluated for <paramref name="people"/> allows, in the order of the lines.</summary>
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
        var late = lines.Index().Where(l => IsLate(l.Item, marks[l.Index])).Select(l => l.Index).ToHashSet();
        var affected = people.Select(p => Concerns(p, recipe).Where(late.IsSupersetOf).SelectMany(c => c).ToHashSet()).ToList();
        return
        [
            .. late.Order()
                .GroupBy(i => lines[i].CanonicalName, StringComparer.OrdinalIgnoreCase)
                .Select(same => (Lines: same.ToList(), Who: people.Where((_, p) => same.Any(affected[p].Contains)).ToList()))
                .Where(s => s.Who.Count > 0 && s.Who.Count < people.Count && AllLate(s.Lines))
                .Select(s => new TasteSplit(
                    lines[s.Lines[0]].CanonicalName, ShoppingList.NameOf(lines[s.Lines[0]]),
                    s.Lines.Select(i => lines[i].Split!).MinBy(p => p.Step)!, s.Who,
                    recipe.SplitPicks?.Contains(lines[s.Lines[0]].CanonicalName, StringComparer.OrdinalIgnoreCase) == true)),
        ];

        // A second line of the same food that goes in early would still reach the portion.
        bool AllLate(List<int> same)
        {
            return lines.Count(l => string.Equals(l.CanonicalName, lines[same[0]].CanonicalName, StringComparison.OrdinalIgnoreCase)) == same.Count;
        }
    }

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
