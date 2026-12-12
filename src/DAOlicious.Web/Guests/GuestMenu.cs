using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Guests;

/// <summary>A course of the suggested menu.</summary>
public enum MenuCourse
{
    /// <summary>Starter: a starter, else a soup or a salad.</summary>
    Starter = 0,

    /// <summary>Main dish.</summary>
    Main = 1,

    /// <summary>Dessert.</summary>
    Dessert = 2,
}

/// <summary>The suggested menu of one meal.</summary>
/// <param name="Dishes">One recipe per open course that has a suitable one, in course order.</param>
/// <param name="OpenCourses">How many of the three courses the meal did not have yet; 0 means it is
/// complete (not that nothing suits the table).</param>
public sealed record MenuSuggestion(IReadOnlyList<(MenuCourse Course, RecipeListItem Recipe)> Dishes, int OpenCourses);

/// <summary>
/// "Menu for everyone" (wish 21c, docs/features/guests.md): a starter, a main dish and a dessert for one meal
/// with guests, each Green or Yellow for the whole table. Pure runtime logic over the list
/// already evaluated for that party (stored flags, ADR 0001), like "Fill the week": no
/// scoring, no network, the same plan gives the same menu.
/// </summary>
public static class GuestMenu
{
    /// <summary>Categories per course, best first (own categories of the household count, <see cref="RecipeTags.Effective"/>).</summary>
    private static readonly (MenuCourse Course, string[] Tags)[] Courses =
    [
        (MenuCourse.Starter, ["vorspeise", "suppe", "salat"]),
        (MenuCourse.Main, ["hauptgericht"]),
        (MenuCourse.Dessert, ["dessert"]),
    ];

    /// <summary>
    /// One recipe per course the meal does not have yet, in course order. Green before Yellow,
    /// "Mit Anpassung" before "Ungeprüft" (<see cref="RecipeListItem.PickOrder"/>), then the best category of the course; never Red (not in the list), never a recipe
    /// planned that day. For variety a course avoids the main ingredients of the other dishes
    /// of the meal while something else is left. A course without a suitable recipe stays open.
    /// </summary>
    /// <param name="evaluated">The recipe list, evaluated for the whole table, Red included (deleted ones left out): a
    /// planned dish that is Red for the table still counts as its course, it is only never suggested.</param>
    /// <param name="extras">Household changes per recipe id (own categories).</param>
    /// <param name="plan">The whole plan.</param>
    /// <param name="day">Day of the meal.</param>
    /// <param name="meal">The meal.</param>
    /// <returns>The dishes to plan, and how many courses the meal did not have yet (0: the meal is complete).</returns>
    public static MenuSuggestion Suggest(
        IReadOnlyList<RecipeListItem> evaluated,
        IReadOnlyDictionary<string, RecipeExtras> extras,
        IReadOnlyList<PlannedMeal> plan,
        DateOnly day,
        MealSlot meal)
    {
        ArgumentNullException.ThrowIfNull(evaluated);
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(plan);

        var planned = plan.Where(m => m.Day == day).Select(m => m.RecipeId).ToHashSet(StringComparer.Ordinal);
        var atTable = AtTable(evaluated, plan, day, meal);
        var taken = atTable.SelectMany(WeekFill.MainsOf).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seed = $"menu|{MealPlanEndpoints.Iso(day)}|{meal}";

        var picks = new List<(MenuCourse, RecipeListItem)>();
        foreach (var (course, tags) in Courses)
        {
            if (Has(atTable, extras, tags))
            {
                continue; // the meal has this course already
            }

            var candidates = evaluated
                .Where(r => r.Verdict != Verdict.Red && !planned.Contains(r.Id))
                .Select(r => (Recipe: r, Rank: CourseRank(Tags(r, extras), tags)))
                .Where(c => c.Rank is not null)
                .OrderBy(c => c.Recipe.PickOrder)
                .ThenBy(c => c.Rank)
                .ThenBy(c => WeekFill.Shuffle(seed, c.Recipe.Id))
                .ThenBy(c => c.Recipe.Id, StringComparer.Ordinal)
                .Select(c => c.Recipe)
                .ToList();
            if (candidates.Count == 0)
            {
                continue;
            }

            var pick = candidates.FirstOrDefault(r => !WeekFill.MainsOf(r).Overlaps(taken)) ?? candidates[0];
            picks.Add((course, pick));
            _ = planned.Add(pick.Id);
            taken.UnionWith(WeekFill.MainsOf(pick));
        }

        return new(picks, Courses.Count(c => !Has(atTable, extras, c.Tags)));
    }

    /// <summary>
    /// The course of a dish from its categories (own categories count), the first that fits in
    /// course order; a dish without a course category counts as the main dish (occasions, docs/features/occasions.md).
    /// </summary>
    public static MenuCourse CourseOf(IReadOnlyList<string> effectiveTags)
    {
        ArgumentNullException.ThrowIfNull(effectiveTags);
        foreach (var (course, tags) in Courses)
        {
            if (CourseRank(effectiveTags, tags) is not null)
            {
                return course;
            }
        }

        return MenuCourse.Main;
    }

    /// <summary>The dishes already planned for the meal, whatever their verdict.</summary>
    private static List<RecipeListItem> AtTable(IReadOnlyList<RecipeListItem> evaluated, IReadOnlyList<PlannedMeal> plan, DateOnly day, MealSlot meal)
    {
        var byId = evaluated.ToDictionary(r => r.Id, StringComparer.Ordinal);
        return [.. plan.Where(m => m.Day == day && m.Meal == meal)
            .Select(m => byId.GetValueOrDefault(m.RecipeId))
            .OfType<RecipeListItem>()];
    }

    private static bool Has(List<RecipeListItem> atTable, IReadOnlyDictionary<string, RecipeExtras> extras, string[] courseTags) =>
        atTable.Any(r => CourseRank(Tags(r, extras), courseTags) is not null);

    private static IReadOnlyList<string> Tags(RecipeListItem recipe, IReadOnlyDictionary<string, RecipeExtras> extras) =>
        RecipeTags.Effective(recipe.Tags, extras.GetValueOrDefault(recipe.Id));

    /// <summary>Position of the first of the course's categories the recipe has, or null.</summary>
    private static int? CourseRank(IReadOnlyList<string> recipeTags, string[] courseTags)
    {
        var index = Array.FindIndex(courseTags, t => RecipeTags.Has(recipeTags, t));
        return index < 0 ? null : index;
    }
}
