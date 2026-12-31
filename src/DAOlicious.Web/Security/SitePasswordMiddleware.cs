using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace DAOlicious.Web.Security;

/// <summary>
/// Options for the site password (HTTP Basic auth), since ADR 0015 only the machine access
/// to <c>/ops</c> (scheduled ops check, deploy, backups); people sign in with passkeys.
/// Bound from config section <c>Daolicious:Auth</c>. When <see cref="Password"/> is empty,
/// local development stays open. In the cloud deployment the value comes from the
/// environment (<c>Daolicious__Auth__Password</c>, GitHub secret <c>SITE_PASSWORD</c>).
/// </summary>
public sealed class SitePasswordOptions
{
    /// <summary>User name expected in the Basic auth header.</summary>
    public string User { get; set; } = "dao";

    /// <summary>Password expected in the Basic auth header. Empty disables the check.</summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>
    /// Local development (set from the host environment): without a password the app stays
    /// open even when accounts exist, and anyone may set up the first account. Elsewhere the
    /// app needs a passkey once accounts exist.
    /// </summary>
    public bool IsDevelopment { get; set; }
}

/// <summary>
/// Gate for the hosted instance, so the private app is not open to the internet: a passkey
/// sign-in (ADR 0015). <c>/ops</c> spans all households, so it takes the site password for
/// machines; an account of the operator household reads only the status (ADR 0036). The Verdict
/// API (<c>/api</c>) is excluded because it checks its token itself (<c>X-DAO-Token</c>) and
/// answers with JSON. <c>/healthz</c> is excluded so Fly.io can probe it; it reveals only
/// "Healthy" or "Unhealthy".
/// </summary>
public sealed class SitePasswordMiddleware
{
    /// <summary>The one operations path every browser calls (js/connection.js): write-only, page timings without ids.</summary>
    private const string VitalsPath = "/ops/vitals";

    /// <summary>The one operations path people of the operator household read; every other one is for machines.</summary>
    private const string StatusPath = "/ops/status";

    private readonly RequestDelegate _next;
    private readonly SitePasswordOptions _options;
    private readonly LoginThrottle _throttle;
    private readonly Accounts.AccountStore _accounts;

