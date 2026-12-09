using DAOlicious.Data;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Planning;

/// <summary>
/// The freezer in the week plan (wish 24c, docs/features/meal-prep.md point 5): a cooked batch puts its freezer
/// portions into the pantry, a day picks a frozen dish instead of a recipe to cook, and that
/// meal takes its party's portions out again. Portions only move when a person says so, never
/// guessed from the plan. Antiforgery-validated like every form post.
/// </summary>
public static class FreezerEndpoints
{
    /// <summary>"Into the freezer" on a cooked batch.</summary>
    public const string PutInPath = "/woche/einfrieren";

    /// <summary>"Taken out" on a meal eaten from the freezer.</summary>
    public const string TakeOutPath = "/woche/auftauen";

    /// <summary>Plans a frozen dish on the day being picked.</summary>
    public const string PlanPath = "/woche/aus-tiefkuehler";

    /// <summary>Maps the freezer routes of the week plan.</summary>
    public static IEndpointRouteBuilder MapFreezerEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(PutInPath, (IFormCollection form, AudienceResolver audiences, MealPlanStore plan, PantryStore pantry) =>
        {
            var today = audiences.Today();
            if (plan.MarkFreezerDone(form["id"].ToString(), m => Freezer.CanPutIn(m, today), today) is { } batch)
            {
                _ = pantry.PutInFreezer(batch.RecipeId, batch.RecipeTitle, batch.FreezerPortions, today);
            }

            return Back(form, today);
        });

        _ = app.MapPost(TakeOutPath, (IFormCollection form, AudienceResolver audiences, MealPlanStore plan, PantryStore pantry) =>
        {
            var today = audiences.Today();
            if (plan.MarkFreezerDone(form["id"].ToString(), m => Freezer.CanTakeOut(m, today), today) is { } meal)
            {
                _ = pantry.TakeOutOfFreezer(meal.RecipeId, Math.Max(1, audiences.Resolve(meal.AudienceKey).People.Count));
            }

            return Back(form, today);
        });

        _ = app.MapPost(PlanPath, (IFormCollection form, HttpContext ctx, AudienceResolver audiences, Guests.GuestHost host, PantryStore pantry) =>
        {
            var today = audiences.Today();
            var dish = pantry.All().FirstOrDefault(p => p.Key == Freezer.Key(form["recipeId"].ToString()));
            if (MealPlanEndpoints.Pick(ctx, today) is not { } pick || dish is null || Freezer.Portions(dish) <= 0)
            {
                return Results.LocalRedirect(MealPlanEndpoints.WeekUrl(today));
            }

            _ = host.Plan(pick.Day, pick.Meal, Freezer.RecipeId(dish)!, dish.Name, audiences.Resolve(ctx).Key, today, fromFreezer: true);
            ctx.Response.Cookies.Delete(MealPlanEndpoints.PickCookie);
            return Results.LocalRedirect(MealPlanEndpoints.WeekUrl(pick.Day));
        });

        return app;
    }

    private static IResult Back(IFormCollection form, DateOnly today) =>
        Results.LocalRedirect(MealPlanEndpoints.WeekUrl(MealPlanEndpoints.ParseDay(form[MealPlanEndpoints.WeekParam]) ?? today));
}
