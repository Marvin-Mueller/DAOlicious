using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Planning;

/// <summary>
/// Form posts of the vote on tonight's dish (docs/features/dish-vote.md), shown in the "Today" card on the
/// start page. Antiforgery-validated by <c>UseAntiforgery()</c> (every handler reads the
/// form). Candidates and verdicts come from stored flags and the party's settings only; the
/// winner becomes a normal week-plan entry.
/// </summary>
public static class VoteEndpoints
{
    /// <summary>Where every post returns to: the start page with the "Today" card.</summary>
    public const string ReturnUrl = "/";

    /// <summary>Query parameter on the list when too few recipes suit the party for a vote.</summary>
    public const string TooFewParam = "vote";

    /// <summary>Value of <see cref="TooFewParam"/> when too few recipes suit the party.</summary>
    public const string TooFew = "zuwenig";

    /// <summary>Value of <see cref="TooFewParam"/> when none of the picked dishes can win any more.</summary>
    public const string NoWinner = "keinsieger";

    /// <summary>Value of <see cref="TooFewParam"/> when dinner was planned elsewhere while the vote ran.</summary>
    public const string AlreadyPlanned = "geplant";

    /// <summary>Query parameter that picks who votes on this device ("Wer wählt?").</summary>
    public const string VoterParam = "voter";

    /// <summary>The meal a vote is for (docs/features/dish-vote.md, decision 1: tonight's dinner).</summary>
    public const MealSlot Meal = MealSlot.Dinner;

