using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Planning;

/// <summary>A dish of a saved menu.</summary>
/// <param name="Offset">Days after the menu's first day (0 = first day).</param>
/// <param name="Meal">The meal.</param>
/// <param name="RecipeId">The recipe.</param>
/// <param name="RecipeTitle">Its title when it was saved, shown when the recipe is gone.</param>
/// <param name="Leftovers">Eaten from the same dish of the day before (<see cref="CookOnce"/>).</param>
public sealed record SavedDish(int Offset, MealSlot Meal, string RecipeId, string RecipeTitle, bool Leftovers = false);

/// <summary>An occasion of a saved menu, so "Christmas dinner" at 18:30 comes back with its dishes.</summary>
/// <param name="Offset">Days after the menu's first day.</param>
/// <param name="Meal">The meal.</param>
/// <param name="Name">Its name.</param>
/// <param name="ServeAt">Its serving time.</param>
/// <param name="MainGap">Minutes from the first course to the main dish.</param>
/// <param name="DessertGap">Minutes from the main dish to the dessert.</param>
public sealed record SavedOccasion(
    int Offset, MealSlot Meal, string Name, TimeOnly ServeAt, int MainGap = Occasion.DefaultMainGap, int DessertGap = Occasion.DefaultDessertGap);

/// <summary>
/// A menu kept under a name (docs/features/menu-booklet.md point 7): dishes without dates and
/// without people. Who eats is chosen when it is planned again, so verdicts and substitutes are
/// always those of the people at the table.
/// </summary>
/// <param name="Id">Stable id.</param>
/// <param name="Name">What the household calls it.</param>
/// <param name="Dishes">The dishes.</param>
/// <param name="Occasions">Its named meals.</param>
public sealed record SavedMenu(string Id, string Name, IReadOnlyList<SavedDish> Dishes, IReadOnlyList<SavedOccasion>? Occasions = null)
{
    /// <summary>Days from the first to the last dish.</summary>
    public int Days => Dishes.Max(d => d.Offset) + 1;

    /// <summary>The latest first day on which all its days still lie in the plan's window.</summary>
    public DateOnly LastStart(DateOnly today) => today.AddDays(MealPlanEndpoints.DaysAhead - Days + 1);
}

/// <summary>The household's saved menus in <c>saved-menus.json</c>. Changes run under the household's gate.</summary>
public sealed class SavedMenuStore(HouseholdFolder household)
{
    /// <summary>File name in the household's folder (in <c>DataFiles</c>, so backup and export carry it).</summary>
    public const string FileName = "saved-menus.json";

    /// <summary>Most menus kept.</summary>
    public const int MaxMenus = 100;

    private readonly Lock _gate = household.Gate;
    private readonly JsonListFile<SavedMenu> _file = household.ListFile<SavedMenu>(FileName);

    /// <summary>All saved menus, the latest first.</summary>
    public IReadOnlyList<SavedMenu> GetAll()
    {
        lock (_gate)
        {
            return Load();
        }
    }

    /// <summary>
    /// Keeps planned dishes as a menu. A menu of the same name is replaced and keeps its id.
    /// Null when the name or the dishes are missing, or the list is full.
    /// </summary>
    public SavedMenu? Save(string? name, IReadOnlyList<PlannedMeal> meals, IReadOnlyList<Occasion> occasions)
    {
        ArgumentNullException.ThrowIfNull(meals);
        ArgumentNullException.ThrowIfNull(occasions);
        var clean = (name ?? "").Trim();
        if (clean.Length == 0 || meals.Count == 0)
        {
            return null;
        }

        clean = clean.Length > Occasion.MaxName ? clean[..Occasion.MaxName].TrimEnd() : clean;
        var first = meals.Min(m => m.Day);
        lock (_gate)
        {
            var all = Load();
            var old = all.Find(m => string.Equals(m.Name, clean, StringComparison.OrdinalIgnoreCase));
            if (old is null && all.Count >= MaxMenus)
            {
                return null;
            }

            var saved = new SavedMenu(
                old?.Id ?? StoreText.NewId(),
                clean,
                [.. meals.OrderBy(m => m.Day).ThenBy(m => m.Meal).Select(m => new SavedDish(m.Day.DayNumber - first.DayNumber, m.Meal, m.RecipeId, m.RecipeTitle,
                    // Cooked before the first saved day: here it is a meal of its own.
                    m.Leftovers && CookOnce.CanBeLeftovers(m, meals)))],
                [.. occasions
                    .Where(o => meals.Any(m => m.Day == o.Day && m.Meal == o.Meal))
                    .Select(o => new SavedOccasion(o.Day.DayNumber - first.DayNumber, o.Meal, o.Name, o.ServeAt, o.MainGap, o.DessertGap))]);
            _ = old is not null && all.Remove(old);
            all.Insert(0, saved);
            _file.Save(all);
            return saved;
        }
    }

    /// <summary>Deletes a saved menu; what is planned from it stays planned.</summary>
    public void Delete(string? id)
    {
        lock (_gate)
        {
            var all = Load();
            if (all.RemoveAll(m => m.Id == id) > 0)
            {
                _file.Save(all);
            }
        }
    }

    /// <summary>A dish outside the longest stretch can only come from a damaged file: it goes, the rest stays.</summary>
    private List<SavedMenu> Load() =>
        _file.Load(m => !string.IsNullOrWhiteSpace(m.Id) && !string.IsNullOrWhiteSpace(m.Name) && m.Dishes is not null)
            ?.Select(m => m with
            {
                Dishes = [.. m.Dishes.Where(d => d is not null && Holds(d.Offset, d.Meal) && !string.IsNullOrWhiteSpace(d.RecipeId))],
                Occasions = [.. (m.Occasions ?? []).Where(o => o is not null && Holds(o.Offset, o.Meal) && !string.IsNullOrWhiteSpace(o.Name))],
            })
            .Where(m => m.Dishes.Count > 0)
            .ToList()
        ?? [];

    private static bool Holds(int offset, MealSlot meal) => offset is >= 0 and < MenuRange.MaxDays && Enum.IsDefined(meal);
}
