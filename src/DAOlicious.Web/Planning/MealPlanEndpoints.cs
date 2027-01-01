using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Pwa;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Planning;

/// <summary>
/// Form posts of the week plan (static SSR, antiforgery-validated by <c>UseAntiforgery()</c>).
/// Planning stores only ids and the "Today for" key; putting the week on the shopping list
/// reads stored flags and compares them with each meal's party, like a single recipe.
/// </summary>
public static class MealPlanEndpoints
{
    /// <summary>Page of the week plan.</summary>
    public const string PagePath = "/week";

    /// <summary>Query parameter with the Monday of the shown week.</summary>
    public const string WeekParam = "from";

    /// <summary>Cookie with the day and meal being filled from the week ("pick a recipe for Tuesday").</summary>
    public const string PickCookie = "dao-plan";

    /// <summary>Query parameter on the recipe page after planning it.</summary>
    public const string PlannedParam = "planned";

    /// <summary>Query parameter on the recipe page when the chosen day was full: that day.</summary>
    public const string DayFullParam = "day-full";

    /// <summary>Query parameter on the week after moving a dish: the new day when moved, "voll" when that day was full.</summary>
    public const string MovedParam = "moved";

    /// <summary>Query parameter on the week after "Fill the week": how many dinners were planned.</summary>
    public const string FilledParam = "filled";

    /// <summary>"Fill the week" stopped at the weekly budget and left evenings open.</summary>
    public const string BudgetReachedParam = "budget-full";

    /// <summary>Form field that makes the fill a roll of the dice (<see cref="WeekFillMode.DiceValue"/>).</summary>
    public const string ModeParam = "mode";

    /// <summary>How far ahead a recipe can be planned.</summary>
    public const int DaysAhead = PlanDays.Ahead;

    /// <summary>Address of the week that contains <paramref name="day"/>.</summary>
#pragma warning disable CA1055 // relative URL for href attributes and redirects
    public static string WeekUrl(DateOnly day) =>
        $"{PagePath}?{WeekParam}={Iso(MealPlan.WeekStart(day))}";
#pragma warning restore CA1055

    /// <inheritdoc cref="PlanDays.Parse"/>
    public static DateOnly? ParseDay(string? value) =>
        PlanDays.Parse(value);

    /// <summary>Reads a meal by name; null when unknown.</summary>
    public static MealSlot? ParseMeal(string? value) =>
        PlanDays.ParseMeal(value);

    /// <summary>
    /// The day and meal the household is currently picking a recipe for, if any. A pick for
    /// a day that can no longer be planned (past midnight, too far ahead) counts as none.
    /// </summary>
    public static (DateOnly Day, MealSlot Meal)? Pick(HttpContext? ctx, DateOnly today)
    {
        var parts = (ctx?.Request.Cookies[PickCookie] ?? "").Split('|');
        return parts.Length == 2 && ParseDay(parts[0]) is { } day && ParseMeal(parts[1]) is { } meal && CanPlan(day, today)
            ? (day, meal)
            : null;
    }

    /// <summary>Whether a day can be planned: today up to <see cref="DaysAhead"/> days ahead.</summary>
    public static bool CanPlan(DateOnly day, DateOnly today) => PlanDays.CanPlan(day, today);

    /// <summary>
    /// The day and meal a form posts (<c>day</c>, <c>meal</c>) when that day can still be
    /// planned (<see cref="CanPlan"/>); null when missing, malformed or out of the window.
    /// </summary>
    public static (DateOnly Day, MealSlot Meal)? PlannableSlot(IFormCollection form, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(form);
        return ParseDay(form["day"]) is { } day && ParseMeal(form["meal"]) is { } meal && CanPlan(day, today) ? (day, meal) : null;
    }

    /// <summary>ISO form of a day for URLs and form values ("2026-12-08").</summary>
    public static string Iso(DateOnly day) => PlanDays.Iso(day);

