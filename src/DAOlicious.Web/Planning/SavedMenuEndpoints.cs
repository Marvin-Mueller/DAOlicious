using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Web.Components.Pages;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Planning;

/// <summary>
/// Saved menus on <c>/week/menu</c> (docs/features/menu-booklet.md point 6): keep the shown dishes
/// under a name, plan a saved menu from a day on, delete it. Plain form posts, antiforgery
/// checked by the form binding.
/// </summary>
public static class SavedMenuEndpoints
{
    /// <summary>Route that saves the shown dishes.</summary>
    public const string SavePath = MenuBookletPage.PagePath + "/save";

    /// <summary>Route that plans a saved menu.</summary>
    public const string PlanPath = MenuBookletPage.PagePath + "/plan";

    /// <summary>Route that deletes a saved menu.</summary>
    public const string DeletePath = MenuBookletPage.PagePath + "/delete";

    /// <summary>Query parameter: the menu was saved.</summary>
    public const string SavedParam = "saved";

    /// <summary>Query parameter: how many dishes were planned.</summary>
    public const string PlannedParam = "planned";

    /// <summary>Query parameter: how many dishes could not be planned.</summary>
    public const string MissingParam = "missing";

    /// <summary>Maps the saved-menu routes.</summary>
    public static IEndpointRouteBuilder MapSavedMenuEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(SavePath, (IFormCollection form, SavedMenuStore menus, MealPlanStore plan, OccasionStore occasions, AudienceResolver audiences) =>
        {
            var named = occasions.GetAll();
            var all = plan.GetAll();
            var range = MenuRange.Of(form["occasion"], form["from"], form["to"], null, all, named, audiences.Today());
            var saved = menus.Save(form["name"], [.. all.Where(range.Holds)], named);
            return Results.LocalRedirect(MenuBookletPage.Href(range, saved?.Name) + (saved is null ? "" : $"&{SavedParam}=1"));
        });

        _ = app.MapPost(PlanPath, (
            IFormCollection form, HttpContext ctx, SavedMenuStore menus, OccasionStore occasions, IRecipeQuery recipes, AudienceResolver audiences, GuestHost host, MealPlanStore plan) =>
        {
            var today = audiences.Today();
            var id = form["id"].ToString();
            if (menus.GetAll().FirstOrDefault(m => m.Id == id) is not { } menu
                || MealPlanEndpoints.ParseDay(form["day"]) is not { } first || !MealPlanEndpoints.CanPlan(first, today))
            {
                return Results.LocalRedirect(MenuBookletPage.PagePath);
            }

            var language = LanguagePreference.Resolve(ctx).Content;
            var party = audiences.Resolve(ctx).Key;
            var planned = 0;
            foreach (var dish in menu.Dishes)
            {
                var day = first.AddDays(dish.Offset);
                if (!MealPlanEndpoints.CanPlan(day, today) || recipes.GetById(dish.RecipeId, language) is not { } recipe
                    || !host.Plan(day, dish.Meal, recipe.Id, recipe.Title, party, today))
                {
                    continue;
                }

                planned++;
                if (dish.Leftovers)
                {
                    plan.SetLeftovers(plan.GetAll().FirstOrDefault(m => m.Day == day && m.Meal == dish.Meal && m.RecipeId == recipe.Id)?.Id, true, today);
                }
            }

            // A meal that already has a name keeps it.
            foreach (var occasion in menu.Occasions ?? [])
            {
                var day = first.AddDays(occasion.Offset);
                if (MealPlanEndpoints.CanPlan(day, today) && occasions.Find(day, occasion.Meal) is null
                    && plan.GetAll().Any(m => m.Day == day && m.Meal == occasion.Meal))
                {
                    _ = occasions.Set(day, occasion.Meal, occasion.Name, occasion.ServeAt, today);
                }
            }

            var missing = menu.Dishes.Count - planned;
            return Results.LocalRedirect(string.Create(
                CultureInfo.InvariantCulture,
                $"{MenuBookletPage.Href(new MenuRange(first, first.AddDays(menu.Days - 1)), menu.Name)}&{PlannedParam}={planned}&{MissingParam}={missing}"));
        });

        _ = app.MapPost(DeletePath, (IFormCollection form, SavedMenuStore menus) =>
        {
            menus.Delete(form["id"]);
            return Results.LocalRedirect(MenuBookletPage.PagePath);
        });

        return app;
    }
}
