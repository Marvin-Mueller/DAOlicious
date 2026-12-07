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
    /// The settings of the first person: the two big switches from the card, the details
    /// (fresh produce, strictness, diet) stay at the defaults and live in the settings.
    /// </summary>
    public static IntoleranceSettings Settings(bool histamine, bool lactose) =>
        IntoleranceSettings.Default with { HistamineActive = histamine, LactoseActive = lactose };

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

            // Only the untouched built-in person is renamed: a second tab or a late post
            // never overwrites a person someone has set up in the meantime.
            if (!string.IsNullOrWhiteSpace(name) && Untouched(people.GetAll()))
            {
                _ = people.Save(
                    ProfileStore.DefaultId,
                    name,
                    Settings(IsOn(form, "histamine"), IsOn(form, "lactose")));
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
