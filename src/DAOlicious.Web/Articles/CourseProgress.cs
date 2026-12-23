using DAOlicious.Data;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Articles;

/// <summary>A person's latest "Vertragen?" answer on a dish of a cook step.</summary>
public sealed record StepAnswer(string PersonId, bool Tolerated, DateOnly On);

/// <summary>
/// Progress on a path, read from the "Vertragen?" answers (docs/features/course-paths.md point 3): no store, no
/// enrolment. A cook step is done for a person when they answered on any recipe of that step;
/// the latest answer wins. Pure.
/// </summary>
public static class CourseProgress
{
    /// <summary>Most recipes a cook step lists.</summary>
    public const int MaxRecipes = 3;

    /// <summary>
    /// The recipes of a cook step by <see cref="RecipeListItem.PickOrder"/>, then in the order of <paramref name="recipes"/>
    /// (the list's own order), at most <see cref="MaxRecipes"/>, deleted ones left out.
    /// </summary>
    public static IReadOnlyList<RecipeListItem> Recipes(CourseStep step, IEnumerable<RecipeListItem> recipes, IReadOnlyDictionary<string, RecipeExtras> extras)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(extras);
        return [.. Matching(step, recipes, extras).OrderBy(r => r.PickOrder).Take(MaxRecipes)];
    }

    /// <summary>Per person of <paramref name="personIds"/> who answered on a dish of the step: their latest answer.</summary>
    public static IReadOnlyList<StepAnswer> Answers(CourseStep step, IEnumerable<RecipeListItem> recipes, IReadOnlyDictionary<string, RecipeExtras> extras, IEnumerable<string> personIds)
    {
        ArgumentNullException.ThrowIfNull(personIds);
        var tried = Matching(step, recipes, extras)
            .SelectMany(r => extras.GetValueOrDefault(r.Id)?.Tried ?? [])
            .ToList();
        return
        [
            .. personIds.Select(id => tried.Where(t => t.PersonId == id).OrderByDescending(t => t.On).FirstOrDefault())
                .OfType<TriedEntry>()
                .Select(t => new StepAnswer(t.PersonId, t.Tolerated, t.On)),
        ];
    }

    /// <summary>How many cook steps of <paramref name="path"/> the person has answered on.</summary>
    public static int Done(CoursePath path, string personId, IEnumerable<RecipeListItem> recipes, IReadOnlyDictionary<string, RecipeExtras> extras)
    {
        ArgumentNullException.ThrowIfNull(path);
        var list = recipes as IReadOnlyList<RecipeListItem> ?? [.. recipes];
        return path.CookSteps.Count(s => Answers(s, list, extras, [personId]).Count > 0);
    }

    private static IEnumerable<RecipeListItem> Matching(CourseStep step, IEnumerable<RecipeListItem> recipes, IReadOnlyDictionary<string, RecipeExtras> extras) =>
        recipes.Where(r => extras.GetValueOrDefault(r.Id) is not { DeletedAt: not null } && step.Matches(r, extras.GetValueOrDefault(r.Id)));
}
