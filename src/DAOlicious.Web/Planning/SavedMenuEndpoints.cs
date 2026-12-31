using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Web.Components.Pages;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Journey;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Planning;

/// <summary>
/// Saved menus on <c>/week/menu</c> (docs/features/menu-booklet.md point 7): keep the shown dishes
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

    /// <summary>Query parameter: the saved menu that was planned.</summary>
    public const string MenuParam = "menu";

    /// <summary>Query parameter: positions of its dishes that could not be planned, separated by commas.</summary>
    public const string MissingParam = "missing";

    /// <summary>Query parameter: why nothing was saved or planned, one of the values below.</summary>
    public const string ProblemParam = "problem";

    /// <summary>The menu has no name.</summary>
    public const string ProblemName = "name";

    /// <summary>The household keeps the most menus already.</summary>
    public const string ProblemFull = "full";

    /// <summary>The menu does not fit into the plan from that day on.</summary>
    public const string ProblemDay = "day";

    /// <summary>Maps the saved-menu routes.</summary>
    public static IEndpointRouteBuilder MapSavedMenuEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(SavePath, (IFormCollection form, SavedMenuStore menus, MealPlanStore plan, OccasionStore occasions, AudienceResolver audiences) =>
        {
            var named = occasions.GetAll();
            var all = plan.GetAll();
            var range = MenuRange.Of(form["occasion"], form["from"], form["to"], null, all, named, audiences.Today());
            if (string.IsNullOrWhiteSpace(form["name"]))
            {
                return Results.LocalRedirect($"{MenuBookletPage.Href(range, form["title"], form[MenuBookletPage.ShowParam], form[MenuBookletPage.DesignParam], form[MenuBookletPage.ToleranceParam], form[MenuDesignEndpoints.JobParam], form[MenuDesignEndpoints.BeforeParam])}&{ProblemParam}={ProblemName}");
            }

            List<PlannedMeal> shown = [.. all.Where(range.Holds)];
            if (menus.Save(form["name"], shown, named) is { } saved)
            {
                return Results.LocalRedirect($"{MenuBookletPage.Href(range, saved.Name, form[MenuBookletPage.ShowParam], form[MenuBookletPage.DesignParam], form[MenuBookletPage.ToleranceParam], form[MenuDesignEndpoints.JobParam], form[MenuDesignEndpoints.BeforeParam])}&{SavedParam}=1");
            }

            // Without dishes the page says so itself.
            return Results.LocalRedirect(MenuBookletPage.Href(range, form["name"], form[MenuBookletPage.ShowParam], form[MenuBookletPage.DesignParam], form[MenuBookletPage.ToleranceParam], form[MenuDesignEndpoints.JobParam], form[MenuDesignEndpoints.BeforeParam]) + (shown.Count > 0 ? $"&{ProblemParam}={ProblemFull}" : ""));
        });

        _ = app.MapPost(PlanPath, (
            IFormCollection form, HttpContext ctx, SavedMenuStore menus, OccasionStore occasions, IRecipeQuery recipes, AudienceResolver audiences, GuestHost host, MealPlanStore plan, RecipeExtrasStore extras) =>
        {
            var today = audiences.Today();
            var id = form["id"].ToString();
            if (menus.GetAll().FirstOrDefault(m => m.Id == id) is not { } menu)
            {
                return Results.LocalRedirect(MenuBookletPage.PagePath);
            }

            if (MealPlanEndpoints.ParseDay(form["day"]) is not { } first || first < today || first > menu.LastStart(today))
            {
                return Results.LocalRedirect($"{MenuBookletPage.PagePath}?{ProblemParam}={ProblemDay}");
            }

            var language = LanguagePreference.Resolve(ctx).Content;
            var party = audiences.Resolve(ctx).Key;
            var trash = extras.DeletedIds();
            var planned = new List<SavedDish>();
            var missing = new List<int>();
            foreach (var (index, dish) in menu.Dishes.Index())
            {
                var day = first.AddDays(dish.Offset);
                if (trash.Contains(dish.RecipeId) || recipes.GetById(dish.RecipeId, language) is not { } recipe
                    || !host.Plan(day, dish.Meal, recipe.Id, recipe.Title, party, today))
                {
                    missing.Add(index);
                    continue;
                }

                // This form names the menu only, so a journey dish in it is taken here.
                JourneyTaking.Take(ctx.RequestServices, recipe.Id);

                // Leftovers of a dish that found no place would attach to whatever else is planned the day before.
                var cooked = planned.Any(d => d.RecipeId == dish.RecipeId && d.Offset == dish.Offset - 1);
                planned.Add(dish);
                if (dish.Leftovers && cooked)
                {
                    plan.SetLeftovers(plan.GetAll().FirstOrDefault(m => m.Day == day && m.Meal == dish.Meal && m.RecipeId == recipe.Id)?.Id, true, today);
                }
            }

            // Only a meal that got a dish of this menu, and one that already has a name keeps it.
            foreach (var occasion in menu.Occasions ?? [])
            {
                var day = first.AddDays(occasion.Offset);
                if (occasions.Find(day, occasion.Meal) is null
                    && planned.Any(d => d.Offset == occasion.Offset && d.Meal == occasion.Meal))
                {
                    _ = occasions.Set(day, occasion.Meal, occasion.Name, occasion.ServeAt, today, occasion.MainGap, occasion.DessertGap);
                }
            }

            return Results.LocalRedirect(string.Create(
                CultureInfo.InvariantCulture,
                $"{MenuBookletPage.Href(new MenuRange(first, first.AddDays(menu.Days - 1)), menu.Name)}&{MenuParam}={Uri.EscapeDataString(menu.Id)}&{PlannedParam}={planned.Count}")
                + (missing.Count > 0 ? $"&{MissingParam}={string.Join(',', missing)}" : ""));
        });

        _ = app.MapPost(DeletePath, (IFormCollection form, SavedMenuStore menus) =>
        {
            menus.Delete(form["id"]);
            return Results.LocalRedirect(MenuBookletPage.PagePath);
        });

        return app;
    }
}
