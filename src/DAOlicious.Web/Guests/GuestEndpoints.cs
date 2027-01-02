using DAOlicious.Data;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Security;

namespace DAOlicious.Web.Guests;

/// <summary>
/// Guest invitations (docs/features/guests.md): the host makes, shares and ends the link of a meal on the week
/// plan; the guest answers on <c>/guest/{token}</c> without an account. Only the guest
/// posts are open without sign-in; they check the token themselves and are throttled.
/// </summary>
public static class GuestEndpoints
{
    /// <summary>Prefix of the guest's form page.</summary>
    public const string GuestPath = "/guest";

    /// <summary>Query parameter on the week: the day whose guest sheet opens again ("2026-12-12").</summary>
    public const string SheetParam = "guests";

    /// <summary>
    /// Query parameter on the week: the outcome of "Menu for everyone", as
    /// <c>&lt;invite id&gt;.&lt;dishes planned&gt;</c>, or <c>&lt;invite id&gt;.voll</c> when the
    /// meal already had every course. The guest strip of that invitation shows it.
    /// </summary>
    public const string MenuParam = "menu";

    /// <summary>Outcome value of <see cref="MenuParam"/>: the meal already has every course.</summary>
    public const string MenuComplete = "voll";

    /// <summary>Cookie name prefix for the guest's edit secret (one per invitation).</summary>
    public const string EditCookiePrefix = "dao-gast-";

    /// <summary>Maps the guest routes.</summary>
    public static IEndpointRouteBuilder MapGuestEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost("/week/guests/link", (IFormCollection form, HttpContext ctx, GuestInviteStore invites, ProfileStore people, AudienceResolver audiences) =>
        {
            var today = audiences.Today();
            if (MealPlanEndpoints.PlannableSlot(form, today) is not (var day, var meal))
            {
                return Results.LocalRedirect(MealPlanEndpoints.WeekUrl(today));
            }

            var host = people.Find(SignedIn.PersonId(ctx))?.Name ?? "";
            var (_, token) = invites.Open(day, meal, host, LanguagePreference.Resolve(ctx).Code);
            OneTimeSecret.Put(ctx, OneTimeSecret.GuestLink, token, MealPlanEndpoints.PagePath);
            return Results.LocalRedirect(SheetUrl(day));
        });

        _ = app.MapPost("/week/guests/end", (IFormCollection form, GuestInviteStore invites, GuestHost host, AudienceResolver audiences) =>
        {
            if (invites.GetAll().FirstOrDefault(i => i.Id == form["invite"].ToString()) is { } invite)
            {
                host.End(invite);
                return Results.LocalRedirect(MealPlanEndpoints.WeekUrl(invite.Day));
            }

            return Results.LocalRedirect(MealPlanEndpoints.WeekUrl(audiences.Today()));
        });

        _ = app.MapPost("/week/guests/remove", (IFormCollection form, HttpContext ctx, GuestInviteStore invites, GuestHost host, AudienceResolver audiences, EveningRefit menu) =>
        {
            if (invites.GetAll().FirstOrDefault(i => i.Id == form["invite"].ToString()) is { } invite)
            {
                if (host.Remove(invite, form["guest"].ToString()))
                {
                    _ = menu.Run(invite.Day, invite.Meal, LanguagePreference.Resolve(ctx).Content);
                }

                return Results.LocalRedirect(MealPlanEndpoints.WeekUrl(invite.Day));
            }

            return Results.LocalRedirect(MealPlanEndpoints.WeekUrl(audiences.Today()));
        });

