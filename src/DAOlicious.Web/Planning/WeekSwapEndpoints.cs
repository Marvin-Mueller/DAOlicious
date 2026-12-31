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

    /// <summary>Query parameter on the week: the meal whose dish was exchanged.</summary>
    public const string SwappedParam = "swapped";

    /// <summary>Query parameter on the week: the recipe that was there before; missing when nothing else fitted.</summary>
    public const string InsteadParam = "instead";

    /// <summary>Maps the route.</summary>
    public static IEndpointRouteBuilder MapWeekSwapEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, (
            IFormCollection form, HttpContext ctx, IRecipeQuery recipes, AudienceResolver audiences, MealPlanStore plan, RecipeExtrasStore extras) =>
        {
            var today = audiences.Today();
            var meals = plan.GetAll();
            var language = LanguagePreference.Resolve(ctx).Content;
            if (meals.FirstOrDefault(m => m.Id == form["id"]) is not { } meal || meal.Day < today)
            {
                return Results.LocalRedirect(MealPlanEndpoints.WeekUrl(today));
            }

            var week = MealPlanEndpoints.WeekUrl(meal.Day);
            if (form[BackField].ToString() is { Length: > 0 } back)
            {
                if (recipes.GetById(back, language) is { } before)
                {
                    _ = plan.Replace(meal.Id, before.Id, before.Title, today);
                }

                return Results.LocalRedirect(week);
            }

            var planned = recipes.GetById(meal.RecipeId, language);
            var all = extras.GetAll();
            var tags = RecipeTags.Effective(planned?.Tags, all.GetValueOrDefault(meal.RecipeId));
            var next = WeekSwap.CanSwap(meal, CookOnce.CookedIn(meals), tags, today) ? Next(meal) : null;
            var swapped = $"{week}&{SwappedParam}={Uri.EscapeDataString(meal.Id)}";
            return Results.LocalRedirect(next is not null && plan.Replace(meal.Id, next.Id, next.Title, today)
                ? $"{swapped}&{InsteadParam}={Uri.EscapeDataString(meal.RecipeId)}"
                : swapped);

            // For the meal's own party, which may be another one than "Today for".
            RecipeListItem? Next(PlannedMeal meal)
            {
                var party = audiences.Resolve(meal.AudienceKey);
                var (evaluated, hidden) = PlanCandidates.For(recipes, all, party.Settings, language, meals, meal.Day.AddDays(-1), meal.Day.AddDays(1));
                return WeekSwap.Next(evaluated, hidden, all, meals, meal, WeekFillMode.For(all, party.People));
            }
        });

        return app;
    }
}
