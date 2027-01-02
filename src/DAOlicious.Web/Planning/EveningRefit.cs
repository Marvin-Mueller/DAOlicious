using DAOlicious.Data;
using DAOlicious.Web.Guests;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Planning;

/// <summary>
/// Keeps the menu of an evening right when a guest answers, changes the answer or leaves
/// (docs/plans/evening.md, "The menu stays right"): a dish the app chose that is Red for the table
/// now is exchanged for the best dish of its course, with its open shopping lines, one history
/// entry per exchange. Never behind the host's back once it costs something: not a dish the
/// household planned itself, not once a line of the dish is bought, not on the day of the meal.
/// </summary>
public sealed class EveningRefit(
    AudienceResolver audiences, OccasionStore occasions, MealPlanStore plan, IRecipeQuery recipes, RecipeExtrasStore extras,
    ShoppingListStore list, FeatureAreaStore areas, TimeProvider time, IServiceProvider services)
{
    /// <summary>Looks at one meal again and exchanges what has to go; the number of exchanged dishes.</summary>
    /// <param name="day">Day of the meal.</param>
    /// <param name="meal">Its slot.</param>
    /// <param name="language">Language of the household's shopping lines.</param>
    public int Run(DateOnly day, MealSlot meal, ContentLanguage? language)
    {
        var today = audiences.Today();
        if (day <= today || occasions.Find(day, meal) is not { Chosen: { Count: > 0 } chosen })
        {
            return 0;
        }

        // The dishes carry the table: the household's party and every guest who answered.
        var table = plan.GetAll().Where(m => m.Day == day && m.Meal == meal)
            .SelectMany(m => audiences.Resolve(m.AudienceKey).People)
            .DistinctBy(p => p.Id)
            .Select(p => p.Settings);
        var all = extras.GetAll();
        var filter = new RecipeFilter(HideRed: false, Audience: [.. table], Language: language);
        IReadOnlyList<RecipeListItem> evaluated = [.. recipes.Query(filter).Where(r => !(all.TryGetValue(r.Id, out var e) && e.DeletedAt is not null))];
        var bought = list.GetAll().Where(e => e.Done).Select(e => e.RecipeId).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var done = 0;
        foreach (var exchange in EveningMenu.Refit(evaluated, all, plan.GetAll(), [.. chosen], day, meal).Where(x => !bought.Contains(x.Goes.RecipeId)))
        {
            var entry = services.CurrentHousehold().Record(
                HistorySource.MenuRefit,
                time.GetUtcNow(),
                () =>
                {
                    if (plan.Replace(exchange.Goes.Id, exchange.Comes.Id, exchange.Comes.Title, today, swappedAway: true))
                    {
                        Relist(exchange, day, today, language);
                    }
                },
                title: exchange.Comes.Title,
                withPlan: true);
            done += entry is null ? 0 : 1;
        }

        return done;
    }

    /// <summary><see cref="Run"/> for a caller that has nothing to say about the outcome.</summary>
    public void Refresh(DateOnly day, MealSlot meal, ContentLanguage? language) => _ = Run(day, meal, language);

    /// <summary>
    /// Puts the week's amounts of these dishes on the list under the week's own key, so "Add the
    /// week" later replaces them and never doubles them. Returns the recipes that got lines.
    /// </summary>
    internal static IReadOnlyList<string> ToList(
        IReadOnlyCollection<string> recipeIds, DateOnly day, DateOnly today, ContentLanguage? language,
        MealPlanStore plan, IRecipeQuery recipes, RecipeExtrasStore extras, ShoppingListStore list, AudienceResolver audiences)
    {
        var weekStart = MealPlan.WeekStart(day);
        var cookings = MealPlanEndpoints.Upcoming(plan.GetAll(), weekStart, today, recipes, language, audiences);
        var put = new List<string>();
        foreach (var (recipeId, entries) in MealPlan.ShoppingEntries(cookings, StoreText.NewId, id => extras.Get(id).Servings).Where(r => recipeIds.Contains(r.Key)))
        {
            list.SetRecipe(recipeId, entries, Batch(day));
            put.Add(recipeId);
        }

        return put;
    }

    /// <summary>The key of the week's lines on the shopping list.</summary>
    internal static string Batch(DateOnly day) => $"week:{MealPlanEndpoints.Iso(MealPlan.WeekStart(day))}";

    /// <summary>The lines follow the dish, but only where the menu was on the list: nothing is added the household did not ask for.</summary>
    private void Relist(MenuExchange exchange, DateOnly day, DateOnly today, ContentLanguage? language)
    {
        var (goes, batch) = (exchange.Goes.RecipeId, Batch(day));
        if (!areas.Get().Shows(FeatureArea.Shopping) || !list.GetAll().Any(e => e.RecipeId == goes && e.Batch == batch))
        {
            return;
        }

        // The dish that goes keeps lines only while it is cooked on another day of the week.
        if (!ToList([goes, exchange.Comes.Id], day, today, language, plan, recipes, extras, list, audiences).Contains(goes))
        {
            list.RemoveRecipe(goes, batch);
        }
    }
}
