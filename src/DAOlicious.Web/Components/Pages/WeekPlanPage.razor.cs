using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Components.UI;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;

namespace DAOlicious.Web.Components.Pages;

/// <summary>
/// The week plan's state and loading, apart from the markup so the page stays under the size limit.
/// </summary>
public partial class WeekPlanPage
{
    [CascadingParameter] private HttpContext? HttpContext { get; set; }

    [SupplyParameterFromQuery(Name = MealPlanEndpoints.WeekParam)] private string? WeekRaw { get; set; }

    /// <summary>Bound as string: a malformed value must not fail the page.</summary>
    [SupplyParameterFromQuery(Name = "shopping")] private string? AddedRaw { get; set; }

    [SupplyParameterFromQuery(Name = MealPlanEndpoints.FilledParam)] private string? FilledRaw { get; set; }

    [SupplyParameterFromQuery(Name = MealPlanEndpoints.BudgetReachedParam)] private string? BudgetReachedRaw { get; set; }

    /// <summary>"Fill the week" stopped at the weekly budget (docs/features/budget.md point 8).</summary>
    private bool BudgetReached => BudgetReachedRaw == "1";

    [SupplyParameterFromQuery(Name = GuestEndpoints.SheetParam)] private string? SheetDay { get; set; }

    [SupplyParameterFromQuery(Name = MealPlanEndpoints.MovedParam)] private string? MovedRaw { get; set; }

    /// <summary>A past day picked in the day strip: its fold opens, so the jump lands on a visible day.</summary>
    [SupplyParameterFromQuery(Name = "day")] private string? DayRaw { get; set; }

    [SupplyParameterFromQuery(Name = PlanBudgetEndpoints.SavedParam)] private string? BudgetRaw { get; set; }

    /// <summary>The typed budget was no amount.</summary>
    private bool BudgetInvalid => BudgetRaw == "x";

    private decimal? _budget;

    [SupplyParameterFromQuery(Name = MealPlanEndpoints.ModeParam)] private string? ModeRaw { get; set; }

    /// <summary>The notice is about "Surprise me" (docs/features/surprise-me.md).</summary>
    private bool Surprised => WeekFillMode.IsLiked(ModeRaw);

    /// <summary>"Surprise me" has at least one dish it can plan this week.</summary>
    private bool _canSurprise;

    [SupplyParameterFromQuery(Name = GuestEndpoints.MenuParam)] private string? MenuRaw { get; set; }

