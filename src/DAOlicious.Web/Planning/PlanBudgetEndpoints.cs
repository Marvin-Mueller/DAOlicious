namespace DAOlicious.Web.Planning;

/// <summary>
/// The household's weekly budget on <c>/week</c> (docs/features/budget.md point 7): one
/// number field in a sheet, "Kein Budget" removes it. Plain form post, antiforgery checked by
/// the form binding.
/// </summary>
public static class PlanBudgetEndpoints
{
    /// <summary>Route of the budget form.</summary>
    public const string Path = "/week/budget";

    /// <summary>Query parameter after saving: <c>1</c> saved, <c>0</c> removed, <c>x</c> not a number.</summary>
    public const string SavedParam = "budget";

    /// <summary>Maps the budget route.</summary>
    public static IEndpointRouteBuilder MapPlanBudgetEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, (IFormCollection form, PlanSettingsStore settings, Shopping.Currencies.PriceBook prices) =>
        {
            var week = MealPlanEndpoints.ParseDay(form[MealPlanEndpoints.WeekParam]) is { } day
                ? MealPlanEndpoints.WeekUrl(day) + "&"
                : MealPlanEndpoints.PagePath + "?";
            if (form.ContainsKey("remove"))
            {
                settings.SetBudget(null);
                return Results.LocalRedirect($"{week}{SavedParam}=0");
            }

            if (PlanSettingsStore.ParseBudget(form["amount"]) is not { } budget)
            {
                return Results.LocalRedirect($"{week}{SavedParam}=x");
            }

            settings.SetBudget(budget, prices.Purse.Own);
            return Results.LocalRedirect($"{week}{SavedParam}=1");
        });

        return app;
    }
}
