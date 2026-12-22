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
        var dishes = shown
            .Select(m => Dish(m, recipes.GetById(m.RecipeId, language), named.ContainsKey((m.Day, m.Meal))))
            .OrderBy(d => d.Meal.Day).ThenBy(d => d.Meal.Meal).ThenBy(d => d.Course)
            .ToList();

        var cookings = CookOnce.Cookings(dishes.Select(d => d.Meal), all);
        var printed = new List<MenuRecipe>();
        var numbers = new Dictionary<string, int>(StringComparer.Ordinal);
        var seen = new Dictionary<(string, string, double), int>();
        foreach (var cooking in cookings)
        {
            var meals = cooking.Leftovers.Prepend(cooking.Meal).ToList();
            var party = PartyOf(meals);
            var portions = MealPlanEndpoints.PortionsFor(meals, cooking.Meal.FreezerPortions, audiences);
            // The same dish for the same people twice needs its page only once.
            var key = (cooking.Meal.RecipeId, string.Join(',', party.People.Select(p => p.Id)), portions);
            if (!seen.TryGetValue(key, out var number))
            {
                if (Recipe(printed.Count + 1, dishes.First(d => d.Meal.Id == cooking.Meal.Id), party, portions, recipes, language) is not { } recipe)
                {
                    continue;
                }

                printed.Add(recipe);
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
            .Select(g => new MenuDay(
                g.Key,
                [.. g.Select(d => named.GetValueOrDefault((d.Meal.Day, d.Meal.Meal))?.Name).OfType<string>().Distinct(StringComparer.Ordinal)],
                [.. g]))
            .ToList();
        return new MenuBooklet(days, printed, Shopping(shown, all, recipes, language));
    }

    private MenuDish Dish(PlannedMeal meal, RecipeDetail? recipe, bool occasion) => new(
        meal,
        recipe?.Title ?? meal.RecipeTitle,
        occasion ? GuestMenu.CourseOf(RecipeTags.Effective(recipe?.Tags, extras.Get(meal.RecipeId))) : null,
        null,
        recipe?.EvaluatedFor(audiences.Resolve(meal.AudienceKey).Settings).Verdict == Verdict.Red);

    /// <summary>Everyone who eats from one cooking: its own party plus the people of its leftover meals.</summary>
    private ActiveAudience PartyOf(List<PlannedMeal> meals)
    {
        var own = audiences.Resolve(meals[0].AudienceKey);
        List<PersonProfile> people = [.. meals.SelectMany(m => audiences.Resolve(m.AudienceKey).People).DistinctBy(p => p.Id)];
        return people.Count == own.People.Count
            ? own
            : new ActiveAudience(string.Join(',', people.Select(p => p.Id)), TextRef.List(people.Select(p => p.Name)), people, null, false);
    }

    private MenuRecipe? Recipe(int number, MenuDish dish, ActiveAudience party, double portions, IRecipeQuery recipes, ContentLanguage? language)
    {
        var id = dish.Meal.RecipeId;
        if (recipes.GetById(id, language)?.EvaluatedFor(party.Settings) is not { } recipe)
        {
            return null;
        }

        var servings = extras.Get(id).Servings ?? recipe.Servings;
        var factor = Portions.Factor(servings, portions);
        int? printedFor = servings is null ? null : Portions.ToBuy(portions);
        var adapted = AdaptedRecipe.For(SplitLines.WithoutPicked(recipe, party), factor);
        return adapted is not null
            && RecipeVariantEndpoints.StateFor(id, recipes, extras, party, jobs, reading, services.CurrentHousehold().Id) is { } state
            && RecipeVariantEndpoints.AcceptedVersion(state, id, recipes, party) is { } written
                ? new MenuRecipe(number, dish, written, null, party, printedFor, factor, false)
                : new MenuRecipe(number, dish, recipe, adapted, party, printedFor, factor, recipe.Verdict != Verdict.Red);
    }

    private IReadOnlyList<(string Department, IReadOnlyList<ShoppingLine> Lines)> Shopping(
        List<PlannedMeal> shown, IReadOnlyList<PlannedMeal> all, IRecipeQuery recipes, ContentLanguage? language) =>
        ShoppingList.ByDepartment(ShoppingList.Merge(
            MealPlan.ShoppingEntries(
                MealPlanEndpoints.Cookings(shown, all, recipes, language, audiences), StoreText.NewId, id => extras.Get(id).Servings)
            .Values.SelectMany(e => e)));
}
