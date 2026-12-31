using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// What was left of a dish (docs/features/after-cooking.md): said on the cooking mode's last
/// screen or later the same evening on the today card. The app finds the place itself: the next
/// day's first free meal, or the freezer when somebody histamine-sensitive eats along, when the
/// portions were cooked for it, or when the next day is full. Portions the plan already gives to later
/// meals keep that place.
/// </summary>
public static class CookLeftovers
{
    /// <summary>Says it later, or changes it.</summary>
    public const string Path = "/recipes/cooked/left";

    /// <summary>Form field with the number of portions.</summary>
    public const string Field = "left";

    /// <summary>Most portions offered as a tap.</summary>
    public const int Offered = 4;

    /// <summary>The numbers offered as a tap, from <paramref name="first"/> on; the portions cooked on top are always among them.</summary>
    public static IEnumerable<int> Choices(int first, int expected) =>
        Enumerable.Range(first, Offered + 1 - first).Union(expected >= first ? [expected] : []);

    /// <summary>Maps saying it later.</summary>
    public static IEndpointRouteBuilder MapCookLeftovers(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, (HttpContext ctx, IFormCollection form, TimeProvider time, AudienceResolver audiences) =>
        {
            var services = ctx.RequestServices;
            var household = services.CurrentHousehold();
            _ = household.Cooked.Update(form["id"].ToString(), time.GetUtcNow(), dish =>
            {
                TakeBack(household, dish, audiences.Today());
                return dish with
                {
                    Left = Read(form) is > 0 and var portions
                        ? Store(services, dish, Eaters(dish, audiences, ctx), portions, freeze: form["freeze"].ToString() == "1")
                        : null,
                };
            });
            return Results.LocalRedirect("/");
        });
        return app;
    }

    /// <summary>The people a dish was cooked for, not whoever the phone that answers is set to.</summary>
    public static ActiveAudience Eaters(CookedDish dish, AudienceResolver audiences, HttpContext? context)
    {
        ArgumentNullException.ThrowIfNull(dish);
        ArgumentNullException.ThrowIfNull(audiences);
        return dish.Party is { Length: > 0 } party ? audiences.Resolve(party) : audiences.Resolve(context);
    }

    /// <summary>The number of portions a form names; 0 when it names none.</summary>
    public static int Read(IFormCollection form)
    {
        ArgumentNullException.ThrowIfNull(form);
        return int.TryParse(form[Field], out var portions) ? Math.Clamp(portions, 0, MealPrep.MaxFreezerPortions) : 0;
    }

    /// <summary>
    /// Whether a rest of this dish has a place, so nobody is asked for nothing: the freezer ("At home"),
    /// or without that area a meal in the week plan or the advice to freeze it.
    /// </summary>
    public static bool HasPlace(IServiceProvider services, string recipeId, DateTimeOffset at, ActiveAudience audience)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(audience);
        var household = services.CurrentHousehold();
        var areas = household.Areas.Get();
        if (areas.Shows(FeatureArea.Shopping) || !areas.Shows(FeatureArea.WeekPlan))
        {
            return areas.Shows(FeatureArea.Shopping);
        }

        var audiences = services.GetRequiredService<AudienceResolver>();
        var plan = household.MealPlan.GetAll();
        var (day, slot) = CookedOn(audiences, at);
        var meal = CookedLeftovers.Of(plan, day, recipeId);
        return MustFreeze(meal, day, audience, audiences)
            || CookedLeftovers.Waiting(plan, day, slot, recipeId).Count > 0
            || CookedLeftovers.Plan(plan, new PlannedMeal("", day, slot, recipeId, "", ""), () => "") is not null;
    }

    /// <summary>The planned meal that already names this dish: the one it was cooked for, or the one that eats its rest.</summary>
    public static PlannedMeal? RowOf(CookedDish dish, IReadOnlyList<PlannedMeal> shown, AudienceResolver audiences)
    {
        ArgumentNullException.ThrowIfNull(dish);
        ArgumentNullException.ThrowIfNull(audiences);
        return CookedLeftovers.Of(shown, CookedOn(audiences, dish.At).Day, dish.RecipeId)
            ?? shown.FirstOrDefault(m => dish.Left?.Added.Contains(m.Id) == true);
    }

    /// <summary>
    /// Portions cooked today on top of what is eaten (week plan, "Vorkochen"): for later meals, and for the
    /// freezer when they are not in there yet.
    /// </summary>
    public static int Expected(IServiceProvider services, string recipeId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(services);
        var household = services.CurrentHousehold();
        var audiences = services.GetRequiredService<AudienceResolver>();
        var plan = household.MealPlan.GetAll();
        var (day, slot) = CookedOn(audiences, now);
        var waiting = household.Areas.Get().Shows(FeatureArea.WeekPlan) ? CookedLeftovers.Waiting(plan, day, slot, recipeId) : [];
        return Waiting(waiting, int.MaxValue, audiences).Sum(w => w.Portions)
            + (CookedLeftovers.Of(plan, day, recipeId) is { } meal && Freezer.CanPutIn(meal, day) ? meal.FreezerPortions : 0);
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

        var plan = household.MealPlan.GetAll();
        var meal = CookedLeftovers.Of(plan, day, dish.RecipeId);
        var histamine = Sensitive(meal, audience, audiences);
        freeze |= MustFreeze(meal, day, audience, audiences);
        var usesPlan = areas.Shows(FeatureArea.WeekPlan);
        var waiting = usesPlan ? Waiting(CookedLeftovers.Waiting(plan, day, slot, dish.RecipeId), portions, audiences) : [];

        // It was cooked, whatever happens to the rest: the meals that wait for it buy nothing.
        var cookedId = waiting.Count > 0 && CookedLeftovers.BatchOf(plan, day, dish.RecipeId) is { } batch && household.MealPlan.MarkCooked(batch.Id, today)
            ? batch.Id
            : null;
        var spare = portions - waiting.Sum(w => w.Portions);
        if (spare == 0)
        {
            return new CookedLeft(0, null, null, [], CookedId: cookedId, Waiting: waiting);
        }

        if (usesPlan && !freeze
            && household.MealPlan.PlanLeftovers(new PlannedMeal("", day, slot, dish.RecipeId, dish.Title, audience.Key), today) is { } planned)
        {
            return new CookedLeft(
                spare, planned.Eaten.Day, planned.Eaten.Meal, [.. planned.Added.Select(m => m.Id)], CookedId: cookedId ?? planned.CookedId, Waiting: waiting);
        }

        // Without a list of the freezer the advice still holds; only a rest nobody has to freeze is left alone.
        var keepsList = areas.Shows(FeatureArea.Shopping);
        if (!keepsList && (!usesPlan || (!freeze && waiting.Count == 0)))
        {
            return null;
        }

        var marked = meal is not null && Freezer.CanPutIn(meal, day) ? household.MealPlan.MarkFreezerDone(meal.Id, m => Freezer.CanPutIn(m, day), today) : null;
        if (keepsList)
        {
            _ = household.Pantry.PutInFreezer(dish.RecipeId, dish.Title, spare, today);
        }

        return new CookedLeft(
            spare, null, null, [], marked?.Id, histamine, cookedId, FullDay: usesPlan && !freeze ? day.AddDays(1) : null, AdviceOnly: !keepsList, Waiting: waiting);
    }

    /// <summary>Whether the rest belongs into the freezer: somebody histamine-sensitive eats along, or it was cooked for it.</summary>
    private static bool MustFreeze(PlannedMeal? meal, DateOnly day, ActiveAudience audience, AudienceResolver audiences) =>
        Sensitive(meal, audience, audiences) || (meal is not null && Freezer.CanPutIn(meal, day));

    private static bool Sensitive(PlannedMeal? meal, ActiveAudience audience, AudienceResolver audiences) =>
        (meal is null ? audience : audiences.Resolve(meal.AudienceKey)).Settings.Any(s => s.HistamineActive);

    /// <summary>Shares <paramref name="portions"/> out to the meals that wait for them, the next one first.</summary>
    private static List<WaitingPortions> Waiting(IReadOnlyList<PlannedMeal> meals, int portions, AudienceResolver audiences)
    {
        var shared = new List<WaitingPortions>();
        var given = 0;
        for (var i = 0; i < meals.Count && given < portions; i++)
        {
            // Rounded over all of them, as they were bought: two children's portions may be one.
            var upTo = Math.Min(portions, Portions.ToBuy(MealPlanEndpoints.PortionsFor(meals.Take(i + 1), 0, audiences)));
            if (upTo > given)
            {
                shared.Add(new WaitingPortions(upTo - given, meals[i].Day, meals[i].Meal, Sensitive(meals[i], audiences.Resolve(meals[i].AudienceKey), audiences)));
                given = upTo;
            }
        }

        return shared;
    }

    /// <summary>Takes the rest out of the plan or the freezer again.</summary>
    internal static void TakeBack(HouseholdStores household, CookedDish dish, DateOnly today)
    {
        if (dish.Left is not { } left)
        {
            return;
        }

        if (left is { Frozen: true, AdviceOnly: false })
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
