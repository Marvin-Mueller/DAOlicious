namespace DAOlicious.Web.Pwa;

/// <summary>
/// Answers of the instant actions (ADR 0089, <c>js/instant.js</c>): the page already shows the
/// new state, so a post sent by the script gets an empty <c>204</c> instead of a redirect and a
/// full re-render. A plain form post (no script) keeps its redirect.
/// </summary>
public static class InstantResults
{
    /// <summary>Request header <c>js/instant.js</c> sets on its posts.</summary>
    public const string Header = "X-DAO-Instant";

    /// <summary>True when the post came from <c>js/instant.js</c>.</summary>
    public static bool IsInstant(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Headers[Header] == "1";
    }

    /// <summary>
    /// <c>204</c> for an instant post that stored its change, <c>422</c> for one that stored
    /// nothing (the page then puts the old state back), otherwise <paramref name="plain"/>.
    /// </summary>
    public static IResult Done(HttpRequest request, bool stored, IResult plain) => (IsInstant(request), stored) switch
    {
        (false, _) => plain,
        (true, true) => Results.NoContent(),
        (true, false) => Results.UnprocessableEntity(),
    };
}
