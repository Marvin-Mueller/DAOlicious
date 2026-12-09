using DAOlicious.Data;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Planning;

/// <summary>
/// What the week plan costs to shop for, from the household's own paid prices
/// (docs/features/budget.md): the week line on <c>/woche</c> and "Fill the week" within the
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
    /// known prices sum to; a candidate counts its shopping for <paramref name="audience"/> when
    /// enough of its items have a price (<see cref="ShoppingCost.Estimable"/>), else it is unknown.
    /// </summary>
    public static WeekFillBudget? FillBudget(
        decimal? budget, ShoppingCost week, IRecipeQuery recipes, ContentLanguage? language, ActiveAudience audience,
        RecipeExtrasStore extras, IReadOnlyDictionary<string, PaidPrice> prices)
    {
        ArgumentNullException.ThrowIfNull(week);
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(extras);
        return budget is not { } amount
            ? null
            : new WeekFillBudget(amount, week.Sum, r =>
                recipes.GetById(r.Id, language) is { } recipe
                && ShoppingCost.ForRecipe(recipe, audience, extras.Get(r.Id).Servings, prices) is { Estimable: true } cost
                    ? cost.Sum
                    : null);
    }
}