        // "Menu for everyone": starter, main and dessert that suit the whole table.
        _ = app.MapPost("/week/guests/menu", (
            IFormCollection form, HttpContext ctx, GuestInviteStore invites, GuestHost host, AudienceResolver audiences,
            IRecipeQuery recipes, MealPlanStore plan, RecipeExtrasStore extras) =>
        {
            var today = audiences.Today();
            if (invites.GetAll().FirstOrDefault(i => i.Id == form["invite"].ToString()) is not { } invite || invite.Day < today)
            {
                return Results.LocalRedirect(MealPlanEndpoints.WeekUrl(today));
            }

            var audience = audiences.Resolve(ctx);
            var own = audience.People.Where(p => p.Guest is null).ToList();
            var ownKey = own.Count == audience.People.Count ? audience.Key : string.Join(',', own.Select(p => p.Id));
            var all = extras.GetAll();
            // Red stays in the list: a planned dish that is Red for the table still fills its course.
            var filter = new RecipeFilter(
                HideRed: false,
                Audience: [.. own.Concat(host.GuestsOf(invite)).Select(p => p.Settings)],
                Language: LanguagePreference.Resolve(ctx).Content);
            IReadOnlyList<RecipeListItem> evaluated = [.. recipes.Query(filter)
                .Where(r => !(all.TryGetValue(r.Id, out var e) && e.DeletedAt is not null))];
            var week = MealPlanEndpoints.WeekUrl(invite.Day);
            var menu = GuestMenu.Suggest(evaluated, all, plan.GetAll(), invite.Day, invite.Meal);
            if (menu.OpenCourses == 0)
            {
                return Results.LocalRedirect($"{week}&{MenuParam}={invite.Id}.{MenuComplete}");
            }

            var planned = menu.Dishes.Count == 0 ? 0 : host.PlanMenu(invite, [.. menu.Dishes.Select(m => (m.Recipe.Id, m.Recipe.Title))], ownKey);
            return planned is { } n
                ? Results.LocalRedirect($"{week}&{MenuParam}={invite.Id}.{n}")
                : Results.LocalRedirect(week); // invitation gone or meal past meanwhile: nothing to report
        });

        // A guest of a past meal who asked to stay: the host keeps them as a person or deletes them now.
        _ = app.MapPost("/profile/guest", (IFormCollection form, HouseholdFolder household, ProfileStore people, DishVoteStore votes) =>
        {
            _ = GuestHost.Decide(household, people, votes, form["id"].ToString(), keep: form["keep"].ToString() == "1");
            return Results.LocalRedirect("/profile#gaeste");
        });

        _ = app.MapPost($"{GuestPath}/{{token}}", (string token, IFormCollection form, HttpContext ctx, GuestInviteStore invites, GuestHost host, LoginThrottle throttle, EveningRefit menu) =>
        {
            NoTrace(ctx);
            var client = LoginThrottle.ClientKey(ctx);
            if (throttle.RetryAfterSeconds(client) is not null)
            {
                return Results.StatusCode(StatusCodes.Status429TooManyRequests);
            }

            if (invites.Lookup(token) is not { } link)
            {
                throttle.RecordFailure(client);
                return Results.LocalRedirect(PageUrl(token));
            }

            var invite = link.Invite;
            var mine = OwnGuest(ctx, invite, host);
            if (!link.Current && mine is null)
            {
                // A replaced link takes no new answers; it only keeps the page of who already answered.
                return Results.LocalRedirect(PageUrl(token));
            }

            var name = form["name"].ToString().Trim();
            if (name.Length == 0 || !string.Equals(form["consent"].ToString(), "true", StringComparison.OrdinalIgnoreCase))
            {
                return Results.LocalRedirect($"{PageUrl(token)}?error=1");
            }

            var secret = mine is null ? GuestInviteStore.NewSecret() : ctx.Request.Cookies[EditCookiePrefix + invite.Id]!;
            var settings = ProfileEndpoints.GuestSettings(form);
            var keep = string.Equals(form["keep"].ToString(), "true", StringComparison.OrdinalIgnoreCase);
            if (host.Answer(invite, mine?.Id, name, settings, ProfileEndpoints.Words(form, "dislikes"), keep, GuestInviteStore.Hash(secret)) is null)
            {
                return Results.LocalRedirect(PageUrl(token));
            }

            _ = menu.Run(invite.Day, invite.Meal, HostLanguage(invite));
            ctx.Response.Cookies.Append(EditCookiePrefix + invite.Id, secret, new CookieOptions
            {
                Path = GuestPath,
                HttpOnly = true,
                Secure = ctx.Request.IsHttps || ctx.Request.Headers["X-Forwarded-Proto"] == "https",
                SameSite = SameSiteMode.Lax,
                MaxAge = TimeSpan.FromDays(GuestInviteStore.MaxDaysAhead + 2),
            });
            return Results.LocalRedirect($"{PageUrl(token)}?thanks=1");
        }).AllowAnonymous();

