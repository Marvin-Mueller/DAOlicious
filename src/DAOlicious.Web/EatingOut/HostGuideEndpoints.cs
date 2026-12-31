using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Household;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Security;

namespace DAOlicious.Web.EatingOut;

/// <summary>
/// Makes and ends the links for whoever cooks for the household (docs/features/host-guide.md): both
/// posts need the household's sign-in. What is open to the host: <see cref="HostCheckEndpoints"/>.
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

    /// <summary>Query parameter on the host's page: the folder with the refused text, so it can be shortened.</summary>
    public const string KeptParam = "kept";

    /// <summary>Value of <see cref="ProblemParam"/>: the text is too long.</summary>
    public const string TooLong = "long";

    /// <summary>Value of <see cref="ProblemParam"/>: the steps of a recipe are not read here.</summary>
    public const string WithSteps = "steps";

    /// <summary>Value of <see cref="ProblemParam"/>: the link has no checks left.</summary>
    public const string UsedUp = "limit";

    /// <summary>Value of <see cref="ProblemParam"/>: photos and links are not read (any more).</summary>
    public const string NoReading = "read";

    /// <summary><see cref="ProblemParam"/>: no more photos, links or whole recipes for now; lists still work.</summary>
    public const string ReadingUsedUp = "reads";

    /// <summary>Value of <see cref="ProblemParam"/>: the address cannot be opened.</summary>
    public const string BadLink = "link";

    /// <summary>Query parameter on the host's page: shows the ways to scan.</summary>
    public const string ScanParam = "scan";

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

        return app.MapHostCheckEndpoints();
    }

    /// <summary>The people on the card the form was sent from.</summary>
    private static List<PersonProfile> Chosen(IFormCollection form, ProfileStore people) =>
        [.. people.GetAll().Where(p => form["for"].Contains(p.Id))];

#pragma warning disable CA1055 // relative URL for redirects and links
    /// <summary>The host's page for a token.</summary>
    public static string PageUrl(string token) => $"{GuidePath}/{Uri.EscapeDataString(token)}";

    /// <summary>The host's page at its field, with what to answer.</summary>
    internal static string CheckUrl(string token, params (string Name, string Value)[] query) =>
        $"{PageUrl(token)}{(query.Length == 0 ? "" : "?")}{string.Join('&', query.Select(q => $"{q.Name}={Uri.EscapeDataString(q.Value)}"))}#{CheckAnchor}";

    /// <summary>The card for these people with the sheet open.</summary>
    private static string SheetUrl(IEnumerable<PersonProfile> people) =>
        $"{CardPath}?{string.Concat(people.Select(p => $"for={Uri.EscapeDataString(p.Id)}&"))}{SheetParam}=1";
#pragma warning restore CA1055
}
