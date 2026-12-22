using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Planning;

/// <summary>
/// Puts the printable menu together (docs/features/menu-booklet.md) from the stored plan, recipes and flags: each
/// cooking is evaluated for the people who eat it with the runtime rule only, like the recipe
/// page. Never asks for a written version, it only prints an accepted one.
/// </summary>
public sealed class MenuBookletBuilder(
    MealPlanStore plan, OccasionStore occasions, AudienceResolver audiences, RecipeExtrasStore extras,
    IImportJobScheduler jobs, DraftReading reading, IServiceProvider services)
{
    /// <summary>Builds the menu of <paramref name="range"/> in the reader's language.</summary>
    public MenuBooklet Build(MenuRange range, IRecipeQuery recipes, ContentLanguage? language)
    {
        ArgumentNullException.ThrowIfNull(range);
        ArgumentNullException.ThrowIfNull(recipes);
        var all = plan.GetAll();
        var shown = all.Where(range.Holds).ToList();
        var named = occasions.GetAll().Where(o => o.Day >= range.From && o.Day <= range.To).ToDictionary(o => (o.Day, o.Meal));
        // Who eats from the pot a meal comes from, also when that was cooked on a day not shown.
        var tables = CookOnce.Cookings(all, all)
            .Select(c => c.Leftovers.Prepend(c.Meal).ToList())
            .SelectMany(meals => meals.Select(m => (m.Id, Table: TableOf(meals))))
            .ToDictionary(t => t.Id, t => t.Table, StringComparer.Ordinal);
        var cookedIn = CookOnce.CookedIn(all);
        var dishes = shown
            .Select(m => Dish(m, recipes.GetById(m.RecipeId, language), named.GetValueOrDefault((m.Day, m.Meal))?.Name,
                tables.GetValueOrDefault(m.Id) ?? TableOf([m]), cookedIn.GetValueOrDefault(m.Id)))
            .OrderBy(d => d.Meal.Day).ThenBy(d => d.Meal.Meal).ThenBy(d => d.Course)
            .ToList();

        var cookings = CookOnce.Cookings(dishes.Select(d => d.Meal), all);
        var printed = new List<MenuRecipe>();
        var numbers = new Dictionary<string, int>(StringComparer.Ordinal);
        var seen = new Dictionary<(string, string, int, bool, bool, int), int>();
        foreach (var cooking in cookings)
        {
            var meals = cooking.Leftovers.Prepend(cooking.Meal).ToList();
            var table = tables[cooking.Meal.Id];
            // Whole portions, as the shopping list buys them.
            var portions = Portions.ToBuy(MealPlanEndpoints.PortionsFor(meals, cooking.Meal.FreezerPortions, audiences));
            var eatenLater = table.HistamineSensitive && cooking.Leftovers.Any(l => l.Day > cooking.Meal.Day);
            var stored = eatenLater || (table.HistamineSensitive && cooking.Meal.FreezerPortions > 0);
            var times = meals.Count + (cooking.Meal.FreezerPortions > 0 ? 1 : 0);
            // The same dish for the same people twice needs its page only once.
            var key = (cooking.Meal.RecipeId, table.Key, portions, stored, eatenLater, times);
            if (!seen.TryGetValue(key, out var number))
            {
                if (Recipe(printed.Count + 1, dishes.First(d => d.Meal.Id == cooking.Meal.Id), table, portions, recipes, language) is not { } recipe)
                {
                    continue;
                }

                printed.Add(recipe with { Stored = stored, EatenLater = eatenLater, Times = recipe.Portions is null ? times : 1 });
                seen[key] = number = recipe.Number;
            }

            foreach (var meal in meals)
            {
                numbers[meal.Id] = number;
            }
        }

        var days = dishes
            .Select(d => d with { Recipe = numbers.TryGetValue(d.Meal.Id, out var n) ? n : null })
            .GroupBy(d => d.Meal.Day)
            .Select(g => new MenuDay(g.Key, [.. g]))
            .ToList();
        return new MenuBooklet(days, printed, Shopping(shown, all, recipes, language));
    }

    private MenuDish Dish(PlannedMeal meal, RecipeDetail? recipe, string? occasion, Table table, PlannedMeal? cookedIn) => new(
        meal,
        recipe?.Title ?? meal.RecipeTitle,
        occasion,
        occasion is not null ? GuestMenu.CourseOf(RecipeTags.Effective(recipe?.Tags, extras.Get(meal.RecipeId))) : null,
        null,
        recipe?.EvaluatedFor(table.Party.Settings).Verdict == Verdict.Red)
    {
        CookedOn = cookedIn?.Day,
        Image = RecipeImage.For(recipe?.ImagePath, extras.Get(meal.RecipeId)),
        Frozen = meal.FromFreezer || (table.HistamineSensitive && cookedIn is not null && cookedIn.Day < meal.Day),
    };

    /// <summary>Everyone who eats from one cooking, with the portions each of them eats of it.</summary>
    private sealed record Table(ActiveAudience Party, IReadOnlyList<double> Weights)
    {
        /// <summary>Same people eating the same share: the same recipe sheet.</summary>
        public string Key => string.Join(',', Party.People.Zip(Weights, (p, w) => FormattableString.Invariant($"{p.Id}:{w}")));

        /// <summary>Whether someone eating from it is histamine-sensitive, so what is kept belongs in the freezer.</summary>
        public bool HistamineSensitive => Party.Settings.Any(s => s.HistamineActive);
    }

    /// <summary>The party of the cooked meal plus the people of its leftover meals; who eats twice counts twice, as on the shopping list.</summary>
    private Table TableOf(List<PlannedMeal> meals)
    {
        var own = audiences.Resolve(meals[0].AudienceKey);
        var eaters = meals.SelectMany(m => audiences.Resolve(m.AudienceKey).People).GroupBy(p => p.Id).ToList();
        List<PersonProfile> people = [.. eaters.Select(g => g.First())];
        return new Table(
            people.Count == own.People.Count
                ? own
                : new ActiveAudience(string.Join(',', people.Select(p => p.Id)), TextRef.List(people.Select(p => p.Name)), people, null, false),
            [.. eaters.Select(g => PortionFactors.Default.For(g.First()) * g.Count())]);
    }

    private MenuRecipe? Recipe(int number, MenuDish dish, Table table, int portions, IRecipeQuery recipes, ContentLanguage? language)
    {
        var id = dish.Meal.RecipeId;
        var party = table.Party;
        if (recipes.GetById(id, language)?.EvaluatedFor(party.Settings) is not { } recipe)
        {
            return null;
        }

        var servings = extras.Get(id).Servings ?? recipe.Servings;
        var factor = Portions.Factor(servings, portions);
        var adapted = AdaptedRecipe.For(SplitLines.WithoutPicked(recipe, party.People, party.Guests), factor);
        var written = adapted is not null
            && RecipeVariantEndpoints.StateFor(id, recipes, extras, party, jobs, reading, services.CurrentHousehold().Id) is { } state
                ? RecipeVariantEndpoints.AcceptedVersion(state, id, recipes, party)
                : null;
        return new MenuRecipe(
            number, dish, recipe, written, adapted, party, SplitLines.Picked(written ?? recipe, party.People, party.Guests, table.Weights, portions),
            servings is null ? null : portions, factor);
    }

    private IReadOnlyList<(string Department, IReadOnlyList<ShoppingLine> Lines)> Shopping(
        List<PlannedMeal> shown, IReadOnlyList<PlannedMeal> all, IRecipeQuery recipes, ContentLanguage? language) =>
        ShoppingList.ByDepartment(ShoppingList.Merge(
            MealPlan.ShoppingEntries(
                MealPlanEndpoints.Cookings(shown, all, recipes, language, audiences).Select(WithoutLeftOut), StoreText.NewId, id => extras.Get(id).Servings)
            .Values.SelectMany(e => e)));

    /// <summary>The list lies next to the recipe sheets: nothing is on it that its sheet leaves out.</summary>
    private static PlannedCooking WithoutLeftOut(PlannedCooking cooking) =>
        cooking with { Recipe = LeftOutLines.Without(cooking.Recipe, [.. cooking.People.Select(p => p.Settings)]) };
}
