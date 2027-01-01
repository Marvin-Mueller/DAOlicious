using DAOlicious.Data;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Planning;

/// <summary>
/// "Another dish" on a planned meal and taking it back (docs/features/week-fill.md).
/// Antiforgery-validated like every form post of the week plan.
/// </summary>
public static class WeekSwapEndpoints
{
    /// <summary>Route of the form.</summary>
    public const string Path = "/week/swap";

    /// <summary>Form field with the recipe to put back; without it the next fitting dish comes.</summary>
    public const string BackField = "back";

    /// <summary>
    /// The dish the swap brought: a form field beside <see cref="BackField"/> and a query parameter on
    /// the week. The address outlives the swap (reload, back, a second tab), so taking it back counts
    /// only while the meal still has this dish.
    /// </summary>
    public const string CameParam = "came";

    /// <summary>Query parameter on the week: the meal whose dish was exchanged.</summary>
    public const string SwappedParam = "swapped";

    /// <summary>Query parameter on the week: the recipe that was there before; missing when nothing else fitted.</summary>
    public const string InsteadParam = "instead";

    /// <summary>Maps the route.</summary>
    public static IEndpointRouteBuilder MapWeekSwapEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, (
            IFormCollection form, HttpContext ctx, IRecipeQuery recipes, AudienceResolver audiences, MealPlanStore plan, RecipeExtrasStore extras, OccasionStore occasions,
            HouseholdTaste taste) =>
        {
            var today = audiences.Today();
            var meals = plan.GetAll();
            var language = LanguagePreference.Resolve(ctx).Content;
            if (meals.FirstOrDefault(m => m.Id == form["id"]) is not { } meal || meal.Day < today)
            {
                return Results.LocalRedirect(MealPlanEndpoints.WeekUrl(today));
            }

            var week = MealPlanEndpoints.WeekUrl(meal.Day);
            var all = extras.GetAll();
            var tags = RecipeTags.Effective(recipes.GetById(meal.RecipeId, language)?.Tags, all.GetValueOrDefault(meal.RecipeId));
            var canSwap = WeekSwap.CanSwap(meal, CookOnce.CookedIn(meals), occasions.GetAll(), tags, today);
            if (form[BackField].ToString() is { Length: > 0 } back)
            {
                if (canSwap && form[CameParam] == meal.RecipeId && recipes.GetById(back, language) is { } before)
                {
                    _ = plan.Replace(meal.Id, before.Id, before.Title, today);
                }

                return Results.LocalRedirect(week);
            }

            var next = canSwap ? Next(meal) : null;
            var swapped = $"{week}&{SwappedParam}={Uri.EscapeDataString(meal.Id)}";
            return Results.LocalRedirect(next is not null && plan.Replace(meal.Id, next.Id, next.Title, today, swappedAway: true)
                ? $"{swapped}&{InsteadParam}={Uri.EscapeDataString(meal.RecipeId)}&{CameParam}={Uri.EscapeDataString(next.Id)}"
                : swapped);

            // For the meal's own party, which may be another one than "Today for".
            RecipeListItem? Next(PlannedMeal meal)
            {
                var party = audiences.Resolve(meal.AudienceKey);
                var (evaluated, hidden) = PlanCandidates.For(recipes, all, party.Settings, language, meals, meal.Day.AddDays(-1), meal.Day.AddDays(1));
                return WeekSwap.Next(evaluated, hidden, all, meals, meal, WeekFillMode.For(all, party.People),
                    new WeekFillTaste(taste.For(party), all, MealPlan.WeekStart(meal.Day)));
            }
        });

        return app;
    }
}