    /// <summary>Whether a vote can be offered: a party of two or more and no dinner planned on the day.</summary>
    public static bool CanStart(ActiveAudience party, IReadOnlyList<PlannedMeal> plan, DateOnly day)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(plan);
        return party.People.Count >= 2 && !plan.Any(m => m.Day == day && m.Meal == Meal);
    }

    /// <summary>
    /// The people of the vote's party this request may cast ballots for: their own person and everyone
    /// without an account. A pick is no diary data, so a removed account does not end it.
    /// Guests are never among them: they vote on their own invitation page.
    /// </summary>
    public static IReadOnlyList<PersonProfile> Voters(HttpContext? context, ActiveAudience party)
    {
        ArgumentNullException.ThrowIfNull(party);
        return [.. DiaryAccess.MayActFor(context, party.People).Where(p => p.Guest is null)];
    }

    /// <summary>Maps the vote routes.</summary>
    public static IEndpointRouteBuilder MapVoteEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapVoteSwapEndpoints();

        _ = app.MapPost("/today/vote/start", (
            IFormCollection form, HttpContext ctx, IRecipeQuery recipes, AudienceResolver audiences,
            MealPlanStore plan, RecipeExtrasStore extras, DishVoteStore votes, VoteGuests guests, HouseholdTaste taste, TimeProvider clock) =>
        {
            _ = form; // a form parameter makes UseAntiforgery() validate the token
            var today = audiences.Today();
            // Guests of another meal of today are not at this one.
            var own = audiences.WithoutGuests(audiences.Resolve(ctx));
            // Guests who answered tonight's invitation choose with the household.
            var party = guests.PartyOf(own, today, Meal);
            var meals = plan.GetAll();
            if (!CanStart(party, meals, today) || votes.Find(today, Meal, today) is { IsOpen: true })
            {
                return Results.LocalRedirect(ReturnUrl);
            }

            var all = extras.GetAll();
            var (evaluated, planned) = PlanCandidates.For(
                recipes, all, party.Settings, LanguagePreference.Resolve(ctx).Content, meals, today.AddDays(-1), today.AddDays(1));
            var candidates = VoteSuggest.For(evaluated, all, meals, today, planned, taste.For(party));
            if (candidates.Count == 0)
            {
                return Results.LocalRedirect($"{ReturnUrl}?{TooFewParam}={TooFew}");
            }

            _ = votes.Start(today, Meal, own.Key, [.. candidates.Select(c => c.Id)], SignedIn.Account(ctx)?.Id, clock.GetUtcNow(), today);
            return Results.LocalRedirect(ReturnUrl);
        });

        _ = app.MapPost("/today/vote/cast", (
            IFormCollection form, HttpContext ctx, IRecipeQuery recipes, AudienceResolver audiences,
            MealPlanStore plan, DishVoteStore votes, VoteGuests guests, TimeProvider clock) =>
        {
            var today = audiences.Today();
            var vote = votes.Find(today, Meal, today);
            var personId = form["personId"].ToString();
            if (vote is not { IsOpen: true } || vote.Id != form["voteId"].ToString())
            {
                return Results.LocalRedirect(ReturnUrl);
            }

            var party = guests.PartyOf(vote);
            return Voters(ctx, party).Any(p => p.Id == personId)
                ? Redirect(Cast(vote, party, personId, form["recipeId"].ToString(), recipes, plan, votes, guests, clock, today, LanguagePreference.Resolve(ctx).Content))
                : Results.LocalRedirect(ReturnUrl);
        });

        _ = app.MapPost("/today/vote/decide", (
            IFormCollection form, HttpContext ctx, IRecipeQuery recipes, AudienceResolver audiences,
            MealPlanStore plan, DishVoteStore votes, VoteGuests guests, TimeProvider clock) =>
        {
            var today = audiences.Today();
            return votes.Find(today, Meal, today) is { IsOpen: true } vote && vote.Id == form["voteId"].ToString()
                ? Redirect(Decide(vote, guests.PartyOf(vote), recipes, plan, votes, guests, clock, today, LanguagePreference.Resolve(ctx).Content))
                : Results.LocalRedirect(ReturnUrl);
        });

        return app;
    }

    private static IResult Redirect(string? notice) =>
        Results.LocalRedirect(notice is null ? ReturnUrl : $"{ReturnUrl}?{TooFewParam}={notice}");

    /// <summary>Notice of <see cref="Cast"/> when the ballot was not taken (not a candidate that suits the party, or the vote is over).</summary>
    public const string NotCast = "ungezaehlt";

    /// <summary>
    /// One person's ballot (a household person here, a guest on the invitation page): only a
    /// candidate that still suits the whole party takes it (docs/features/dish-vote.md, decision 3); the last
    /// ballot of the party decides. Returns the notice for the page, or null.
    /// </summary>
    public static string? Cast(
        DishVote vote, ActiveAudience party, string personId, string? recipeId, IRecipeQuery recipes,
        MealPlanStore plan, DishVoteStore votes, VoteGuests guests, TimeProvider clock, DateOnly today, ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(vote);
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(votes);
        ArgumentNullException.ThrowIfNull(guests);
        ArgumentNullException.ThrowIfNull(clock);
        var cast = VoteCount.CanWin(recipes.GetById(recipeId ?? "", language)?.EvaluatedFor(party.Settings).Verdict)
            ? votes.Cast(vote.Id, personId, recipeId, today)
            : null;
        return cast switch
        {
            null => NotCast,
            _ when VoteCount.IsComplete(cast, party.People.Select(p => p.Id)) => Decide(cast, party, recipes, plan, votes, guests, clock, today, language),
            _ => null,
        };
    }

    /// <summary>
    /// Counts the ballots inside the store's lock and ends the vote: the winner is planned for
    /// the vote's party first and the vote ends only once it is in the plan. When dinner was
    /// planned elsewhere meanwhile, the vote ends without a dish. When no picked dish can win,
    /// the vote stays open for new picks, or ends when no candidate suits the party any more
    /// (then a new vote can start). Returns the notice for the list, or null.
    /// </summary>
    private static string? Decide(
        DishVote vote, ActiveAudience party, IRecipeQuery recipes,
        MealPlanStore plan, DishVoteStore votes, VoteGuests guests, TimeProvider clock, DateOnly today, ContentLanguage language)
    {
        var details = vote.Candidates
            .Select(id => recipes.GetById(id, language))
            .OfType<RecipeDetail>()
            .ToDictionary(r => r.Id, StringComparer.Ordinal);
        Verdict? VerdictOf(string id)
        {
            return details.TryGetValue(id, out var r) ? r.EvaluatedFor(party.Settings).Verdict : null;
        }

        string? notice = null;
        var ended = votes.End(vote.Id, current =>
        {
            if (plan.GetAll().Any(m => m.Day == current.Day && m.Meal == current.Meal))
            {
                notice = AlreadyPlanned;
                return new VoteSettlement(true, null);
            }

            if (VoteCount.Winner(current, [.. party.People.Select(p => p.Id)], VerdictOf) is not { } outcome)
            {
                notice = NoWinner;
                return new VoteSettlement(!current.Candidates.Any(id => VoteCount.CanWin(VerdictOf(id))), null);
            }

            return new VoteSettlement(
                plan.Add(current.Day, current.Meal, outcome.RecipeId, details[outcome.RecipeId].Title, current.PartyKey, today), outcome);
        }, clock.GetUtcNow(), today);
        if (ended is { Winner: not null })
        {
            // The dish was planned for the household's party; the guests of the meal join it (docs/features/guests.md, decision 4).
            guests.Seat(ended);
        }

        return notice;
    }
}
