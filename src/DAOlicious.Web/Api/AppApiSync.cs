using DAOlicious.Data;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Api;

/// <summary>
/// Shopping list and week plan of the app API (ADR 0037 point 4): read the
/// state, send the outbox, get the fresh state back. The same stores and rules as the web
/// pages; household stores are taken from the request services after the token check.
/// </summary>
internal static class AppApiSync
{
    /// <summary>Most week-plan changes one sync may carry.</summary>
    public const int MaxPlanChanges = 200;

    /// <summary>Maps <c>/shopping-list</c> and <c>/shopping-list/sync</c>.</summary>
    public static RouteGroupBuilder MapAppShopping(this RouteGroupBuilder signedIn)
    {
        _ = signedIn.MapGet("/shopping-list", (HttpContext ctx) => Results.Ok(ShoppingState(ctx.RequestServices)));

        _ = signedIn.MapPost("/shopping-list/sync", (HttpContext ctx, AppShoppingSyncRequest? request) =>
        {
            IReadOnlyList<AppShoppingTick> ticks = request?.Ticks ?? [];
            IReadOnlyList<AppShoppingOwn> own = request?.Own ?? [];
            IReadOnlyList<AppShoppingStaple> staples = request?.Staples ?? [];
            if (request is null || ticks.Count + own.Count + staples.Count > ShoppingSync.MaxChanges)
            {
                return AppApi.BadRequest();
            }

            var services = ctx.RequestServices;
            new ShoppingSync(
                    services.GetRequiredService<ShoppingListStore>(), services.GetRequiredService<OwnEntryDepartment>(),
                    services.GetRequiredService<ShoppingAisleMemory>(), services.GetRequiredService<StapleStore>(),
                    services.GetRequiredService<TimeProvider>())
                .Apply(
                    [.. ticks.Select(t => (t.Key ?? "", t.Done))],
                    [.. own.Select(o => new OfflineOwnLine(o.Id ?? "", o.Name ?? "", o.Department))],
                    AppApi.Device(ctx).Account.Name,
                    [.. staples.Select(s => new OfflineStaple(s.Name ?? "", s.Department, s.On))]);
            return Results.Ok(ShoppingState(services));
        });

        return signedIn;
    }

    /// <summary>Maps <c>/week-plan</c> and <c>/week-plan/sync</c>.</summary>
    public static RouteGroupBuilder MapAppWeekPlan(this RouteGroupBuilder signedIn)
    {
        _ = signedIn.MapGet("/week-plan", (HttpContext ctx) => Results.Ok(PlanState(ctx.RequestServices)));

        _ = signedIn.MapPost("/week-plan/sync", (HttpContext ctx, AppPlanSyncRequest? request) =>
        {
            if (request?.Changes is not { Count: <= MaxPlanChanges } changes)
            {
                return AppApi.BadRequest();
            }

            var services = ctx.RequestServices;
            var plan = services.GetRequiredService<MealPlanStore>();
            var host = services.GetRequiredService<Guests.GuestHost>();
            var audiences = services.GetRequiredService<AudienceResolver>();
            var recipes = services.GetRequiredService<IRecipeQuery>();
            var list = services.GetRequiredService<ShoppingListStore>();
            var me = AppApi.Device(ctx).Account.ProfileId;
            var today = audiences.Today();
            List<int> rejected = [];
            for (var i = 0; i < changes.Count; i++)
            {
                if (!Apply(changes[i], plan, host, audiences, recipes, list, me, today))
                {
                    rejected.Add(i);
                }
            }

            return Results.Ok(new AppPlanSyncResponse(PlanState(services), rejected));
        });

        return signedIn;
    }

    /// <summary>
    /// One plan change with the web page's rules: only days in the planning window, only stored
    /// recipes, at most <see cref="MealPlan.MaxPerDay"/> a day. Removing, marking or moving a meal that
    /// is already gone counts as done, so a replayed outbox does not report it again.
    /// </summary>
    private static bool Apply(AppPlanChange change, MealPlanStore plan, Guests.GuestHost host, AudienceResolver audiences, IRecipeQuery recipes, ShoppingListStore list, string? me, DateOnly today)
    {
        switch (change?.Kind)
        {
            case AppPlanChangeKind.Plan:
                return change is { Day: { } day, Meal: { } meal, RecipeId: { Length: > 0 and <= 100 } id }
                    && Enum.IsDefined(meal)
                    && MealPlanEndpoints.CanPlan(day, today)
                    && recipes.GetById(id) is { } recipe
                    && host.Plan(day, meal, recipe.Id, recipe.Title, audiences.Resolve(change.Party, me).Key, today);
            case AppPlanChangeKind.Remove:
                plan.Remove(change.Id, today);
                return !string.IsNullOrEmpty(change.Id);
            case AppPlanChangeKind.Leftovers:
                plan.SetLeftovers(change.Id, change.Leftovers, today);
                return !string.IsNullOrEmpty(change.Id);
            case AppPlanChangeKind.Move:
                return change is { Id.Length: > 0, Day: { } to, Meal: { } slot }
                    && Enum.IsDefined(slot)
                    && MealPlanEndpoints.CanPlan(to, today)
                    && MealPlanEndpoints.Move(host, list, change.Id, to, slot, today).Result != PlanMoveResult.Full;
            default:
                return false;
        }
    }

    private static AppShoppingListResponse ShoppingState(IServiceProvider services)
    {
        var list = services.GetRequiredService<ShoppingListStore>();
        return new AppShoppingListResponse(list.Version, list.TripMarketId(), services.GetRequiredService<ShoppingListIcons>().Mark(ShoppingList.Merge(list.GetAll())), [.. list.LeftOut().Select(f => f.Name)]);
    }

    private static AppWeekPlanResponse PlanState(IServiceProvider services)
    {
        var today = services.GetRequiredService<AudienceResolver>().Today();
        var meals = services.GetRequiredService<MealPlanStore>().GetAll().OrderBy(m => m.Day).ThenBy(m => m.Meal).ToList();
        return new AppWeekPlanResponse(today, today.AddDays(MealPlanEndpoints.DaysAhead), meals);
    }
}