        // Guests vote too: a ballot on tonight's vote, as the guest this device answered as.
        _ = app.MapPost($"{GuestPath}/{{token}}/vote", (
            string token, IFormCollection form, HttpContext ctx, GuestInviteStore invites, GuestHost host, LoginThrottle throttle,
            AudienceResolver audiences, DishVoteStore votes, VoteGuests guests, IRecipeQuery recipes, MealPlanStore plan, TimeProvider clock) =>
        {
            NoTrace(ctx);
            if (throttle.RetryAfterSeconds(LoginThrottle.ClientKey(ctx)) is not null)
            {
                return Results.StatusCode(StatusCodes.Status429TooManyRequests);
            }

            var today = audiences.Today();
            if (invites.Lookup(token) is not { Invite: var invite } || OwnGuest(ctx, invite, host) is not { } mine
                || votes.Find(invite.Day, invite.Meal, today) is not { IsOpen: true } vote || vote.Id != form["voteId"].ToString())
            {
                return Results.LocalRedirect(PageUrl(token));
            }

            var party = guests.PartyOf(vote);
            var notice = party.Includes(mine.Id)
                ? VoteEndpoints.Cast(vote, party, mine.Id, form["recipeId"].ToString(), recipes, plan, votes, guests, clock, today, LanguagePreference.Resolve(ctx).Content)
                : VoteEndpoints.NotCast;
            return Results.LocalRedirect(notice == VoteEndpoints.NotCast ? $"{PageUrl(token)}?{VoteEndpoints.TooFewParam}={notice}" : PageUrl(token));
        }).AllowAnonymous();

        _ = app.MapPost($"{GuestPath}/{{token}}/withdraw", (string token, IFormCollection _, HttpContext ctx, GuestInviteStore invites, GuestHost host, EveningRefit menu) =>
        {
            NoTrace(ctx);
            if (invites.Lookup(token) is { Invite: var invite } && OwnGuest(ctx, invite, host) is { } mine && host.Remove(invite, mine.Id))
            {
                _ = menu.Run(invite.Day, invite.Meal, HostLanguage(invite));
                ctx.Response.Cookies.Delete(EditCookiePrefix + invite.Id, new CookieOptions { Path = GuestPath });
            }

            return Results.LocalRedirect($"{PageUrl(token)}?back=1");
        }).AllowAnonymous();

        return app;
    }

    /// <summary>The guest this device answered as (edit cookie matches), or null.</summary>
    public static Domain.PersonProfile? OwnGuest(HttpContext ctx, GuestInvite invite, GuestHost host)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(invite);
        ArgumentNullException.ThrowIfNull(host);
        var secret = ctx.Request.Cookies[EditCookiePrefix + invite.Id];
        if (string.IsNullOrEmpty(secret) || secret.Length > 64)
        {
            return null;
        }

        var hash = GuestInviteStore.Hash(secret);
        return host.GuestsOf(invite).FirstOrDefault(g => g.Guest?.EditHash is { } stored
            && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.ASCII.GetBytes(stored), System.Text.Encoding.ASCII.GetBytes(hash)));
    }

    /// <summary>The guest's page for a token.</summary>
#pragma warning disable CA1055 // relative URL for redirects and links
    public static string PageUrl(string token) => $"{GuestPath}/{Uri.EscapeDataString(token)}";

    /// <summary>The week of <paramref name="day"/> with that day's guest sheet open.</summary>
    public static string SheetUrl(DateOnly day) =>
        $"{MealPlanEndpoints.WeekUrl(day)}&{SheetParam}={MealPlanEndpoints.Iso(day)}";
#pragma warning restore CA1055

    /// <summary>Headers of every page and answer behind a private link: not stored, not indexed, no referrer.</summary>
    internal static void NoTrace(HttpContext ctx)
    {
        ctx.Response.Headers.CacheControl = "no-store";
        ctx.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
    }

    /// <summary>The household's language for what a guest's answer changes on its lists: the host's when the link was made.</summary>
    private static ContentLanguage? HostLanguage(GuestInvite invite) => DAOlicious.UI.Localization.UiLanguage.Find(invite.Language)?.Content;
}
