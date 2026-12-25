using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Guests;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Security;

namespace DAOlicious.Web.EatingOut;

/// <summary>
/// Makes and ends the links for whoever cooks for the household (docs/features/host-guide.md): both
/// posts need the household's sign-in. Only the host's check is open; it stores no recipe.
/// </summary>
public static class HostGuideEndpoints
{
    /// <summary>Prefix of the host's page.</summary>
    public const string GuidePath = "/host";

    /// <summary>The allergy card, where links are made.</summary>
    public const string CardPath = "/eating-out";

    /// <summary>Makes a link.</summary>
    public const string CreatePath = CardPath + "/host-link";

    /// <summary>Ends a link.</summary>
    public const string EndPath = CreatePath + "/end";

    /// <summary>Query parameter on the card: opens the sheet again.</summary>
    public const string SheetParam = "host";

    /// <summary>Query parameter on the host's page: the food or dish to check.</summary>
    public const string NameParam = "q";

    /// <summary>Query parameter on the host's page: the job that rates a list.</summary>
    public const string ListParam = "list";

    /// <summary>Query parameter on the host's page: why a list was not taken.</summary>
    public const string ProblemParam = "problem";

    /// <summary>Value of <see cref="ProblemParam"/>: the text is too long.</summary>
    public const string TooLong = "long";

    /// <summary>Value of <see cref="ProblemParam"/>: the link has no checks left.</summary>
    public const string UsedUp = "limit";

    /// <summary>Anchor of the field and its answer.</summary>
    public const string CheckAnchor = "check";

    /// <summary>Maps the posts.</summary>
    public static IEndpointRouteBuilder MapHostGuideEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(CreatePath, (IFormCollection form, HttpContext ctx, HostGuideStore links, ProfileStore people, AudienceResolver audiences) =>
        {
            var chosen = Chosen(form, people);
            links.Forget(people.GetAll().Select(p => p.Id));
            if (MealPlanEndpoints.ParseDay(form["day"]) is { } day
                && links.Create(day, [.. chosen.Where(HostGuide.MayBeShown).Select(p => p.Id)], audiences.Today()) is { } token)
            {
                OneTimeSecret.Put(ctx, OneTimeSecret.HostLink, token, CardPath);
            }

            return Results.LocalRedirect(SheetUrl(chosen));
        });

        _ = app.MapPost(EndPath, (IFormCollection form, HostGuideStore links, ProfileStore people) =>
        {
            links.End(form["link"]);
            return Results.LocalRedirect(SheetUrl(Chosen(form, people)));
        });

        _ = app.MapPost($"{GuidePath}/{{token}}/check", async (string token, IFormCollection form, HttpContext ctx, HouseholdRegistry households, AudienceResolver audiences, LoginThrottle throttle, IImportJobScheduler jobs) =>
        {
            GuestEndpoints.NoTrace(ctx);
            var client = LoginThrottle.ClientKey(ctx);
            if (throttle.RetryAfterSeconds(client) is not null)
            {
                return Results.StatusCode(StatusCodes.Status429TooManyRequests);
            }

            if (households.OwnerOfHostLink(token, audiences.Today()) is not var (household, link))
            {
                throttle.RecordFailure(client);
                return Results.LocalRedirect(PageUrl(token));
            }

            // The job and its folder belong to the household behind the link, also for a visitor signed in to another one.
            HouseholdRegistry.Pin(ctx, household);
            var text = form["text"].ToString().Trim();
            if (text.Length == 0)
            {
                return Results.LocalRedirect(CheckUrl(token));
            }

            var isName = HostCheck.IsName(text);
            if (isName && (!HostCheck.IsSingleWord(text) || IsKnown(text, ctx, HostGuide.PeopleOf(link, household.People) ?? [])))
            {
                return Results.LocalRedirect(CheckUrl(token, (NameParam, text)));
            }

            if (HostCheck.IsTooLong(text))
            {
                return Results.LocalRedirect(CheckUrl(token, (ProblemParam, TooLong)));
            }

            if (!household.HostGuides.TakeCheck(link.Id))
            {
                return Results.LocalRedirect(CheckUrl(token, (ProblemParam, UsedUp)));
            }

            var draft = await household.Drafts.CreateHostListAsync(text, ctx.RequestAborted).ConfigureAwait(false);
            var list = (ListParam, jobs.EnqueueHostList(draft).Id.ToString("N"));
            return Results.LocalRedirect(isName ? CheckUrl(token, (NameParam, text), list) : CheckUrl(token, list));
        }).AllowAnonymous();

        return app;
    }

    private static bool IsKnown(string name, HttpContext ctx, IReadOnlyList<PersonProfile> people) =>
        HostCheck.ForName(name, ctx.RequestServices, HostCheck.TableOf(people, ctx.RequestServices, Texts.For(LanguagePreference.Resolve(ctx)))).Count > 0;

    /// <summary>The people on the card the form was sent from.</summary>
    private static List<PersonProfile> Chosen(IFormCollection form, ProfileStore people) =>
        [.. people.GetAll().Where(p => form["for"].Contains(p.Id))];

#pragma warning disable CA1055 // relative URL for redirects and links
    /// <summary>The host's page for a token.</summary>
    public static string PageUrl(string token) => $"{GuidePath}/{Uri.EscapeDataString(token)}";

    /// <summary>The host's page at its field, with what to answer.</summary>
    private static string CheckUrl(string token, params (string Name, string Value)[] query) =>
        $"{PageUrl(token)}{(query.Length == 0 ? "" : "?")}{string.Join('&', query.Select(q => $"{q.Name}={Uri.EscapeDataString(q.Value)}"))}#{CheckAnchor}";

    /// <summary>The card for these people with the sheet open.</summary>
    private static string SheetUrl(IEnumerable<PersonProfile> people) =>
        $"{CardPath}?{string.Concat(people.Select(p => $"for={Uri.EscapeDataString(p.Id)}&"))}{SheetParam}=1";
#pragma warning restore CA1055
}
