using DAOlicious.Web.Accounts;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.EatingOut;

/// <summary>
/// Makes and ends the links for whoever cooks for the household (docs/features/host-guide.md). Both
/// posts need the household's sign-in; the page behind the link (<c>/host/{token}</c>) only reads.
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

    /// <summary>Maps the two posts.</summary>
    public static IEndpointRouteBuilder MapHostGuideEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(CreatePath, (IFormCollection form, HttpContext ctx, HostGuideStore links, ProfileStore people, AudienceResolver audiences) =>
        {
            var chosen = Chosen(form, people);
            if (MealPlanEndpoints.ParseDay(form["day"]) is { } day && links.Create(day, chosen, audiences.Today()) is { } token)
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

        return app;
    }

    /// <summary>The ids the form names that belong to people of this household.</summary>
    private static List<string> Chosen(IFormCollection form, ProfileStore people)
    {
        var known = people.GetAll().Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        return [.. form["for"].OfType<string>().Where(known.Contains).Distinct(StringComparer.Ordinal)];
    }

#pragma warning disable CA1055 // relative URL for redirects and links
    /// <summary>The host's page for a token.</summary>
    public static string PageUrl(string token) => $"{GuidePath}/{Uri.EscapeDataString(token)}";

    /// <summary>The card for these people with the sheet open.</summary>
    private static string SheetUrl(IEnumerable<string> people) =>
        $"{CardPath}?{string.Concat(people.Select(id => $"for={Uri.EscapeDataString(id)}&"))}{SheetParam}=1";
#pragma warning restore CA1055
}
