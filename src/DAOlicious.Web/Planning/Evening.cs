using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Guests;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Planning;

/// <summary>What a sentence about a meal with guests would set up, shown before anything happens.</summary>
/// <param name="Reading">What the sentence says.</param>
/// <param name="Name">Name of the occasion: the sentence's own word, else the app's word for a visit.</param>
/// <param name="Guests">Guests to ask through the link; null when the sentence gives no number.</param>
/// <param name="Known">People the household keeps who were named; they sit at the table as they are.</param>
public sealed record EveningOffer(EveningReading Reading, string Name, int? Guests, IReadOnlyList<PersonProfile> Known);

/// <summary>
/// An evening from one sentence (docs/plans/evening.md): names the meal, makes the guests' link,
/// plans a menu for the table known so far and puts it on the shopping list, as one history entry.
/// Nothing new is stored for it: the evening is the occasion of a meal slot, its invitation and
/// ordinary planned dishes. Reading is cheap and changes nothing, so a field may ask at every pause.
/// </summary>
public sealed class Evening(
    AudienceResolver audiences, OccasionStore occasions, GuestInviteStore invites, GuestHost host, MealPlanStore plan,
    IRecipeQuery recipes, RecipeExtrasStore extras, ShoppingListStore list, ProfileStore people, FeatureAreaStore areas,
    TimeProvider time, Texts texts, IServiceProvider services)
{
    /// <summary>Form target that sets the evening up; field <see cref="SentenceField"/>.</summary>
    public const string Path = "/evening";

    /// <summary>The sentence, read again by the post: nothing a form could change is trusted.</summary>
    public const string SentenceField = "sentence";

    /// <summary>Query parameter on the week: the history entry of the evening just planned, for its undo.</summary>
    public const string PlannedParam = "evening";

    /// <summary>Guests expected at an occasion who have not answered its invitation yet.</summary>
    public static int Waiting(Occasion? occasion, GuestInvite? invite) =>
        occasion is null ? 0 : Math.Max(0, occasion.Expected - (invite?.Answers.Count ?? 0));

    /// <summary>
    /// The last day that can be planned, when the sentence is about a meal with guests beyond it;
    /// null for every other sentence. "Not understood" and "too far ahead" need different words.
    /// </summary>
    public DateOnly? TooFarFor(string? sentence)
    {
        var today = audiences.Today();
        return Understood(sentence).Reading is { } reading && reading.Day > today.AddDays(MealPlanEndpoints.DaysAhead) ? today.AddDays(MealPlanEndpoints.DaysAhead) : null;
    }

    private (EveningReading? Reading, List<PersonProfile> Kept) Understood(string? sentence)
    {
        var kept = audiences.People.Where(p => p is { Visitor: true, Guest: null }).ToList();
        return (EveningSentence.Read(sentence, texts.Language.BaseLanguage, audiences.LocalNow(), [.. kept.Select(p => (p.Id, p.Name))]), kept);
    }

    /// <summary>Reads a sentence; null unless it plans a meal with guests on a day that can be planned.</summary>
    public EveningOffer? Read(string? sentence, HttpContext? context)
    {
        var (reading, kept) = Understood(sentence);
        if (reading is null || !MealPlanEndpoints.CanPlan(reading.Day, audiences.Today()))
        {
            return null;
        }

        List<PersonProfile> known = [.. kept.Where(p => reading.Known.Contains(p.Id))];
        var table = Own(context).Concat(known).DistinctBy(p => p.Id).Count();
        var guests = reading.Guests ?? (reading.Table is { } whole ? Math.Max(0, whole - table) : (int?)null);
        return new(reading, reading.Occasion ?? texts["Evening.Visit"], guests is { } n ? Math.Min(n, Portions.MaxGuests) : null, known);
    }

    /// <summary>
    /// Sets the evening up and returns the page to show: the week with the guests' link open when
    /// one was made, else the week.
    /// </summary>
    public string Plan(EveningOffer offer, HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(offer);
        ArgumentNullException.ThrowIfNull(context);
        var (day, meal) = (offer.Reading.Day, offer.Reading.Meal);
        var today = audiences.Today();
        var language = LanguagePreference.Resolve(context);
        // A meal the household named itself keeps that name unless the sentence has its own.
        var name = offer.Reading.Occasion is null && occasions.Find(day, meal) is { } named ? named.Name : offer.Name;
        string? token = null;
        var entry = services.CurrentHousehold().Record(
            HistorySource.Evening,
            time.GetUtcNow(),
            () =>
            {
                if (occasions.Set(day, meal, name, offer.Reading.ServeAt, today) is not { } occasion)
                {
                    return;
                }

                if (offer.Guests is { } expected)
                {
                    occasions.Expect(occasion.Id, expected);
                }

                // A link that is open stays as it is: a new one would end the one already sent.
                if (offer.Guests != 0 && invites.For(day, meal) is not { Ended: false })
                {
                    token = invites.Open(day, meal, people.Find(SignedIn.PersonId(context))?.Name ?? "", language.Code).Token;
                }

                PlanMenu(offer, context, language.Content, today);
            },
            SignedIn.Account(context)?.Name,
            name,
            withPlan: true);

        var week = entry is null ? MealPlanEndpoints.WeekUrl(day) : $"{MealPlanEndpoints.WeekUrl(day)}&{PlannedParam}={Uri.EscapeDataString(entry.Id)}";
        if (token is null)
        {
            return week;
        }

        OneTimeSecret.Put(context, OneTimeSecret.GuestLink, token, MealPlanEndpoints.PagePath);
        return $"{week}&{GuestEndpoints.SheetParam}={MealPlanEndpoints.Iso(day)}";
    }

    /// <summary>
    /// Starter, main dish and dessert for the table known so far, each Green or Yellow for all of
    /// them (<see cref="GuestMenu"/>), and their lines for the week's shopping. Guests who answer
    /// later join the dishes like those of any invitation.
    /// </summary>
    private void PlanMenu(EveningOffer offer, HttpContext context, ContentLanguage language, DateOnly today)
    {
        var (day, meal) = (offer.Reading.Day, offer.Reading.Meal);
        List<PersonProfile> table = [.. Own(context).Concat(offer.Known).DistinctBy(p => p.Id)];
        var answered = invites.For(day, meal) is { } invite ? host.GuestsOf(invite) : [];
        var all = extras.GetAll();
        // Red stays in the list: a planned dish that is Red for the table still fills its course.
        var filter = new RecipeFilter(HideRed: false, Audience: [.. table.Concat(answered).Select(p => p.Settings)], Language: language);
        IReadOnlyList<RecipeListItem> evaluated = [.. recipes.Query(filter).Where(r => !(all.TryGetValue(r.Id, out var e) && e.DeletedAt is not null))];
        var menu = GuestMenu.Suggest(evaluated, all, plan.GetAll(), day, meal);
        var key = string.Join(',', table.Select(p => p.Id));
        List<string> planned = [.. menu.Dishes.Where(d => host.Plan(day, meal, d.Recipe.Id, d.Recipe.Title, key, today)).Select(d => d.Recipe.Id)];
        if (planned.Count > 0 && occasions.Find(day, meal) is { } occasion)
        {
            occasions.Choose(occasion.Id, plan.GetAll().Where(m => m.Day == day && m.Meal == meal && planned.Contains(m.RecipeId)).Select(m => m.Id));
        }

        if (!areas.Get().Shows(FeatureArea.Shopping))
        {
            return;
        }

        // Said again with another number: the dishes of this meal already on the list get the new amounts.
        var batch = EveningRefit.Batch(day);
        var listed = list.GetAll().Where(e => e.Batch == batch).Select(e => e.RecipeId).ToHashSet();
        List<string> again = [.. plan.GetAll().Where(m => m.Day == day && m.Meal == meal && m.RecipeId is { } id && listed.Contains(id)).Select(m => m.RecipeId!)];
        if (planned.Count + again.Count > 0)
        {
            _ = EveningRefit.ToList([.. planned.Union(again)], day, today, language, plan, recipes, extras, list, audiences);
        }
    }

    /// <summary>The household's own people at the table under "Today for".</summary>
    private IEnumerable<PersonProfile> Own(HttpContext? context) => audiences.Resolve(context).People.Where(p => p.Guest is null);
}

/// <summary>The route of an evening from one sentence.</summary>
public static class EveningEndpoints
{
    /// <summary>Maps <see cref="Evening.Path"/>.</summary>
    public static IEndpointRouteBuilder MapEveningEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Evening.Path, (IFormCollection form, HttpContext ctx, Evening evening, AudienceResolver audiences) =>
            Results.LocalRedirect(evening.Read(form[Evening.SentenceField], ctx) is { } offer
                ? evening.Plan(offer, ctx)
                : MealPlanEndpoints.WeekUrl(audiences.Today())));
        return app;
    }
}