    /// <summary>Creates the middleware with the configured credentials.</summary>
    public SitePasswordMiddleware(
        RequestDelegate next, SitePasswordOptions options, LoginThrottle throttle, Accounts.AccountStore accounts)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(throttle);
        ArgumentNullException.ThrowIfNull(accounts);
        _next = next;
        _options = options;
        _throttle = throttle;
        _accounts = accounts;
    }

    /// <summary>
    /// True when no sign-in is needed at all: no site password and either local development
    /// or no account yet.
    /// </summary>
    public static bool IsOpenToEveryone(SitePasswordOptions options, Accounts.AccountStore accounts)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(accounts);
        return !SiteCredentials.IsEnabled(options) && (options.IsDevelopment || accounts.IsEmpty);
    }

    /// <summary>
    /// Lets the request through when it is signed in with a passkey (cookie), goes to a page that
    /// is open on purpose (sign-in, invitation, static files) or may use <c>/ops</c>
    /// (<see cref="MayUseOps"/>, or a machine with the site password). Otherwise a page request goes to the sign-in page, anything else gets 401.
    /// </summary>
    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var path = context.Request.Path;
        var isOps = path.StartsWithSegments("/ops", StringComparison.OrdinalIgnoreCase);
        var signedIn = context.User.Identity?.IsAuthenticated == true;
        if (IsOpenToEveryone(_options, _accounts)
            || path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/healthz", StringComparison.OrdinalIgnoreCase)
            || IsInstallAsset(path)
            || IsPublicShare(path)
            || IsOpenEndpoint(context)
            || (signedIn && (!isOps || MayUseOps(context))))
        {
            return _next(context);
        }

        // Machines (scheduled ops check, deploy, backups) use the site password, only for /ops.
        if (isOps)
        {
            if (signedIn && context.Request.Headers.Authorization.Count == 0)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            }

            return CheckMachineAsync(context);
        }

        if (WantsPage(context.Request))
        {
            context.Response.Redirect(SignInRedirect(context.Request));
            return Task.CompletedTask;
        }

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }

    /// <summary>
    /// Whether a signed-in request may use this <c>/ops</c> path: an account of the operator
    /// household or the agent key (<see cref="AgentAccessMiddleware"/>) reading the status, or
    /// any browser reporting its page timings. Everything else, new paths too, needs the site password.
    /// </summary>
    private bool MayUseOps(HttpContext context) =>
        AgentAccessMiddleware.IsAgent(context)
        || (HttpMethods.IsPost(context.Request.Method)
            && context.Request.Path.Equals(VitalsPath, StringComparison.OrdinalIgnoreCase))
        || (HttpMethods.IsGet(context.Request.Method)
            && context.Request.Path.Equals(StatusPath, StringComparison.OrdinalIgnoreCase)
            && _accounts.Find(context.User.FindFirstValue(ClaimTypes.NameIdentifier)) is { } account
            && Household.HouseholdInvites.IsOperator(account));

    private Task CheckMachineAsync(HttpContext context)
    {
        var client = LoginThrottle.ClientKey(context);
        if (_throttle.RetryAfterSeconds(client) is { } retryAfter)
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.Headers.RetryAfter = retryAfter.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return Task.CompletedTask;
        }

        var header = context.Request.Headers.Authorization.ToString();
        if (SiteCredentials.Matches(header, _options))
        {
            _throttle.RecordSuccess(client);
            return _next(context);
        }

        // A missing header is no guess.
        if (!string.IsNullOrEmpty(header))
        {
            _throttle.RecordFailure(client);
        }

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers.WWWAuthenticate = "Basic realm=\"DAOlicious ops\", charset=\"UTF-8\"";
        return Task.CompletedTask;
    }

    /// <summary>The sign-in page, with the requested page to come back to.</summary>
    internal static string SignInRedirect(HttpRequest request)
    {
        var back = request.Path + request.QueryString;
        return back is "/" or ""
            ? Accounts.AccountEndpoints.SignInPath
            : $"{Accounts.AccountEndpoints.SignInPath}?back={Uri.EscapeDataString(back)}";
    }

    /// <summary>A browser opening a page (not a form post, script or image).</summary>
    private static bool WantsPage(HttpRequest request) =>
        (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
        && request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Endpoints marked <c>[AllowAnonymous]</c>: the sign-in and invitation pages, the passkey
    /// steps (they check for themselves) and the app's static files (CSS, JS, fonts; no data).
    /// </summary>
    private static bool IsOpenEndpoint(HttpContext context) =>
        context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.IAllowAnonymous>() is not null;

    /// <summary>
    /// Web app manifest and its icons: browsers fetch them without credentials when
    /// installing the app. They hold no private data (name, colours, logo).
    /// </summary>
    internal static bool IsInstallAsset(PathString path) =>
        path.Equals("/manifest.webmanifest", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/icons", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The shared shopping list for Bring! (<c>/share/shopping/&lt;token&gt;</c>): Bring!'s
    /// server fetches it without credentials. The endpoint checks the unguessable token itself
    /// and shows only what to buy.
    /// </summary>
    internal static bool IsPublicShare(PathString path) => Shopping.ShoppingShareEndpoints.IsPublicShare(path);
}

/// <summary>
/// Checks an <c>Authorization: Basic ...</c> header against the configured
/// site credentials (machine access to <c>/ops</c>).
/// </summary>
public static class SiteCredentials
{
    /// <summary>True when a site password is configured.</summary>
    public static bool IsEnabled(SitePasswordOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return !string.IsNullOrEmpty(options.Password);
    }

    /// <summary>
    /// True when <paramref name="header"/> carries exactly the configured
    /// user and password. Always false when no password is configured.
    /// </summary>
    public static bool Matches(string? header, SitePasswordOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        const string prefix = "Basic ";
        if (!IsEnabled(options)
            || header?.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) != true)
        {
            return false;
        }

        byte[] supplied;
        try
        {
            supplied = Convert.FromBase64String(header[prefix.Length..].Trim());
        }
        catch (FormatException)
        {
            return false;
        }

        var expected = Encoding.UTF8.GetBytes($"{options.User}:{options.Password}");
        return CryptographicOperations.FixedTimeEquals(supplied, expected);
    }
}
