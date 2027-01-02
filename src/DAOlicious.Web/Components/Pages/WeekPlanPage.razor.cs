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

    [SupplyParameterFromQuery(Name = PlanBudgetEndpoints.SavedParam)] private string? BudgetRaw { get; set; }

    /// <summary>The typed budget was no amount.</summary>
    private bool BudgetInvalid => BudgetRaw == "x";

    private decimal? _budget;

    [SupplyParameterFromQuery(Name = WeekSwapEndpoints.SwappedParam)] private string? SwappedId { get; set; }

    [SupplyParameterFromQuery(Name = WeekSwapEndpoints.InsteadParam)] private string? InsteadId { get; set; }

    [SupplyParameterFromQuery(Name = WeekSwapEndpoints.CameParam)] private string? CameId { get; set; }

    /// <summary>The dish that was exchanged for another one, to say so and to take it back; null when nothing else fitted.</summary>
    private DAOlicious.Data.RecipeDetail? _instead;

    /// <summary>Meals whose dish can be exchanged for another one (<see cref="WeekSwap.CanSwap"/>).</summary>
    private HashSet<string> _swappable = [];

    [SupplyParameterFromQuery(Name = GuestEndpoints.MenuParam)] private string? MenuRaw { get; set; }

    [SupplyParameterFromQuery(Name = Evening.PlannedParam)] private string? EveningEntry { get; set; }

    private int? Filled => int.TryParse(FilledRaw, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : null;

    /// <summary>"Shop" had nothing to put on the list; otherwise it leads to the list itself.</summary>
    private bool NothingToShop => AddedRaw == "0";

    /// <summary>Dishes each day offers to plan with one tap.</summary>
    private IReadOnlyDictionary<DateOnly, IReadOnlyList<RecipeListItem>> _picks = new Dictionary<DateOnly, IReadOnlyList<RecipeListItem>>();

    private DateOnly _today;
    private DateOnly _weekStart;
    private List<ShownMeal> _meals = [];

    /// <summary>Days the meal-prep sheet offers, for each meal that can be cooked ahead.</summary>
    private Dictionary<string, IReadOnlyList<BatchDay>> _batchDays = [];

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
        _meals = [.. ShownMeal.Week(plan, _weekStart, PartyOf, id => recipes.GetById(id, language))
            .Select(m => m.Detail is { } recipe ? m with { Image = RecipeImage.For(recipe.ImagePath, Extras.Get(recipe.Id)) } : m)];
        var cookedIn = CookOnce.CookedIn(plan);
        _batchDays = _meals.Where(m => MealPrep.CanCookAhead(m.Entry, cookedIn, _today))
            .ToDictionary(m => m.Entry.Id, m => MealPrep.Days(m.Entry, plan, _today.AddDays(MealPlanEndpoints.DaysAhead)), StringComparer.Ordinal);
        _loadError = recipes.Failed;
        _upcoming = _meals.Count(m => m.Entry.Day >= _today && m.Verdict is not null && !m.FromLeftovers && !m.Entry.FromFreezer);
        _openEvenings = WeekFill.OpenEvenings(plan, _weekStart, _today).Count;
        // What "Add the week" would buy, priced from the household's own notes (docs/features/budget.md).
        _cost = _upcoming == 0 || _loadError
            ? null
            : PlanCost.Week(plan, _weekStart, _today, recipes, language, Audiences, Extras, Prices.Counted());
        _budget = Prices.Budget;
        _instead = string.IsNullOrEmpty(InsteadId) ? null : recipes.GetById(InsteadId, language);
        _firstMovable = _meals.FirstOrDefault(m => m.Entry.Day >= _today)?.Entry.Id;
        LoadGuests();
        LoadOccasions();
        LoadPicks(recipes, plan, language);
        _proposal = !_loadError && Filler.Proposal(Audiences.Resolve(HttpContext), language, recipes) is { } proposal && proposal.WeekStart == _weekStart ? proposal : null;
        // An empty week has read no recipe until the picks and the proposal.
        _loadError = recipes.Failed;
        _proposal = _loadError ? null : _proposal;
        var occasions = OccasionStore.GetAll();
        _swappable = _loadError ? [] : [.. _meals
            .Where(m => m.Detail is { } dish
                && WeekSwap.CanSwap(m.Entry, cookedIn, occasions, RecipeTags.Effective(dish.Tags, Extras.Get(dish.Id)), _today))
            .Select(m => m.Entry.Id)];
    }

    /// <summary>The finished week before the shopping day, when it is the shown one.</summary>
    private WeekProposal? _proposal;

    private LearnedTaste _taste = LearnedTaste.Nothing;

    private void LoadPicks(FailSafeRecipeQuery recipes, IReadOnlyList<PlannedMeal> plan, ContentLanguage language)
    {
        List<DateOnly> days = [.. MealPlan.Days(_weekStart)
            .Where(d => MealPlanEndpoints.CanPlan(d, _today) && DayPicks.MealFor([.. plan.Where(m => m.Day == d)]) is not null)];
        if (days.Count == 0 || _loadError)
        {
            return;
        }

        var party = Audiences.Resolve(HttpContext);
        _taste = Taste.For(party);
        var extras = Extras.GetAll();
        var (evaluated, planned) = PlanCandidates.For(recipes, extras, party.Settings, language, plan, _weekStart.AddDays(-1), _weekStart.AddDays(7));
        _picks = DayPicks.For(evaluated, planned, extras, plan, days, WeekFillMode.For(extras, party.People, toChoose: true), _taste);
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
    private string? CourseLabel(PlannedMeal entry) =>
        _occasions.FirstOrDefault(o => o.Courses.ContainsKey(entry.Id)) is { } view ? PlanOccasionText.Course(view.Courses[entry.Id], T) : null;

    /// <summary>Guests of this week's meals (docs/features/guests.md); past guests go first, a link just made shows once.</summary>
    private List<GuestInvite> _invites = [];
    private Dictionary<string, IReadOnlyList<PersonProfile>> _guests = [];
    private (DateOnly Day, string Url)? _newLink;

    private void LoadGuests()
    {
        GuestHost.Sweep(GuestInvites, People, Votes, _today);
        _invites = [.. GuestInvites.GetAll().Where(i => i.Day >= _weekStart && i.Day < _weekStart.AddDays(7)).OrderBy(i => i.Day).ThenBy(i => i.Meal)];
        _guests = _invites.ToDictionary(i => i.Id, GuestHost.GuestsOf);
        if (HttpContext is { } ctx
            && OneTimeSecret.Take(ctx, OneTimeSecret.GuestLink, MealPlanEndpoints.PagePath) is { } token
            && GuestInvites.Find(token) is { } made)
        {
            _newLink = (made.Day, AccountEndpoints.Origin(ctx.Request) + GuestEndpoints.PageUrl(token));
        }
    }

    private MealParty PartyOf(string key)
    {
        var party = Audiences.Resolve(key);
        return new(party.People, party.Label);
    }

    /// <summary>Only the shown week that holds today folds its past days; a past week shows all of them.</summary>
    private List<DateOnly> _pastDays = [];

    /// <summary>A sheet or notice about a past day keeps the fold open. Open where a past day still waits: its sheet, a moved meal, a freezer step not yet done.</summary>
    private bool PastOpen => _pastDays.Any(d => SheetDay == MealPlanEndpoints.Iso(d) || MealPlanEndpoints.ParseDay(MovedRaw) == d)
        || _meals.Any(m => m.Entry.Day < _today && (Freezer.CanPutIn(m.Entry, _today) || Freezer.CanTakeOut(m.Entry, _today)));
}
