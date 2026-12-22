using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Planning;

/// <summary>A dish on the menu's overview.</summary>
/// <param name="Meal">The planned meal.</param>
/// <param name="Title">Title in the reader's language, else the stored one.</param>
/// <param name="Course">Its course when the meal is an occasion; null for an ordinary meal.</param>
/// <param name="Recipe">Number of its recipe in the booklet; null when nothing is cooked for it here.</param>
/// <param name="Unfit">Red for its party: said on the overview too, never only on the recipe.</param>
public sealed record MenuDish(PlannedMeal Meal, string Title, MenuCourse? Course, int? Recipe, bool Unfit);

/// <summary>A day of the menu with at least one dish.</summary>
/// <param name="Day">The day.</param>
/// <param name="Occasions">Names of the day's occasions that have dishes here.</param>
/// <param name="Dishes">Dishes by meal, an occasion's by course.</param>
public sealed record MenuDay(DateOnly Day, IReadOnlyList<string> Occasions, IReadOnlyList<MenuDish> Dishes);

/// <summary>A recipe as the booklet prints it: evaluated for the people who eat it, in their amounts.</summary>
/// <param name="Number">Its number, as the overview names it.</param>
/// <param name="First">The first dish cooked from it.</param>
/// <param name="Recipe">The text to print, evaluated for <paramref name="Party"/>.</param>
/// <param name="Adapted">Its substitutes in place; null when there are none, when it is Red or when a written version replaces them.</param>
/// <param name="Party">Everyone who eats from this cooking.</param>
/// <param name="Portions">Portions the amounts are for; null when the recipe does not say how many it makes.</param>
/// <param name="Factor">Factor from the recipe's amounts to those portions.</param>
/// <param name="Adapts">The text leaves out lines without a substitute (false for a written version, which already does).</param>
public sealed record MenuRecipe(
    int Number, MenuDish First, RecipeDetail Recipe, AdaptedRecipe? Adapted, ActiveAudience Party, int? Portions, double Factor, bool Adapts);

/// <summary>The printable menu of a stretch of the week plan (docs/features/menu-booklet.md).</summary>
/// <param name="Days">The days with dishes.</param>
/// <param name="Recipes">One entry per cooking, numbered in the order of the overview.</param>
/// <param name="Shopping">What all of it needs, by department.</param>
public sealed record MenuBooklet(
    IReadOnlyList<MenuDay> Days,
    IReadOnlyList<MenuRecipe> Recipes,
    IReadOnlyList<(string Department, IReadOnlyList<ShoppingLine> Lines)> Shopping)
{
    /// <summary>Most pictures on the overview.</summary>
    public const int MaxIcons = 7;

    /// <summary>Drawn icons of the menu's own ingredients, a few from every recipe in turn.</summary>
    public IReadOnlyList<string> Icons
    {
        get
        {
            var perRecipe = Recipes.Select(r => r.Recipe.Ingredients.Select(i => i.Icon).OfType<string>().Where(i => i.Length > 0).ToList()).ToList();
            var longest = perRecipe.Select(l => l.Count).DefaultIfEmpty().Max();
            return [.. Enumerable.Range(0, longest)
                .SelectMany(n => perRecipe.Where(l => l.Count > n).Select(l => l[n]))
                .Distinct(StringComparer.Ordinal)
                .Take(MaxIcons)];
        }
    }
}

/// <summary>What the booklet shows: a stretch of days, or one occasion.</summary>
/// <param name="From">First day.</param>
/// <param name="To">Last day.</param>
/// <param name="Occasion">Only this occasion's meal; null for every meal of the days.</param>
public sealed record MenuRange(DateOnly From, DateOnly To, Occasion? Occasion = null)
{
    /// <summary>Longest stretch of one menu.</summary>
    public const int MaxDays = 14;

    /// <summary>
    /// The range an address asks for. With both days given they count (swapped or too long is
    /// corrected); with only one, or none, its week, cut to the days that have dishes.
    /// </summary>
    public static MenuRange For(DateOnly? from, DateOnly? to, IReadOnlyList<PlannedMeal> plan, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (from is { } a && to is { } b)
        {
            var (first, last) = a <= b ? (a, b) : (b, a);
            return new MenuRange(first, last.DayNumber - first.DayNumber < MaxDays ? last : first.AddDays(MaxDays - 1));
        }

        var week = MealPlan.WeekStart(from ?? to ?? today);
        var days = MealPlan.InWeek(plan, week).Select(m => m.Day).ToList();
        // The days already gone are only of interest when nothing else is left.
        var ahead = days.Where(d => d >= today).ToList();
        var shown = ahead.Count > 0 ? ahead : days;
        return shown.Count == 0 ? new MenuRange(week, week.AddDays(6)) : new MenuRange(shown[0], shown[^1]);
    }

    /// <summary>Whether a planned meal belongs to the menu.</summary>
    public bool Holds(PlannedMeal meal)
    {
        ArgumentNullException.ThrowIfNull(meal);
        return Occasion is { } o ? meal.Day == o.Day && meal.Meal == o.Meal : meal.Day >= From && meal.Day <= To;
    }
}
