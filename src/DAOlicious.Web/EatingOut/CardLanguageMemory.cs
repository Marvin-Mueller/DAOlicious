using DAOlicious.Web.Security;

namespace DAOlicious.Web.EatingOut;

/// <summary>
/// Remembers the kitchen card's language on this device (wish 14b·): whoever eats out in
/// France picks French once, and the card opens in French next time without the query.
/// A plain preference cookie (<see cref="PreferenceCookie"/>), only for known card languages.
/// </summary>
public static class CardLanguageMemory
{
    /// <summary>Cookie name of the remembered card language code.</summary>
    public const string CookieName = "dao-card-lang";

    /// <summary>
    /// The card language to ask the templates for: the one in the link if the link names a
    /// known language (and then remembered), else the remembered one, else none (the
    /// templates fall back to the UI language).
    /// </summary>
    /// <param name="ctx">The current request, if any.</param>
    /// <param name="fromLink">The <c>language</c> query value.</param>
    /// <param name="templates">The card languages on offer.</param>
    public static string? Choose(HttpContext? ctx, string? fromLink, AllergyCardTemplates templates)
    {
        ArgumentNullException.ThrowIfNull(templates);
        if (Known(fromLink, templates) is { } chosen)
        {
            if (ctx?.Response.HasStarted == false
                && !string.Equals(ctx.Request.Cookies[CookieName], chosen, StringComparison.Ordinal))
            {
                PreferenceCookie.Append(ctx, CookieName, chosen);
            }

            return chosen;
        }

        return Known(ctx?.Request.Cookies[CookieName], templates);
    }

    private static string? Known(string? code, AllergyCardTemplates templates) =>
        code is not null && templates.Languages.Any(l => string.Equals(l.Code, code, StringComparison.Ordinal))
            ? code
            : null;
}
