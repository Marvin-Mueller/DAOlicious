using DAOlicious.Domain;

namespace DAOlicious.Web.Profiles;

/// <summary>
/// First-visit setup: as long as the only person is the built-in "Standard" with both
/// intolerances, the recipe list asks "What's your name, what don't you tolerate?" in a
/// quiet card (after the "no medical promise" note, before the tour offer). Saving names
/// that person, so the card is gone for everyone; "Later" hides it in this browser only
/// (cookie <c>dao-einrichten</c>). Plain configuration, no recipe data is touched.
/// </summary>
public static class FirstSetup
{
    /// <summary>"spaeter" once this browser put the setup off.</summary>
    public const string Cookie = "dao-einrichten";

    private const string Later = "spaeter";

    /// <summary>True while nobody has set up a person yet: only the untouched built-in profile exists.</summary>
    public static bool Untouched(IReadOnlyList<PersonProfile> people) =>
        people is [{ Id: ProfileStore.DefaultId, Name: ProfileStore.DefaultName }];

    /// <summary>True when the setup card should show in this browser.</summary>
    public static bool Pending(ProfileStore people, HttpContext? ctx)
    {
        ArgumentNullException.ThrowIfNull(people);
        return ctx?.Request.Cookies[Cookie] != Later && Untouched(people.GetAll());
    }

    /// <summary>
    /// The settings after the card: the two big switches from the card on top of what is
    /// stored, so details someone set already (diet, allergies, strictness) survive.
    /// </summary>
    public static IntoleranceSettings Settings(IntoleranceSettings stored, bool histamine, bool lactose)
    {
        ArgumentNullException.ThrowIfNull(stored);
        return stored with { HistamineActive = histamine, LactoseActive = lactose };
    }

    /// <summary>
    /// Maps <c>POST /einrichten</c> (name + two switches, antiforgery-validated by
    /// <c>UseAntiforgery()</c>) and <c>GET /einrichten/spaeter?returnUrl=…</c>.
    /// </summary>
    public static IEndpointRouteBuilder MapFirstSetupEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost("/einrichten", (IFormCollection form, ProfileStore people) =>
        {
            var returnUrl = ProfileEndpoints.SafeReturnUrl(form["returnUrl"].ToString());
            var name = form["name"].ToString();

            // Only the untouched built-in person is renamed, checked and written in one step:
            // a second tab or a late post never overwrites a person set up in the meantime.
            if (!string.IsNullOrWhiteSpace(name))
            {
                var (histamine, lactose) = (IsOn(form, "histamine"), IsOn(form, "lactose"));
                _ = people.SaveIf(Untouched, ProfileStore.DefaultId, name, stored => Settings(stored, histamine, lactose));
            }

            return Results.LocalRedirect(returnUrl);
        });

        _ = app.MapGet("/einrichten/spaeter", (HttpContext ctx, string? returnUrl) =>
        {
            ctx.Response.Cookies.Append(Cookie, Later, new CookieOptions
            {
                HttpOnly = true,
                IsEssential = true,
                SameSite = SameSiteMode.Lax,
                Secure = ctx.Request.IsHttps,
                MaxAge = TimeSpan.FromDays(400),
            });
            return Results.LocalRedirect(ProfileEndpoints.SafeReturnUrl(returnUrl));
        });

        return app;
    }

    private static bool IsOn(IFormCollection form, string key) =>
        string.Equals(form[key].ToString(), "true", StringComparison.OrdinalIgnoreCase);
}
