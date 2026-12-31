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

    /// <summary>Most portions taken at once: those for later meals and those for the freezer together.</summary>
    public const int Most = 99;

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
                        ? Store(services, dish, Eaters(dish, audiences, audiences.Resolve(ctx)), portions, freeze: form["freeze"].ToString() == "1")
                        : null,
                };
            });
            return Results.LocalRedirect("/");
        });
        return app;
    }

    /// <summary>The people a dish was cooked for, not whoever the phone that answers is set to.</summary>
    /// <param name="dish">The dish.</param>
    /// <param name="audiences">Resolves the stored party.</param>
    /// <param name="other">Counts for entries that never stored a party.</param>
    public static ActiveAudience Eaters(CookedDish dish, AudienceResolver audiences, ActiveAudience other)
    {
        ArgumentNullException.ThrowIfNull(dish);
        ArgumentNullException.ThrowIfNull(audiences);
        return dish.Party is { Length: > 0 } party ? audiences.Resolve(party) : other;
    }

    /// <summary>The number of portions a form names; 0 when it names none.</summary>
    public static int Read(IFormCollection form)
    {
        ArgumentNullException.ThrowIfNull(form);
        return int.TryParse(form[Field], out var portions) ? Math.Clamp(portions, 0, Most) : 0;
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
        return MustFreeze(CookedLeftovers.Of(plan, day, slot, recipeId), day, Table(audience, plan, day, slot, recipeId, audiences))
            || CookedLeftovers.Waiting(plan, day, slot, recipeId).Count > 0
            || CookedLeftovers.Plan(plan, new PlannedMeal("", day, slot, recipeId, "", ""), () => "", OverOn(day.AddDays(1), audiences)) is not null;
    }

    /// <summary>The planned meal that already names this dish: the one it was cooked for, or the one that eats its rest.</summary>
    public static PlannedMeal? RowOf(CookedDish dish, IReadOnlyList<PlannedMeal> shown, AudienceResolver audiences)
    {
        ArgumentNullException.ThrowIfNull(dish);
        ArgumentNullException.ThrowIfNull(audiences);
        var (day, slot) = CookedOn(audiences, dish.At);
        return CookedLeftovers.Of(shown, day, slot, dish.RecipeId)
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
        var frozen = CookedLeftovers.Of(plan, day, slot, recipeId) is { } meal && Freezer.CanPutIn(meal, day) ? meal.FreezerPortions : 0;
        return Math.Min(Most, Waiting(waiting, Most, audiences).Sum(w => w.Portions) + frozen);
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
        var meal = CookedLeftovers.Of(plan, day, slot, dish.RecipeId);
        var table = Table(audience, plan, day, slot, dish.RecipeId, audiences);
        var histamine = Sensitive(table);
        freeze |= MustFreeze(meal, day, table);
        var usesPlan = areas.Shows(FeatureArea.WeekPlan);
        var waiting = usesPlan ? Waiting(CookedLeftovers.Waiting(plan, day, slot, dish.RecipeId), portions, audiences) : [];

        // It was cooked, whatever happens to the rest: the meals that wait for it buy nothing.
        var cookedId = waiting.Count > 0 && CookedLeftovers.BatchOf(plan, day, slot, dish.RecipeId) is { } batch && household.MealPlan.MarkCooked(batch.Id, today)
            ? batch.Id
            : null;
        var spare = portions - waiting.Sum(w => w.Portions);
        if (spare == 0)
        {
            return new CookedLeft(0, null, null, [], CookedId: cookedId, Waiting: waiting);
        }

        if (usesPlan && !freeze
            && household.MealPlan.PlanLeftovers(new PlannedMeal("", day, slot, dish.RecipeId, dish.Title, table.Key), today, OverOn(day.AddDays(1), audiences)) is { } planned)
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
        FreezerPut? put = null;
        if (keepsList)
        {
            var row = household.Pantry.All().FirstOrDefault(p => p.Key == Freezer.Key(dish.RecipeId));
            put = row is null ? new FreezerPut(today) : new FreezerPut(today, Freezer.Portions(row), row.Added);
            _ = household.Pantry.PutInFreezer(dish.RecipeId, dish.Title, spare, today);
        }

        return new CookedLeft(
            spare, null, null, [], marked?.Id, histamine, cookedId, FullDay: usesPlan && !freeze ? day.AddDays(1) : null, AdviceOnly: !keepsList, Waiting: waiting, Put: put);
    }

    /// <summary>Whether the rest belongs into the freezer: somebody histamine-sensitive eats along, or it was cooked for it.</summary>
    private static bool MustFreeze(PlannedMeal? meal, DateOnly day, ActiveAudience table) =>
        Sensitive(table) || (meal is not null && Freezer.CanPutIn(meal, day));

    private static bool Sensitive(ActiveAudience party) => party.Settings.Any(s => s.HistamineActive);

    /// <summary>
    /// Everybody a rest may be for: those it was cooked for and those the plan names for it. The two can differ,
    /// when a phone set to one person cooks what is planned for all, or the other way round.
    /// </summary>
    private static ActiveAudience Table(
        ActiveAudience cookedFor, IReadOnlyList<PlannedMeal> plan, DateOnly day, MealSlot slot, string recipeId, AudienceResolver audiences)
    {
        ActiveAudience[] parties =
        [
            cookedFor,
            .. new[] { CookedLeftovers.Of(plan, day, slot, recipeId), CookedLeftovers.BatchOf(plan, day, slot, recipeId) }
                .OfType<PlannedMeal>().Select(m => audiences.Resolve(m.AudienceKey)),
        ];
        var people = parties.SelectMany(p => p.People).Select(p => p.Id).Distinct(StringComparer.Ordinal).ToList();
        return parties.FirstOrDefault(p => p.People.Count == people.Count) ?? audiences.Resolve(string.Join(',', people));
    }

    /// <summary>Which meals of a day have passed by now; none of a day still to come.</summary>
    private static Func<MealSlot, bool> OverOn(DateOnly day, AudienceResolver audiences)
    {
        var now = audiences.LocalNow();
        return slot => day == DateOnly.FromDateTime(now) && TodayGlance.IsOver(slot, TimeOnly.FromDateTime(now));
    }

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
                shared.Add(new WaitingPortions(upTo - given, meals[i].Day, meals[i].Meal, Sensitive(audiences.Resolve(meals[i].AudienceKey))));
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

        if (left.Put is { } put)
        {
            _ = household.Pantry.TakeBackFromFreezer(dish.RecipeId, left.Portions, put);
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