    /// <summary>Remembers for an hour what the next recipe is picked for, and leads to the recipe list.</summary>
    internal static IResult PickOnTheList(HttpContext ctx, string cookie, string value)
    {
        ctx.Response.Cookies.Append(cookie, value, new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Secure = ctx.Request.IsHttps,
            MaxAge = TimeSpan.FromHours(1),
        });
        return Results.LocalRedirect(RecipeListView.Page);
    }

    /// <summary>Maps the week-plan routes.</summary>
    public static IEndpointRouteBuilder MapMealPlanEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapFreezerEndpoints();
        _ = app.MapPlanBudgetEndpoints();
        _ = app.MapOccasionEndpoints();
        _ = app.MapWeekSwapEndpoints();

        // "+" on a day: remember day and meal, then choose the recipe from the list.
        _ = app.MapGet("/week/choose", (HttpContext ctx, string? day, string? meal, AudienceResolver audiences) =>
        {
            ctx.Response.Cookies.Delete(VoteSwap.Cookie); // one pick mode at a time
            if (ParseDay(day) is not { } date || ParseMeal(meal) is not { } slot)
            {
                ctx.Response.Cookies.Delete(PickCookie);
                return Results.LocalRedirect(WeekUrl(audiences.Today()));
            }

            return PickOnTheList(ctx, PickCookie, $"{Iso(date)}|{slot}");
        });

        _ = app.MapPost("/week/plan", (
            IFormCollection form, HttpContext ctx, IRecipeQuery recipes, AudienceResolver audiences, Guests.GuestHost host) =>
        {
            var id = form["recipeId"].ToString();
            var recipe = string.IsNullOrWhiteSpace(id) ? null : recipes.GetById(id, LanguagePreference.Resolve(ctx).Content);
            var today = audiences.Today();
            if (recipe is null)
            {
                return Results.LocalRedirect(WeekUrl(today));
            }

            var recipeUrl = $"/recipe/{Uri.EscapeDataString(recipe.Id)}";
            if (ParseDay(form["day"]) is not { } day || ParseMeal(form["meal"]) is not { } meal || !CanPlan(day, today))
            {
                return Results.LocalRedirect(recipeUrl);
            }

            var added = host.Plan(day, meal, recipe.Id, recipe.Title, audiences.Resolve(ctx).Key, today);
            // Planned from a day's own sheet: the week stays open.
            if (form.ContainsKey(WeekParam))
            {
                return Results.LocalRedirect(added ? WeekUrl(day) : $"{WeekUrl(day)}&{MovedParam}=voll");
            }

            if (!added)
            {
                return Results.LocalRedirect($"{recipeUrl}?{DayFullParam}={Iso(day)}");
            }

            // Picked from the week: back to the week; otherwise stay on the recipe with a notice.
            if (Pick(ctx, today) is not null)
            {
                ctx.Response.Cookies.Delete(PickCookie);
                return Results.LocalRedirect(WeekUrl(day));
            }

            return Results.LocalRedirect($"{recipeUrl}?{PlannedParam}={Iso(day)}");
        });

        // "Plan as leftovers" / "Cook fresh instead" on a meal whose dish is planned the day before.
        _ = app.MapPost("/week/leftovers", (IFormCollection form, AudienceResolver audiences, MealPlanStore plan) =>
        {
            var today = audiences.Today();
            plan.SetLeftovers(form["id"].ToString(), form["reste"] == "1", today);
            return Results.LocalRedirect(WeekUrl(ParseDay(form[WeekParam]) ?? today));
        });

        // Meal prep (docs/features/meal-prep.md): the ticked later days eat from this meal, plus freezer portions.
        _ = app.MapPost("/week/prep", (IFormCollection form, AudienceResolver audiences, MealPlanStore plan) =>
        {
            var today = audiences.Today();
            var days = form["tag"].Select(d => ParseDay(d)).OfType<DateOnly>().ToList();
            var freezer = int.TryParse(form["einfrieren"], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : 0;
            plan.SaveBatch(form["id"].ToString(), days, freezer, today);
            return Results.LocalRedirect(WeekUrl(ParseDay(form[WeekParam]) ?? today));
        });

        _ = app.MapPost("/week/remove", (IFormCollection form, HttpContext ctx, AudienceResolver audiences, MealPlanStore plan) =>
        {
            var today = audiences.Today();
            var id = form["id"].ToString();
            var stored = RemovedState.Apply(form, () => plan.Remove(id, today), () => plan.Restore(id, today));
            return InstantResults.Done(ctx.Request, stored, Results.LocalRedirect(WeekUrl(ParseDay(form[WeekParam]) ?? today)));
        });

        // "Move" on a planned dish: another day and meal; party, leftovers mark and fresh lines follow.
        _ = app.MapPost("/week/move", (IFormCollection form, AudienceResolver audiences, Guests.GuestHost host, ShoppingListStore list) =>
        {
            var today = audiences.Today();
            var back = WeekUrl(ParseDay(form[WeekParam]) ?? today);
            if (ParseDay(form["day"]) is not { } day || ParseMeal(form["meal"]) is not { } meal || !CanPlan(day, today))
            {
                return Results.LocalRedirect(back);
            }

            var move = Move(host, list, form["id"].ToString(), day, meal, today);
            return Results.LocalRedirect(move.Result switch
            {
                PlanMoveResult.Full => $"{back}&{MovedParam}=voll",
                PlanMoveResult.Moved => $"{WeekUrl(day)}&{MovedParam}={Iso(day)}",
                PlanMoveResult.NotFound or _ => back,
            });
        });

        // "Fill the week" (docs/features/week-fill.md): a fitting dinner for every open evening, for the party under "Today for".
        _ = app.MapPost("/week/fill", (
            IFormCollection form, HttpContext ctx, IRecipeQuery recipes, AudienceResolver audiences,
            MealPlanStore plan, Guests.GuestHost host, RecipeExtrasStore extras, Shopping.Currencies.PriceBook prices, HouseholdTaste taste) =>
        {
            var today = audiences.Today();
            var weekStart = MealPlan.WeekStart(ParseDay(form[WeekParam]) ?? today);
            var audience = audiences.Resolve(ctx);
            var all = extras.GetAll();
            var meals = plan.GetAll();
            var (evaluated, planned) = PlanCandidates.For(
                recipes, all, audience.Settings, LanguagePreference.Resolve(ctx).Content, meals, weekStart.AddDays(-1), weekStart.AddDays(7));

            var dice = WeekFillMode.IsDice(form[ModeParam]);
            var mode = WeekFillMode.For(all, audience.People);
            mode = dice ? mode.Rolled(form[WeekFillMode.RollField]) : mode;
            // With a weekly budget, cheaper first within the same fit, up to the budget (docs/features/budget.md point 8).
            var language = LanguagePreference.Resolve(ctx).Content;
            var paid = prices.Counted();
            var budget = prices.Budget is { } amount
                ? PlanCost.FillBudget(amount, PlanCost.Week(meals, weekStart, today, recipes, language, audiences, extras, paid),
                    recipes, language, audience, extras, paid)
                : null;
            // The budget is set by hand and the dice are chance: there taste only keeps disliked dishes for last.
            var wishes = new WeekFillTaste(taste.For(audience), all, weekStart, favourites: budget is null && !dice);
            var result = WeekFill.Fill(evaluated, all, meals, weekStart, today, planned, mode, budget, wishes);
            var filled = (dice ? result.Picks.Take(1) : result.Picks).Count(s => host.Plan(s.Day, MealSlot.Dinner, s.Recipe.Id, s.Recipe.Title, audience.Key, today));
            var budgetQuery = result.StoppedAtBudget && !(dice && filled > 0) ? $"&{BudgetReachedParam}=1" : string.Empty;
            return Results.LocalRedirect($"{WeekUrl(weekStart)}&{FilledParam}={filled}{budgetQuery}");
        });

        // The rest of the shown week (from today) onto the shopping list, each meal for its party.
        _ = app.MapPost("/week/shopping", (
            IFormCollection form, HttpContext ctx, IRecipeQuery recipes, AudienceResolver audiences,
            MealPlanStore plan, ShoppingListStore list, RecipeExtrasStore extras, TimeProvider time) =>
        {
            var today = audiences.Today();
            var weekStart = MealPlan.WeekStart(ParseDay(form[WeekParam]) ?? today);
            var meals = Upcoming(plan.GetAll(), weekStart, today, recipes, LanguagePreference.Resolve(ctx).Content, audiences);
            var byRecipe = MealPlan.ShoppingEntries(meals, StoreText.NewId, id => extras.Get(id).Servings);
            _ = ctx.RequestServices.CurrentHousehold().Record(
                HistorySource.WeekOnList,
                time.GetUtcNow(),
                () =>
                {
                    foreach (var (recipeId, entries) in byRecipe)
                    {
                        list.SetRecipe(recipeId, entries, $"week:{Iso(weekStart)}");
                    }
                },
                Accounts.SignedIn.Account(ctx)?.Name);

            // The list itself shows what came; only when nothing did the week says so.
            return Results.LocalRedirect(byRecipe.Count > 0 ? ShoppingEndpoints.PagePath : $"{WeekUrl(weekStart)}&shopping=0");
        });

        return app;
    }

    /// <summary>Moves a planned dish with its party and guests; lines to buy fresh on the cooking day follow it on the shopping list.</summary>
    internal static PlanMove Move(Guests.GuestHost host, ShoppingListStore list, string? id, DateOnly day, MealSlot meal, DateOnly today)
    {
        var move = host.Move(id, day, meal, today);
        if (move is { Result: PlanMoveResult.Moved, Before: { } before } && before.Day != day)
        {
            list.MoveFreshDay(before.RecipeId, before.Day, day);
        }

        return move;
    }

    /// <summary>
    /// The rest of the week from <paramref name="today"/> as it is shopped for: leftover meals are
    /// bought with their cooking day, which cooks for both parties. Same meals for "Woche auf die
    /// Einkaufsliste" and the week's shopping cost (docs/features/budget.md).
    /// </summary>
    public static IReadOnlyList<PlannedCooking> Upcoming(
        IReadOnlyList<PlannedMeal> all, DateOnly weekStart, DateOnly today, IRecipeQuery recipes, ContentLanguage? language,
        AudienceResolver audiences) =>
        Cookings(MealPlan.InWeek(all, weekStart).Where(m => m.Day >= today && !m.Cooked), all, recipes, language, audiences);

    /// <summary>
    /// What is cooked for the <paramref name="shown"/> meals of the plan, each with its party and
    /// portions; a meal eaten from an earlier cooking counts there. Unknown recipes are left out.
    /// </summary>
    public static IReadOnlyList<PlannedCooking> Cookings(
        IEnumerable<PlannedMeal> shown, IReadOnlyList<PlannedMeal> all, IRecipeQuery recipes, ContentLanguage? language, AudienceResolver audiences) =>
        [.. CookOnce.Cookings(shown, all)
            .Select(c => (Cooking: c, Recipe: recipes.GetById(c.Meal.RecipeId, language)))
            .Where(c => c.Recipe is not null)
            .Select(c => Cooked(c.Recipe!, c.Cooking, audiences))];

    /// <summary>
    /// The party of the cooking day plus everyone eating from the batch; portions for all meals
    /// and the freezer (docs/features/meal-prep.md: one pot, substitutes for the union of the parties). Children
    /// count part of a portion (docs/plans/kids.md), as on the recipe page.
    /// </summary>
    private static PlannedCooking Cooked(RecipeDetail recipe, Cooking cooking, AudienceResolver audiences)
    {
        var meals = cooking.Leftovers.Prepend(cooking.Meal).ToList();
        var parties = meals.ConvertAll(m => audiences.Resolve(m.AudienceKey).People);
        return new PlannedCooking(
            recipe,
            // A person eating from several meals of the batch eats one portion in each.
            [.. parties.SelectMany(p => p).GroupBy(p => p.Id)
                .Select(g => new ShoppingPerson(g.First().Name, g.First().Settings, PortionFactors.Default.For(g.First()) * g.Count()))],
            PortionsFor(meals, cooking.Meal.FreezerPortions, audiences),
            parties.Count + (cooking.Meal.FreezerPortions > 0 ? 1 : 0),
            cooking.Meal.Day);
    }

    /// <summary>
    /// Portions eaten by the parties of <paramref name="meals"/> plus the freezer portions: adults
    /// count one, children by their age band (docs/plans/kids.md). Same count for the shopping list and the
    /// "cook … portions" hint of the week.
    /// </summary>
    public static double PortionsFor(IEnumerable<PlannedMeal> meals, int freezerPortions, AudienceResolver audiences)
    {
        ArgumentNullException.ThrowIfNull(meals);
        ArgumentNullException.ThrowIfNull(audiences);
        return meals.Sum(m => audiences.Resolve(m.AudienceKey).Portions) + Math.Max(0, freezerPortions);
    }
}
