using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Planning;

/// <summary>
/// Works out <see cref="WeekFill"/> from the household's stores: for the button that plans the dishes
/// and for the proposal that only shows them. Same plan and recipes, same dishes, so what was shown
/// is what gets planned. Reads only.
/// </summary>
public sealed class WeekFiller(
    IRecipeQuery recipes, AudienceResolver audiences, MealPlanStore plan, RecipeExtrasStore extras,
    Shopping.Currencies.PriceBook prices, MarketWalkOrderStore walks, HouseholdTaste taste)
{
    /// <summary>Open evenings from which a proposal is worth showing.</summary>
    private const int MinProposal = 2;

    /// <summary>Everybody who eats on one of the week's open evenings (<see cref="AudienceResolver.ForDays"/>).</summary>
    /// <param name="context">The request.</param>
    /// <param name="weekStart">Monday of the week.</param>
    private ActiveAudience Party(HttpContext? context, DateOnly weekStart) =>
        audiences.ForDays(context, WeekFill.OpenEvenings(plan.GetAll(), weekStart, audiences.Today()));

    /// <summary>A fitting dinner for every open evening of the week, that suits everybody who eats on one of them.</summary>
    /// <param name="context">The request.</param>
    /// <param name="language">Language of the titles.</param>
    /// <param name="weekStart">Monday of the week.</param>
    /// <param name="adapt">Changes which recipes may come (the dice); null is the plain fill.</param>
    /// <param name="from">Where the recipes are read, for a page that goes on without them; null is the recipe DB.</param>
    public WeekFillResult Fill(HttpContext? context, ContentLanguage language, DateOnly weekStart, Func<WeekFillMode, WeekFillMode>? adapt = null, IRecipeQuery? from = null)
    {
        var audience = Party(context, weekStart);
        var source = from ?? recipes;
        var today = audiences.Today();
        var all = extras.GetAll();
        var meals = plan.GetAll();
        var (evaluated, planned) = PlanCandidates.For(
            source, all, audience.Settings, language, meals, weekStart.AddDays(-1), weekStart.AddDays(7));
        var mode = WeekFillMode.For(all, audience.People);

        // With a weekly budget, cheaper first within the same fit, up to the budget (docs/features/budget.md point 8).
        var paid = prices.Counted();
        var budget = prices.Budget is { } amount
            ? PlanCost.FillBudget(amount, PlanCost.Week(meals, weekStart, today, source, language, audiences, extras, paid),
                source, language, day => audiences.ForDay(context, day), extras, paid)
            : null;
        // The budget is set by hand and the dice are chance: there taste only keeps disliked dishes for last.
        var wishes = new WeekFillTaste(taste.For(audience), all, weekStart, favourites: budget is null && adapt is null);
        return WeekFill.Fill(evaluated, all, meals, weekStart, today, planned, adapt is null ? mode : adapt(mode), budget, wishes);
    }

    /// <summary>
    /// The finished week shown before the usual shopping day (<see cref="ShoppingDay"/>); null when it
    /// is not the time, or the week is planned already.
    /// </summary>
    public WeekProposal? Proposal(HttpContext? context, ContentLanguage language, IRecipeQuery? from = null)
    {
        var today = audiences.Today();
        if (ShoppingDay.WeekToPlan(ShoppingDay.Usual(walks.TickTimes().Select(audiences.LocalDate), today), today) is not { } week
            || WeekFill.OpenEvenings(plan.GetAll(), week, today).Count < MinProposal)
        {
            return null;
        }

        var dishes = Fill(context, language, week, from: from).Picks;
        return dishes.Count < MinProposal ? null : new WeekProposal(week, dishes);
    }
}

/// <summary>Dishes proposed for the open evenings of a week; nothing is planned yet.</summary>
/// <param name="WeekStart">Monday of the week.</param>
/// <param name="Dishes">One dish per open evening, in day order.</param>
public sealed record WeekProposal(DateOnly WeekStart, IReadOnlyList<(DateOnly Day, RecipeListItem Recipe)> Dishes);
