using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DAOlicious.Data;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Endpoints;

namespace DAOlicious.Web.Pwa;

/// <summary>
/// The data stamp of a request (ADR 0089 point 4): an opaque string that changes when a page
/// rendered for this device could look different. It covers the household's stores with the app
/// version (<see cref="HouseholdStamp"/>), the recipe DB file, who is cooked for today and the
/// day. Pages carry it in <see cref="Header"/> and in the markup, <c>/live</c> streams it.
/// </summary>
public static class DataStamp
{
    /// <summary>Response header with the stamp the answer was made from.</summary>
    public const string Header = "X-DAO-Stamp";

    /// <summary>
    /// On the <c>204</c> of an instant action: the stamp right before it. A page still at this
    /// stamp already shows everything and takes over the new one without a re-render.
    /// </summary>
    public const string BeforeHeader = "X-DAO-Stamp-Before";

    /// <summary>
    /// For how many seconds the stamp can stand at most: a new day changes it without anything
    /// being saved, and a device that was away would not hear of it (<c>wwwroot/sw.js</c>).
    /// </summary>
    public const string SecondsHeader = "X-DAO-Stamp-Seconds";

    /// <summary>
    /// <c>1</c> on a page made for people or guests chosen for today, for a household whose table
    /// changes with the day (<see cref="AudienceResolver.ChangesWithTheDay"/>) or that is settling in, else <c>0</c>. The choice ends with the day, so the service worker never opens
    /// such a copy on a later one: its verdicts are for other people, or parts are missing. Always sent, so that a copy from before this header is recognised as one.
    /// </summary>
    public const string DayChoiceHeader = "X-DAO-Day-Choice";

    private static readonly object PageKey = new();

    /// <summary>The stamp now, for the household, party and day of <paramref name="context"/>.</summary>
    public static string Of(HttpContext context) => Reader(context)();

    /// <summary>
    /// Reads the current stamp again and again for one request (the live stream): what belongs
    /// to the request is looked up once, what can change is read on every call.
    /// </summary>
    public static Func<string> Reader(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var services = context.RequestServices;
        var stamp = services.GetRequiredService<HouseholdFolder>().Stamp;
        var recipes = services.CurrentRecipes().DbPath;
        var audiences = services.GetRequiredService<AudienceResolver>();
        var cookies = context.Request.Cookies;
        var party = $"{cookies[AudienceResolver.CookieName]}|{cookies[AudienceResolver.GuestCookieName]}|{SignedIn.PersonId(context)}";
        // Both days: the plan turns at midnight, "Today for" at ResetHour.
        return () => Opaque(string.Create(
            CultureInfo.InvariantCulture, $"{stamp.Version}|{RecipeDbFileStamp.Of(recipes)}|{audiences.Today():yyyy-MM-dd}|{audiences.KitchenDay():yyyy-MM-dd}|{party}"));
    }

    /// <summary>
    /// The stamp the page of this request is rendered from: null on pages without household
    /// data, empty when a form post may still change the data while the page renders (the page
    /// then takes the next stamp from the live stream).
    /// </summary>
    public static string? OfPage(HttpContext? context) => context?.Items[PageKey] as string;

    /// <summary>Puts the stamp on every page behind the sign-in and on the answers of instant actions.</summary>
    public static IApplicationBuilder UseDataStamp(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.Use((context, next) =>
        {
            var metadata = context.GetEndpoint()?.Metadata;
            if (metadata is null || metadata.GetMetadata<IAllowAnonymous>() is not null)
            {
                return next(context);
            }

            var instant = InstantResults.IsInstant(context.Request);
            if (instant || metadata.GetMetadata<ComponentTypeMetadata>() is not null)
            {
                Stamp(context, instant);
            }

            return next(context);
        });
    }

    private static void Stamp(HttpContext context, bool instant)
    {
        // Taken before anything is read: a change while the page renders costs one extra refresh
        // instead of being missed.
        // The count starts first: a change between the two then counts as someone else's.
        var allOwn = instant ? context.RequestServices.GetRequiredService<HouseholdFolder>().Stamp.CountOwn() : null;
        var seconds = (long)context.RequestServices.GetRequiredService<AudienceResolver>().UntilNextDay().TotalSeconds;
        var before = Of(context);
        var reads = HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method);
        context.Items[PageKey] = reads ? before : "";
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[Header] = reads ? before : Of(context);
            context.Response.Headers[SecondsHeader] = seconds.ToString(CultureInfo.InvariantCulture);
            context.Response.Headers[DeviceLook.Header] = DeviceLook.Of(context);
            var cookies = context.Request.Cookies;
            var chosen = cookies.ContainsKey(AudienceResolver.CookieName) || cookies.ContainsKey(AudienceResolver.GuestCookieName)
                || context.RequestServices.GetRequiredService<AudienceResolver>().ChangesWithTheDay(context);
            // A part that joins a new household overnight (ADR 0099) must not push into yesterday's copy either.
            var brings = context.RequestServices.GetRequiredService<FeatureAreaStore>().Get().Settling is { BringsMore: true };
            context.Response.Headers[DayChoiceHeader] = chosen || brings ? "1" : "0";

            // Checked after the stamp was read: without the "before" the page takes nothing over
            // and follows the stream, which also shows what someone else changed meanwhile.
            if (allOwn?.Invoke() == true)
            {
                context.Response.Headers[BeforeHeader] = before;
            }

            return Task.CompletedTask;
        });
    }

    /// <summary>Hashed, because the parts name people and files of the household.</summary>
    private static string Opaque(string parts) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(parts)).AsSpan(0, 8));
}
