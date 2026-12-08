using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Planning;

/// <summary>
/// Form posts of the vote on tonight's dish (ADR 0050), shown in the "Today" card on the
/// recipe list. Antiforgery-validated by <c>UseAntiforgery()</c> (every handler reads the
/// form). Candidates and verdicts come from stored flags and the party's settings only; the
/// winner becomes a normal week-plan entry.
/// </summary>
public static class VoteEndpoints
{
    /// <summary>Where every post returns to: the recipe list with the "Today" card.</summary>
    public const string ReturnUrl = "/";

    /// <summary>Query parameter on the list when too few recipes suit the party for a vote.</summary>
    public const string TooFewParam = "wahl";

    /// <summary>Query parameter that picks who votes on this device ("Wer wählt?").</summary>
    public const string VoterParam = "waehlt";

    /// <summary>The meal a vote is for (ADR 0050, decision 1: tonight's dinner).</summary>
    public const MealSlot Meal = MealSlot.Dinner;

    /// <summary>Whether a vote can be offered: a party of two or more and no dinner planned on the day.</summary>
    public static bool CanStart(ActiveAudience party, IReadOnlyList<PlannedMeal> plan, DateOnly day)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(plan);
        return party.People.Count >= 2 && !plan.Any(m => m.Day == day && m.Meal == Meal);
    }

    /// <summary>The people of the vote's party this request may cast ballots for (the diary's rule, ADR 0025).</summary>
    public static IReadOnlyList<PersonProfile> Voters(HttpContext? context, ActiveAudience party)
    {
        ArgumentNullException.ThrowIfNull(party);
        return [.. DiaryAccess.Visible(context, party.People)];
    }

    /// <summary>Maps the vote routes.</summary>
    public static IEndpointRouteBuilder MapVoteEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost("/heute/wahl/starten", (
            IFormCollection form, HttpContext ctx, IRecipeQuery recipes, AudienceResolver audiences,
            MealPlanStore plan, RecipeExtrasStore extras, DishVoteStore votes, TimeProvider clock) =>
        {
            _ = form; // a form parameter makes UseAntiforgery() validate the token
            var today = audiences.Today();
            var party = audiences.Resolve(ctx);
            var meals = plan.GetAll();
            if (!CanStart(party, meals, today) || votes.Find(today, Meal, today) is { IsOpen: true })
            {
                return Results.LocalRedirect(ReturnUrl);
            }

            var all = extras.GetAll();
            var (evaluated, planned) = PlanCandidates.For(
                recipes, all, party.Settings, LanguagePreference.Resolve(ctx).Content, meals, today.AddDays(-1), today.AddDays(1));
            var candidates = VoteSuggest.For(evaluated, all, meals, today, planned);
            if (candidates.Count == 0)
            {
                return Results.LocalRedirect($"{ReturnUrl}?{TooFewParam}=zuwenig");
            }

            _ = votes.Start(today, Meal, party.Key, [.. candidates.Select(c => c.Id)], SignedIn.Account(ctx)?.Id, clock.GetUtcNow(), today);
            return Results.LocalRedirect(ReturnUrl);
        });

        _ = app.MapPost("/heute/wahl/stimme", (
            IFormCollection form, HttpContext ctx, IRecipeQuery recipes, AudienceResolver audiences,
            MealPlanStore plan, DishVoteStore votes, TimeProvider clock) =>
        {
            var today = audiences.Today();
            var vote = votes.Find(today, Meal, today);
            var personId = form["personId"].ToString();
            if (vote is not { IsOpen: true } || vote.Id != form["voteId"].ToString())
            {
                return Results.LocalRedirect(ReturnUrl);
            }

            var party = audiences.Resolve(vote.PartyKey);
            if (!Voters(ctx, party).Any(p => p.Id == personId))
            {
                return Results.LocalRedirect(ReturnUrl);
            }

            var cast = votes.Cast(vote.Id, personId, form["recipeId"].ToString(), today);
            if (cast is not null && VoteCount.IsComplete(cast, party.People.Select(p => p.Id)))
            {
                Decide(cast, party, ctx, recipes, plan, votes, clock, today);
            }

            return Results.LocalRedirect(ReturnUrl);
        });

        _ = app.MapPost("/heute/wahl/entscheiden", (
            IFormCollection form, HttpContext ctx, IRecipeQuery recipes, AudienceResolver audiences,
            MealPlanStore plan, DishVoteStore votes, TimeProvider clock) =>
        {
            var today = audiences.Today();
            if (votes.Find(today, Meal, today) is { IsOpen: true } vote && vote.Id == form["voteId"].ToString())
            {
                Decide(vote, audiences.Resolve(vote.PartyKey), ctx, recipes, plan, votes, clock, today);
            }

            return Results.LocalRedirect(ReturnUrl);
        });

        return app;
    }

    /// <summary>Counts the ballots, ends the vote and plans the winner for the vote's party.</summary>
    private static void Decide(
        DishVote vote, ActiveAudience party, HttpContext ctx, IRecipeQuery recipes,
        MealPlanStore plan, DishVoteStore votes, TimeProvider clock, DateOnly today)
    {
        var language = LanguagePreference.Resolve(ctx).Content;
        var details = vote.Candidates
            .Select(id => recipes.GetById(id, language))
            .OfType<RecipeDetail>()
            .ToDictionary(r => r.Id, StringComparer.Ordinal);
        Verdict? VerdictOf(string id)
        {
            return details.TryGetValue(id, out var r) ? r.EvaluatedFor(party.Settings).Verdict : null;
        }

        if (VoteCount.Winner(vote, [.. party.People.Select(p => p.Id)], VerdictOf) is not { } outcome
            || votes.End(vote.Id, outcome.RecipeId, clock.GetUtcNow(), today) is null)
        {
            return;
        }

        _ = plan.Add(vote.Day, vote.Meal, outcome.RecipeId, details[outcome.RecipeId].Title, vote.PartyKey, today);
    }
}