    private int? Filled => int.TryParse(FilledRaw, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : null;

    private int? AddedRecipes => int.TryParse(AddedRaw, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : null;

    private sealed record ShownMeal(PlannedMeal Entry, string Title, Verdict? Verdict, TextRef Party, LeftoverRole? Leftover)
    {
        /// <summary>Yellow only because of lines no list knows: "Ungeprüft" (ADR 0074).</summary>
        public bool Uncertain { get; init; }

        /// <summary>Fish and meat to buy on the cooking day (histamine-sensitive party only).</summary>
        public IReadOnlyList<string> Fresh { get; init; } = [];

        /// <summary>Eaten from an earlier cooking (meal prep, docs/features/meal-prep.md).</summary>
        public bool FromLeftovers { get; init; }

        /// <summary>Day of that cooking, when it is not the day before.</summary>
        public DateOnly? CookedOn { get; init; }

        /// <summary>Days the meal-prep sheet offers; null when the meal cannot be cooked ahead.</summary>
        public IReadOnlyList<BatchDay>? BatchDays { get; init; }

        /// <summary>Portions to cook when later meals or the freezer eat from it.</summary>
        public int? CookFor { get; init; }

        /// <summary>The cooking feeds only the next day and no freezer portions.</summary>
        public bool ForTomorrow { get; init; }

        /// <summary>The photo the household sees everywhere else; null without one.</summary>
        public string? Image { get; init; }

        /// <summary>The stored recipe, when it could be read (for an occasion's timeline).</summary>
        public DAOlicious.Data.RecipeDetail? Detail { get; init; }
    }

    private DateOnly _today;
    private DateOnly _weekStart;
    private List<ShownMeal> _meals = [];
    private int _upcoming;
    private int _openEvenings;
    private DAOlicious.Web.Shopping.ShoppingCost? _cost;
    private bool _loadError;

    /// <summary>The first dish that can still move: "Show me" in the news points at its button.</summary>
    private string? _firstMovable;

    protected override void OnParametersSet()
    {
        _today = Audiences.Today();
        _weekStart = MealPlan.WeekStart(MealPlanEndpoints.ParseDay(WeekRaw) ?? _today);
        _pastDays = _weekStart == MealPlan.WeekStart(_today) ? [.. MealPlan.Days(_weekStart).Where(d => d < _today)] : [];
        var language = T.Language.Content;
        // Each meal is evaluated for its own party with the runtime rule only (no scoring).
        // An unreadable recipe DB (missing, locked, broken) keeps the plan with the stored titles.
        var recipes = new FailSafeRecipeQuery(RecipeQuery, Logs.CreateLogger<WeekPlanPage>());
        var plan = Plan.GetAll();
        // Same dish on consecutive days, eaten by someone histamine-sensitive (pairs may span weeks).
        // Batches may reach into the week before, so the whole plan is read.
        var leftovers = Leftovers.Roles(plan, m => Audiences.Resolve(m.AudienceKey).Settings.Any(s => s.HistamineActive));
        var cookedIn = CookOnce.CookedIn(plan);
        _meals = [.. MealPlan.InWeek(plan, _weekStart).Select(entry =>
        {
            var party = Audiences.Resolve(entry.AudienceKey);
            var recipe = recipes.GetById(entry.RecipeId, language);
            var leftover = leftovers.TryGetValue(entry.Id, out var role) ? role : (LeftoverRole?)null;
            var rated = recipe?.EvaluatedFor(party.Settings);
            return recipe is null || rated is null
                ? new ShownMeal(entry, entry.RecipeTitle, null, party.Label, leftover)
                : new ShownMeal(entry, recipe.Title, rated.Verdict, party.Label, leftover)
                {
                    Uncertain = rated.Uncertain,
                    Fresh = party.Settings.Any(p => p.HistamineActive) ? FreshBuying.Items(recipe) : [],
                    Detail = recipe,
                    Image = RecipeImage.For(recipe.ImagePath, Extras.Get(recipe.Id)),
                };
        }).Select(m => WithCookOnce(m, plan, cookedIn))];
        _loadError = recipes.Failed;
        _upcoming = _meals.Count(m => m.Entry.Day >= _today && m.Verdict is not null && !m.FromLeftovers && !m.Entry.FromFreezer);
        _openEvenings = WeekFill.OpenEvenings(plan, _weekStart, _today).Count;
        // What "Add the week" would buy, priced from the household's own notes (docs/features/budget.md).
        _cost = _upcoming == 0 || _loadError
            ? null
            : PlanCost.Week(plan, _weekStart, _today, recipes, language, Audiences, Extras, Prices.All());
        _budget = PlanSettings.Get().WeeklyBudget;
        var audience = Audiences.Resolve(HttpContext);
        _canSurprise = _openEvenings > 0 && !_loadError && CanSurprise(recipes, plan, audience, language);
        _firstMovable = _meals.FirstOrDefault(m => m.Entry.Day >= _today)?.Entry.Id;
        LoadGuests();
        LoadOccasions();
    }

    /// <summary>Occasions of this week (docs/features/occasions.md): name, serving time, course per dish and the timeline.</summary>
    private List<OccasionView> _occasions = [];

    private void LoadOccasions()
    {
        var extras = Extras.GetAll();
        _occasions = [.. OccasionStore.GetAll()
            .Where(o => o.Day >= _weekStart && o.Day < _weekStart.AddDays(7))
            .Select(o => OccasionView.For(o, _meals.Select(m => (m.Entry, m.Title, m.Detail)), extras))];
    }

    /// <summary>An occasion names the meal that already has the most dishes, else the dinner.</summary>
    private static MealSlot OccasionMeal(List<ShownMeal> meals) =>
        meals.Count == 0 ? MealSlot.Dinner : meals.GroupBy(m => m.Entry.Meal).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).First().Key;

    /// <summary>A dish of an occasion shows its course ("Vorspeise") instead of the meal.</summary>
    private string SlotLabel(PlannedMeal entry) =>
        _occasions.FirstOrDefault(o => o.Courses.ContainsKey(entry.Id)) is { } view
            ? PlanOccasionText.Course(view.Courses[entry.Id], T)
            : PlanDates.Meal(entry.Meal, T);

    /// <summary>The list is only queried when some dish has stars from everyone of the party.</summary>
    private bool CanSurprise(FailSafeRecipeQuery recipes, IReadOnlyList<PlannedMeal> plan, ActiveAudience audience, ContentLanguage? language)
    {
        var extras = Extras.GetAll();
        if (!extras.Values.Any(e => RatingSummary.For(e.Ratings, audience.People).LikedByEveryone))
        {
            return false;
        }

        var evaluated = recipes.Query(new RecipeFilter(Audience: audience.Settings, Language: language))
            .Where(r => !(extras.TryGetValue(r.Id, out var e) && e.DeletedAt is not null))
            .ToList();
        return WeekFillMode.Liked(extras, audience.People).CanPlan(evaluated, extras, plan, _weekStart);
    }

    /// <summary>Guests of this week's meals (docs/features/guests.md); past guests go first, a link just made shows once.</summary>
    private List<GuestInvite> _invites = [];
    private Dictionary<string, IReadOnlyList<PersonProfile>> _guests = [];
    private (DateOnly Day, string Url)? _newLink;

    private void LoadGuests()
    {
        GuestHost.Sweep(GuestInvites, People, _today);
        _invites = [.. GuestInvites.GetAll().Where(i => i.Day >= _weekStart && i.Day < _weekStart.AddDays(7)).OrderBy(i => i.Day).ThenBy(i => i.Meal)];
        _guests = _invites.ToDictionary(i => i.Id, GuestHost.GuestsOf);
        if (HttpContext is { } ctx
            && OneTimeSecret.Take(ctx, OneTimeSecret.GuestLink, MealPlanEndpoints.PagePath) is { } token
            && GuestInvites.Find(token) is { } made)
        {
            _newLink = (made.Day, AccountEndpoints.Origin(ctx.Request) + GuestEndpoints.PageUrl(token));
        }
    }

    /// <summary>Meal prep (docs/features/meal-prep.md): eaten from an earlier cooking, or cooking for later meals and the freezer.</summary>
    private ShownMeal WithCookOnce(ShownMeal meal, IReadOnlyList<PlannedMeal> plan, IReadOnlyDictionary<string, PlannedMeal> cookedIn)
    {
        var entry = meal.Entry;
        var fed = plan.Where(l => cookedIn.TryGetValue(l.Id, out var source) && source.Id == entry.Id).ToList();
        var batch = fed.Count > 0 || entry.FreezerPortions > 0;
        var source = cookedIn.GetValueOrDefault(entry.Id);
        return meal with
        {
            FromLeftovers = source is not null,
            CookedOn = source is not null && source.Day != entry.Day.AddDays(-1) ? source.Day : null,
            BatchDays = MealPrep.CanCookAhead(entry, cookedIn, _today) ? MealPrep.Days(entry, plan, _today.AddDays(MealPlanEndpoints.DaysAhead)) : null,
            CookFor = batch ? Portions.ToBuy(MealPlanEndpoints.PortionsFor(fed.Prepend(entry), entry.FreezerPortions, Audiences)) : null,
            ForTomorrow = fed.All(m => m.Day == entry.Day.AddDays(1)),
        };
    }

    /// <summary>A chip in the day strip: a folded past day reloads with its fold open (not every browser opens a details element for an anchor). Full URLs, since the base href is the root.</summary>
    private string StripHref(DateOnly day) =>
        _pastDays.Contains(day)
            ? $"{MealPlanEndpoints.WeekUrl(_weekStart)}&day={MealPlanEndpoints.Iso(day)}#day-{day.DayNumber}"
            : $"{MealPlanEndpoints.WeekUrl(_weekStart)}#day-{day.DayNumber}";

    /// <summary>Fill the day in the natural order: dinner first, then lunch, then breakfast.</summary>
    private static MealSlot DefaultMeal(List<ShownMeal> meals) =>
        new[] { MealSlot.Dinner, MealSlot.Lunch, MealSlot.Breakfast }.FirstOrDefault(s => meals.All(m => m.Entry.Meal != s), MealSlot.Dinner);

    /// <summary>Only the shown week that holds today folds its past days; a past week shows all of them.</summary>
    private List<DateOnly> _pastDays = [];

    /// <summary>A sheet or notice about a past day keeps the fold open. Open where a past day still waits: its sheet, a moved meal, a freezer step not yet done.</summary>
    private bool PastOpen => _pastDays.Any(d => SheetDay == MealPlanEndpoints.Iso(d) || MealPlanEndpoints.ParseDay(MovedRaw) == d || MealPlanEndpoints.ParseDay(DayRaw) == d)
        || _meals.Any(m => m.Entry.Day < _today && (Freezer.CanPutIn(m.Entry, _today) || Freezer.CanTakeOut(m.Entry, _today)));
}
