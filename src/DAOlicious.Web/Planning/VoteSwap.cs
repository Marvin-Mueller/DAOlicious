using DAOlicious.Data;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Planning;

/// <summary>
/// Swapping a candidate of tonight's vote (docs/features/dish-vote.md, decision 3) through a pick
/// mode like the week plan's "+": "Tauschen" on a candidate remembers which one in a cookie,
/// the recipe list says "Wähle ein Gericht für die Wahl", and the recipe page offers
/// "Zur Wahl" instead of planning. The swap clears that candidate's ballots. Only the person
/// who started the vote may swap (anyone, when it was started without accounts).
/// </summary>
public static class VoteSwap
{
    /// <summary>Cookie with the vote and the candidate being replaced ("voteId|recipeId").</summary>
    public const string Cookie = "dao-wahl-tausch";

    /// <summary>Route of the swap: GET starts or cancels the pick mode, POST swaps.</summary>
    public const string Path = "/today/vote/swap";

    /// <summary>Query parameter of <see cref="Path"/> with the candidate to replace.</summary>
    public const string ReplaceParam = "instead";

    /// <summary>Notice on the list when the swap was not taken (vote over, dish does not suit everyone).</summary>
    public const string NotSwapped = "nichtgetauscht";

    /// <summary>Whether this request may swap candidates of <paramref name="vote"/>: the account that started it, or anyone without accounts.</summary>
    public static bool MaySwap(HttpContext? context, DishVote vote)
    {
        ArgumentNullException.ThrowIfNull(vote);
        return vote.IsOpen && SignedIn.Account(context)?.Id == vote.StartedBy;
    }

    /// <summary>
    /// The open vote of today and the candidate this device is replacing, or null when no swap
    /// is under way (no cookie, the vote ended or the candidate is no longer in it).
    /// </summary>
    public static (DishVote Vote, string Replaced)? Active(HttpContext? context, DishVoteStore votes, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(votes);
        var parts = (context?.Request.Cookies[Cookie] ?? "").Split('|');
        return parts.Length == 2
            && votes.Find(today, VoteEndpoints.Meal, today) is { IsOpen: true } vote
            && vote.Id == parts[0]
            && vote.Candidates.Contains(parts[1])
            && MaySwap(context, vote)
            ? (vote, parts[1])
            : null;
    }

    /// <summary>Maps the swap routes.</summary>
    public static IEndpointRouteBuilder MapVoteSwapEndpoints(this IEndpointRouteBuilder app)
    {
        // "Tauschen" on a candidate: remember it, then choose the new dish from the list.
        // Without a candidate (or one that cannot be swapped) it cancels the pick mode.
        _ = app.MapGet(Path, (HttpContext ctx, string? instead, AudienceResolver audiences, DishVoteStore votes) =>
        {
            var today = audiences.Today();
            if (votes.Find(today, VoteEndpoints.Meal, today) is not { IsOpen: true } vote
                || !vote.Candidates.Contains(instead ?? "")
                || !MaySwap(ctx, vote))
            {
                ctx.Response.Cookies.Delete(Cookie);
                return Results.LocalRedirect(VoteEndpoints.ReturnUrl);
            }

            // One pick mode at a time: choosing for the vote ends choosing for a day of the week.
            ctx.Response.Cookies.Delete(MealPlanEndpoints.PickCookie);
            ctx.Response.Cookies.Append(Cookie, $"{vote.Id}|{instead}", new CookieOptions
            {
                HttpOnly = true,
                IsEssential = true,
                SameSite = SameSiteMode.Lax,
                Secure = ctx.Request.IsHttps,
                MaxAge = TimeSpan.FromHours(1),
            });
            return Results.LocalRedirect(VoteEndpoints.ReturnUrl);
        });

        // "Zur Wahl" on the recipe page: the dish replaces the remembered candidate.
        _ = app.MapPost(Path, (
            IFormCollection form, HttpContext ctx, IRecipeQuery recipes, AudienceResolver audiences,
            DishVoteStore votes, VoteGuests guests) =>
        {
            var today = audiences.Today();
            ctx.Response.Cookies.Delete(Cookie);
            if (Active(ctx, votes, today) is not var (vote, replaced))
            {
                return Results.LocalRedirect(VoteEndpoints.ReturnUrl);
            }

            var recipe = recipes.GetById(form["recipeId"].ToString(), LanguagePreference.Resolve(ctx).Content);
            var fits = recipe is not null && VoteCount.CanWin(recipe.EvaluatedFor(guests.PartyOf(vote).Settings).Verdict);
            return fits && votes.Swap(vote.Id, replaced, recipe!.Id, today) is not null
                ? Results.LocalRedirect(VoteEndpoints.ReturnUrl)
                : Results.LocalRedirect($"{VoteEndpoints.ReturnUrl}?{VoteEndpoints.TooFewParam}={NotSwapped}");
        });

        return app;
    }
}
