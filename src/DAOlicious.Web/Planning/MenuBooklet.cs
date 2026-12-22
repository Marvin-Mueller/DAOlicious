using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Planning;

/// <summary>A dish on the menu's overview.</summary>
/// <param name="Meal">The planned meal.</param>
/// <param name="Title">Title in the reader's language, else the stored one.</param>
/// <param name="Occasion">Name of the occasion the meal is; null for an ordinary meal.</param>
/// <param name="Course">Its course when the meal is an occasion; null for an ordinary meal.</param>
/// <param name="Recipe">Number of its recipe in the booklet; null when nothing is cooked for it here.</param>
/// <param name="Unfit">Red for everyone who eats from its cooking: said on the overview too, never only on the recipe.</param>
public sealed record MenuDish(PlannedMeal Meal, string Title, string? Occasion, MenuCourse? Course, int? Recipe, bool Unfit)
{
    /// <summary>The day it was cooked, when it eats from an earlier cooking; null when it is cooked for this meal.</summary>
    public DateOnly? CookedOn { get; init; }

    /// <summary>It comes out of the freezer: put there for good, or because someone eating it is histamine-sensitive.</summary>
    public bool Frozen { get; init; }

    /// <summary>Its photo, as the household sees it; null without one.</summary>
    public string? Image { get; init; }
}

/// <summary>A day of the menu with at least one dish.</summary>
/// <param name="Day">The day.</param>
/// <param name="Dishes">Dishes by meal, an occasion's by course.</param>
public sealed record MenuDay(DateOnly Day, IReadOnlyList<MenuDish> Dishes);

/// <summary>A recipe as the booklet prints it: evaluated for the people who eat it, in their amounts.</summary>
/// <param name="Number">Its number, as the overview names it.</param>
/// <param name="First">The first dish cooked from it.</param>
/// <param name="Recipe">The recipe evaluated for <paramref name="Party"/>: its title, verdict and reasons.</param>
/// <param name="Written">The accepted written version, whose lines and steps are printed instead; null when there is none.</param>
/// <param name="Adapted">The substitutes; null when there are none or the recipe is Red.</param>
/// <param name="Party">Everyone who eats from this cooking.</param>
/// <param name="Splits">Lines of the printed text with one portion taken out.</param>
/// <param name="Portions">Portions the amounts are for; null when the recipe does not say how many it makes.</param>
/// <param name="Factor">Factor from the recipe's amounts to those portions.</param>
public sealed record MenuRecipe(
    int Number, MenuDish First, RecipeDetail Recipe, RecipeDetail? Written, AdaptedRecipe? Adapted, ActiveAudience Party,
    IReadOnlyDictionary<FlaggedIngredientDto, PickedSplit> Splits, int? Portions, double Factor)
{
    /// <summary>The text to print: lines and steps.</summary>
    public RecipeDetail Text => Written ?? Recipe;

    /// <summary>Whether text and a large photo share one page.</summary>
    public bool OnePage => Lines <= 20;

    /// <summary>Little enough text to print it larger where no photo fills the page.</summary>
    public bool Brief => Lines <= 12;

    /// <summary>Rough height in lines, ingredients and steps side by side; a step runs about 58 letters to the line.</summary>
    private double Lines => Math.Max(Text.Ingredients.Count * 1.4, Text.Instructions.Sum(s => Math.Ceiling(s.Length / 58.0) + 0.7));

    /// <summary>
    /// Part of it is kept for a later day or the freezer and someone who eats it is
    /// histamine-sensitive: the sheet says how to store it.
    /// </summary>
    public bool Stored { get; init; }

    /// <summary>A later meal eats what was <see cref="Stored"/>: the sheet also says how to thaw it.</summary>
    public bool EatenLater { get; init; }

    /// <summary>How often to cook it: once per meal it feeds while nobody knows its portions, as the shopping list buys it.</summary>
    public int Times { get; init; } = 1;
}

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

    /// <summary>Most photos on the overview.</summary>
    public const int MaxPhotos = 3;

    /// <summary>Photos for the overview, each once; none when the dishes need the room themselves.</summary>
    public IReadOnlyList<string> Photos
    {
        get
        {
            var dishes = Days.SelectMany(d => d.Dishes).ToList();
            return dishes.Count > 8 ? [] : [.. dishes.Select(d => d.Image).OfType<string>().Distinct(StringComparer.Ordinal).Take(MaxPhotos)];
        }
    }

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

    /// <summary>The range of an address or form: one occasion when it names one, else the days (<see cref="For"/>).</summary>
    public static MenuRange Of(
        string? occasion, string? from, string? to, string? shownFrom, IReadOnlyList<PlannedMeal> plan, IReadOnlyList<Occasion> occasions, DateOnly today) =>
        occasions.FirstOrDefault(o => o.Id == occasion) is { } one
            ? new MenuRange(one.Day, one.Day, one)
            : For(MealPlanEndpoints.ParseDay(from), MealPlanEndpoints.ParseDay(to), MealPlanEndpoints.ParseDay(shownFrom), plan, today);

    /// <summary>
    /// The range an address asks for. With both days given they count; when they cross or lie too
    /// far apart, the day just changed stays and the other moves along. With only one, or none,
    /// its week, cut to the days that have dishes.
    /// </summary>
    /// <param name="from">First day asked for.</param>
    /// <param name="to">Last day asked for.</param>
    /// <param name="shownFrom">First day the form showed before: when it is still the same, the last day was changed.</param>
    /// <param name="plan">The planned meals.</param>
    /// <param name="today">The household's today.</param>
    public static MenuRange For(DateOnly? from, DateOnly? to, DateOnly? shownFrom, IReadOnlyList<PlannedMeal> plan, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (from is { } a && to is { } b)
        {
            var tooLong = b.DayNumber - a.DayNumber >= MaxDays;
            return (a > b || tooLong, a == shownFrom) switch
            {
                (false, _) => new MenuRange(a, b),
                (true, true) => new MenuRange(tooLong ? b.AddDays(1 - MaxDays) : b, b),
                (true, false) => new MenuRange(a, tooLong ? a.AddDays(MaxDays - 1) : a),
            };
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
