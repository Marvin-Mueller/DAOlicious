using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// What was left of a dish (docs/features/after-cooking.md): said on the cooking mode's last
/// screen or later the same evening on the today card. The app finds the place itself: the next
/// day's first free meal, or the freezer when somebody histamine-sensitive eats along, when the
/// portions were cooked for it, or when the next day is full.
/// </summary>
public static class CookLeftovers
{
    /// <summary>Says it later, or changes it.</summary>
    public const string Path = "/recipes/cooked/left";

    /// <summary>Form field with the number of portions.</summary>
    public const string Field = "left";

    /// <summary>Most portions offered as a tap.</summary>
    public const int Offered = 4;

    /// <summary>Maps saying it later.</summary>
    public static IEndpointRouteBuilder MapCookLeftovers(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, (HttpContext ctx, IFormCollection form, TimeProvider time, AudienceResolver audiences) =>
        {
            var services = ctx.RequestServices;
            var household = services.CurrentHousehold();
            household.Cooked.Update(form["id"].ToString(), time.GetUtcNow(), dish =>
            {
                TakeBack(household, dish, audiences.Today());
                return dish with
                {
                    Left = Read(form) is > 0 and var portions
                        ? Store(services, dish, Eaters(dish), portions, freeze: form["freeze"].ToString() == "1")
                        : null,
                };
            });
            return Results.LocalRedirect("/");

            // The people it was cooked for, not whoever the phone that answers is set to.
            ActiveAudience Eaters(CookedDish dish)
            {
                return dish.Party is { Length: > 0 } party ? audiences.Resolve(party) : audiences.Resolve(ctx);
            }
        });
        return app;
    }

    /// <summary>The number of portions a form names; 0 when it names none.</summary>
    public static int Read(IFormCollection form)
    {
        ArgumentNullException.ThrowIfNull(form);
        return int.TryParse(form[Field], out var portions) ? Math.Clamp(portions, 0, MealPrep.MaxFreezerPortions) : 0;
    }

    /// <summary>
    /// Whether a rest of this dish has a place, so nobody is asked for nothing: the freezer ("At home"),
    /// or without that area a free meal the next day.
    /// </summary>
    public static bool HasPlace(IServiceProvider services, string recipeId, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(services);
        var household = services.CurrentHousehold();
        var areas = household.Areas.Get();
        if (areas.Shows(FeatureArea.Shopping) || !areas.Shows(FeatureArea.WeekPlan))
        {
            return areas.Shows(FeatureArea.Shopping);
        }

        var (day, slot) = CookedOn(services.GetRequiredService<AudienceResolver>(), at);
        return CookedLeftovers.Plan(household.MealPlan.GetAll(), new PlannedMeal("", day, slot, recipeId, "", ""), () => "") is not null;
    }

    /// <summary>The planned meal that already names this dish: the one it was cooked for, or the one that eats its rest.</summary>
    public static PlannedMeal? RowOf(CookedDish dish, IReadOnlyList<PlannedMeal> shown, AudienceResolver audiences)
    {
        ArgumentNullException.ThrowIfNull(dish);
        ArgumentNullException.ThrowIfNull(audiences);
        return CookedLeftovers.Of(shown, CookedOn(audiences, dish.At).Day, dish.RecipeId)
            ?? shown.FirstOrDefault(m => dish.Left?.Added.Contains(m.Id) == true);
    }

    /// <summary>Portions cooked today for the freezer on top of what is eaten (week plan, "Vorkochen"), not in there yet.</summary>
    public static int Expected(IServiceProvider services, string recipeId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(services);
        var (day, _) = CookedOn(services.GetRequiredService<AudienceResolver>(), now);
        return CookedLeftovers.Of(services.CurrentHousehold().MealPlan.GetAll(), day, recipeId) is { } meal && Freezer.CanPutIn(meal, day)
            ? meal.FreezerPortions
            : 0;
    }

    /// <summary>Finds a place for the rest and stores it there; null when the household uses neither the plan nor "At home", or it is too late.</summary>
    internal static CookedLeft? Store(IServiceProvider services, CookedDish dish, ActiveAudience audience, int portions, bool freeze)
    {
        var household = services.CurrentHousehold();
        var audiences = services.GetRequiredService<AudienceResolver>();
        var areas = household.Areas.Get();
        var today = audiences.Today();
        var (day, slot) = CookedOn(audiences, dish.At);
        if (day.AddDays(1) < today)
        {
            // A tap that waited offline for days: nobody saw where the rest should go, and by now it is eaten or gone.
            return null;
        }

        var meal = CookedLeftovers.Of(household.MealPlan.GetAll(), day, dish.RecipeId);
        var forFreezer = meal is not null && Freezer.CanPutIn(meal, day);
        var eaters = meal is null ? audience : audiences.Resolve(meal.AudienceKey);
        var histamine = eaters.Settings.Any(s => s.HistamineActive);
        var canFreeze = areas.Shows(FeatureArea.Shopping);
        if (areas.Shows(FeatureArea.WeekPlan) && !(canFreeze && (freeze || histamine || forFreezer))
            && household.MealPlan.PlanLeftovers(new PlannedMeal("", day, slot, dish.RecipeId, dish.Title, audience.Key), today) is { } planned)
        {
            return new CookedLeft(portions, planned.Eaten.Day, planned.Eaten.Meal, [.. planned.Added.Select(m => m.Id)], Histamine: histamine, CookedId: planned.CookedId);
        }

        if (!canFreeze)
        {
            return null;
        }

        var marked = forFreezer ? household.MealPlan.MarkFreezerDone(meal!.Id, m => Freezer.CanPutIn(m, day), today) : null;
        _ = household.Pantry.PutInFreezer(dish.RecipeId, dish.Title, portions, today);
        return new CookedLeft(portions, null, null, [], marked?.Id, histamine);
    }

    /// <summary>Takes the rest out of the plan or the freezer again.</summary>
    internal static void TakeBack(HouseholdStores household, CookedDish dish, DateOnly today)
    {
        if (dish.Left is not { } left)
        {
            return;
        }

        if (left.Frozen)
        {
            _ = household.Pantry.TakeOutOfFreezer(dish.RecipeId, left.Portions);
        }

        if (left.Added.Count > 0 || left.FrozenId is not null || left.CookedId is not null)
        {
            household.MealPlan.TakeBackLeftovers(left.Added, left.FrozenId, left.CookedId, today);
        }
    }

    /// <summary>Day and meal of a cooking: after midnight it still belongs to the evening before.</summary>
    private static (DateOnly Day, MealSlot Slot) CookedOn(AudienceResolver audiences, DateTimeOffset at) =>
        (audiences.LocalDate(at.AddHours(-AudienceResolver.ResetHour)), CookedLeftovers.SlotAt(TimeOnly.FromDateTime(audiences.ToLocal(at))));
}
