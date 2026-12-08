using System.Security.Claims;

namespace DAOlicious.Web.Security;

/// <summary>
/// Machine access for automated checks from the cloud (ADR 0038): a request that carries the
/// household's agent key in <see cref="Header"/> is let in as the agent, only on the paths in
/// <see cref="IsOpenToAgent"/>, and then works on the demo household, never on <c>home</c>
/// (<see cref="Household.HouseholdRegistry.For"/>). Everything else with the header is refused, so a
/// leaked key never reaches personal data. Runs before <see cref="SitePasswordMiddleware"/>.
/// </summary>
public sealed class AgentAccessMiddleware(
    RequestDelegate next, LoginThrottle throttle, Household.HouseholdRegistry households)
{
    /// <summary>Request header with the agent key (the cloud proxy adds it, ADR 0038).</summary>
    public const string Header = "X-DAO-Agent";

    /// <summary>Authentication type of the agent's identity.</summary>
    public const string AuthenticationType = "agent";

    /// <summary>
    /// Areas of the app the agent may use in its demo household, reading and writing (ADR 0038
    /// stage 2). Everything here works on the request's household only; account, import,
    /// export, feedback and ops areas stay closed.
    /// </summary>
    private static readonly string[] DemoAreas =
    [
        "/recipe", "/rezept", "/woche", "/einkauf", "/fuer", "/profil", "/profile", "/gruppen",
        "/tagebuch", "/auswaerts", "/entwicklung", "/hilfe", "/neuigkeiten", "/anleitung",
        "/darstellung", "/sprache", "/hinweis", "/einrichten", "/datenschutz", "/offline",
        "/not-found", "/Error", "/design",
    ];

    /// <summary>Inside the demo areas, still closed: things that reach outside the app (Bring!, map search).</summary>
    private static readonly string[] Outbound = ["/einkauf/bring", "/einkauf/maerkte"];

    /// <summary>
    /// What the agent key opens: always <c>GET /ops/status</c> (stage 1); with a demo household
    /// ready, also the app's pages and their forms, which then work on that household only.
    /// </summary>
    public static bool IsOpenToAgent(HttpRequest request, bool demoReady)
    {
        ArgumentNullException.ThrowIfNull(request);
        var path = request.Path;
        var reads = HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method);
        var opsStatus = path.Equals("/ops/status", StringComparison.OrdinalIgnoreCase);
        var inDemo = demoReady && !opsStatus && (path.Value is "/" or ""
            ? reads
            : (reads || !Outbound.Any(o => path.StartsWithSegments(o, StringComparison.OrdinalIgnoreCase)))
                && DemoAreas.Any(a => path.StartsWithSegments(a, StringComparison.OrdinalIgnoreCase)));
        return (opsStatus && reads) || inDemo;
    }

    private static bool IsOpenToAnyone(HttpContext context) =>
        HttpMethods.IsGet(context.Request.Method)
        && (SitePasswordMiddleware.IsInstallAsset(context.Request.Path)
            || context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.IAllowAnonymous>() is not null);

    /// <summary>True when the request was let in with the agent key.</summary>
    public static bool IsAgent(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.User.Identity is { IsAuthenticated: true, AuthenticationType: AuthenticationType };
    }

    /// <summary>Checks the agent key when the header is present; without it nothing changes.</summary>
    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var key = context.Request.Headers[Header].ToString();
        if (key.Length == 0)
        {
            return next(context);
        }

        var client = LoginThrottle.ClientKey(context);
        if (throttle.RetryAfterSeconds(client) is { } retryAfter)
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.Headers.RetryAfter = retryAfter.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return Task.CompletedTask;
        }

        if (!households.Home.Get<Accounts.AccountStore>().IsAgentKey(key))
        {
            throttle.RecordFailure(client);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        throttle.RecordSuccess(client);
        if (!IsOpenToAgent(context.Request, households.Demo is not null))
        {
            // The app's own static files (CSS, scripts, fonts) hold no data: served as to anyone.
            if (IsOpenToAnyone(context))
            {
                return next(context);
            }

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }

        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, "agent"), new Claim(ClaimTypes.Role, AuthenticationType)],
            AuthenticationType));
        return next(context);
    }
}
