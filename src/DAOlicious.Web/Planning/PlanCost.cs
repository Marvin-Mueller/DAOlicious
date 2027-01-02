using DAOlicious.Data;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Planning;

/// <summary>
/// What the week plan costs to shop for, from the household's own paid prices
/// (docs/features/budget.md): the week line on <c>/week</c> and "Fill the week" within the
/// budget read the same numbers. Reads stored recipes and prices only.
/// </summary>
public static class PlanCost
{
    /// <summary>
    /// The rest of the week from <paramref name="today"/>, as "Woche auf die Einkaufsliste" would
    /// add it (items shared by several meals counted once).
    /// </summary>
    public static ShoppingCost Week(
        IReadOnlyList<PlannedMeal> plan, DateOnly weekStart, DateOnly today, IRecipeQuery recipes, ContentLanguage? language,
        AudienceResolver audiences, RecipeExtrasStore extras, IReadOnlyDictionary<string, PaidPrice> prices)
    {
        ArgumentNullException.ThrowIfNull(extras);
        return ShoppingCost.Of(
            MealPlan.ShoppingEntries(
                MealPlanEndpoints.Upcoming(plan, weekStart, today, recipes, language, audiences),
                ShoppingCost.NoId, id => extras.Get(id).Servings).Values.SelectMany(e => e),
            prices);
    }

    /// <summary>
    /// The budget "Fill the week" keeps to, or null without a budget. The week counts what its
    /// known prices sum to; a candidate counts its shopping for whoever <paramref name="tableOn"/> names for the evening when
    /// enough of its items have a price (<see cref="ShoppingCost.Estimable"/>), else it is unknown.
    /// </summary>
    public static WeekFillBudget? FillBudget(
        decimal? budget, ShoppingCost week, IRecipeQuery recipes, ContentLanguage? language, Func<DateOnly, ActiveAudience> tableOn,
        RecipeExtrasStore extras, IReadOnlyDictionary<string, PaidPrice> prices)
    {
        ArgumentNullException.ThrowIfNull(week);
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(extras);
        ArgumentNullException.ThrowIfNull(tableOn);
        if (budget is not { } amount)
        {
            return null;
        }

        // Most evenings share one table: each recipe is read and priced once per table.
        var tables = new Dictionary<DateOnly, ActiveAudience>();
        var costs = new Dictionary<(string Recipe, string Table), decimal?>();
        return new WeekFillBudget(amount, week.Sum, (r, day) =>
        {
            if (!tables.TryGetValue(day, out var table))
            {
                tables[day] = table = tableOn(day);
            }

            if (!costs.TryGetValue((r.Id, table.Key), out var cost))
            {
                costs[(r.Id, table.Key)] = cost = recipes.GetById(r.Id, language) is { } recipe
                    && ShoppingCost.ForRecipe(recipe, table, extras.Get(r.Id).Servings, prices) is { Estimable: true } known
                        ? known.Sum
                        : null;
            }

            return cost;
        });
    }
}
