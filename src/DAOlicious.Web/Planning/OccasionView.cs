using DAOlicious.Data;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Planning;

/// <summary>An occasion as the week shows it: its dishes with their course and the timeline.</summary>
/// <param name="Occasion">The named slot.</param>
/// <param name="Courses">Course per planned entry id of the slot.</param>
/// <param name="Timeline">The prep timeline over the dishes that could be read.</param>
public sealed record OccasionView(Occasion Occasion, IReadOnlyDictionary<string, MenuCourse> Courses, PrepTimelinePlan Timeline)
{
    /// <summary>
    /// Builds the view of one occasion from the slot's planned dishes and their stored recipes
    /// (a dish whose recipe cannot be read keeps its title and counts as "time missing").
    /// </summary>
    /// <param name="occasion">The occasion.</param>
    /// <param name="dishes">The plan entries of the occasion's day and slot with their recipe, if readable.</param>
    /// <param name="extras">Household changes per recipe id (own categories).</param>
    public static OccasionView For(
        Occasion occasion,
        IEnumerable<(PlannedMeal Entry, string Title, RecipeDetail? Recipe)> dishes,
        IReadOnlyDictionary<string, RecipeExtras> extras)
    {
        ArgumentNullException.ThrowIfNull(occasion);
        ArgumentNullException.ThrowIfNull(dishes);
        ArgumentNullException.ThrowIfNull(extras);
        var courses = new Dictionary<string, MenuCourse>(StringComparer.Ordinal);
        var timeline = new List<TimelineCourse>();
        foreach (var (entry, title, recipe) in dishes.Where(d => d.Entry.Day == occasion.Day && d.Entry.Meal == occasion.Meal))
        {
            var course = GuestMenu.CourseOf(RecipeTags.Effective(recipe?.Tags, extras.GetValueOrDefault(entry.RecipeId)));
            courses[entry.Id] = course;
            timeline.Add(new TimelineCourse(entry.RecipeId, title, course, TotalMinutes(recipe), recipe?.Instructions ?? []));
        }

        return new OccasionView(occasion, courses, PrepTimeline.For([.. timeline.OrderBy(c => c.Course)], occasion.Day, occasion));
    }

    /// <summary>Stored total time, else preparation plus cooking; null when neither is known.</summary>
    public static int? TotalMinutes(RecipeDetail? recipe)
    {
        if (recipe?.TotalTimeMinutes is > 0 and var total)
        {
            return total;
        }

        var sum = (recipe?.PrepTimeMinutes ?? 0) + (recipe?.CookTimeMinutes ?? 0);
        return sum > 0 ? sum : null;
    }
}
