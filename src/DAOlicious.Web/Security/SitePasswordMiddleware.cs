using System.Security.Cryptography;
using System.Text;

namespace DAOlicious.Web.Security;

/// <summary>
/// Options for the optional site-wide password (HTTP Basic auth).
/// Bound from config section <c>Daolicious:Auth</c>. When <see cref="Password"/>
/// is empty the middleware is a no-op, so local development stays unchanged.
/// In the cloud deployment the value comes from the environment
/// (<c>Daolicious__Auth__Password</c>), never from a committed file.
/// </summary>
public sealed class SitePasswordOptions
{
    /// <summary>User name expected in the Basic auth header.</summary>
    public string User { get; set; } = "dao";

    /// <summary>Password expected in the Basic auth header. Empty disables the check.</summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>
    /// Local development (set from the host environment): without a password the app stays
    /// open even when accounts exist, and anyone may set up the first account. Elsewhere an
    /// instance without a password still needs a passkey once accounts exist.
    /// </summary>
    public bool IsDevelopment { get; set; }
}

/// <summary>
/// Gate for the hosted instance, so the private app is not open to the internet: a passkey
/// sign-in (ADR 0015) or, during the transition, the shared site password (HTTP Basic auth). The Verdict API (<c>/api</c>) is excluded because
/// it does its own check (<c>X-DAO-Token</c> or the same Basic credentials,
/// see <see cref="SiteCredentials"/>) and must answer with JSON instead of a
/// browser login prompt. <c>/healthz</c> is excluded so Fly.io can probe it;
/// it reveals only "Healthy" or "Unhealthy".
/// </summary>
public sealed class SitePasswordMiddleware
{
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
    /// Lets the request through when it is signed in with a passkey (cookie), carries the site
    /// password, or goes to a page that is open on purpose (sign-in, invitation, static files).
    /// Otherwise a page request goes to the sign-in page and anything else gets 401.
    /// </summary>
    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var path = context.Request.Path;
        if ((!SiteCredentials.IsEnabled(_options) && (_options.IsDevelopment || _accounts.IsEmpty))
            || path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/healthz", StringComparison.OrdinalIgnoreCase)
            || IsInstallAsset(path)
            || IsPublicShare(path)
            || IsOpenEndpoint(context)
            || context.User.Identity?.IsAuthenticated == true)
        {
            return _next(context);
        }

        var client = LoginThrottle.ClientKey(context);
        if (_throttle.RetryAfterSeconds(client) is { } retryAfter)
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.Headers.RetryAfter = retryAfter.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return Task.CompletedTask;
        }

        var passwordPage = path.Equals(Accounts.AccountEndpoints.PasswordSignInPath, StringComparison.OrdinalIgnoreCase);

        // Shared password switched off: it only opens /ops (scheduled ops check, deploy).
        var passwordAllowed = _accounts.PasswordSignIn || path.StartsWithSegments("/ops", StringComparison.OrdinalIgnoreCase);
        if (!passwordAllowed && passwordPage)
        {
            context.Response.Redirect(Accounts.AccountEndpoints.SignInPath);
            return Task.CompletedTask;
        }

        var header = context.Request.Headers.Authorization.ToString();
        var matches = SiteCredentials.Matches(header, _options);
        if (passwordAllowed && matches)
        {
            _throttle.RecordSuccess(client);
            if (passwordPage)
            {
                context.Response.Redirect("/");
                return Task.CompletedTask;
            }

            return _next(context);
        }

        // A missing header is the browser's normal first request, and the right but switched-off
        // password (an old extension setting) is no guess either.
        if (!string.IsNullOrEmpty(header) && !matches)
        {
            _throttle.RecordFailure(client);
        }

        if (!passwordPage && WantsPage(context.Request))
        {
            context.Response.Redirect(SignInRedirect(context.Request));
            return Task.CompletedTask;
        }

        // Only the password page asks the browser for the password. It sits at the root, so the
        // browser then sends it for every path; other requests just get 401 (no browser prompt).
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        if (passwordPage && SiteCredentials.IsEnabled(_options))
        {
            context.Response.Headers.WWWAuthenticate = "Basic realm=\"DAOlicious\", charset=\"UTF-8\"";
        }

        return Task.CompletedTask;
    }

    /// <summary>The sign-in page, with the requested page to come back to.</summary>
    internal static string SignInRedirect(HttpRequest request)
    {
        var back = request.Path + request.QueryString;
        return back is "/" or ""
            ? Accounts.AccountEndpoints.SignInPath
            : $"{Accounts.AccountEndpoints.SignInPath}?zurueck={Uri.EscapeDataString(back)}";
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
    /// The shared shopping list for Bring! (<c>/teilen/einkauf/&lt;token&gt;</c>): Bring!'s
    /// server fetches it without credentials. The endpoint checks the unguessable token itself
    /// and shows only what to buy.
    /// </summary>
    internal static bool IsPublicShare(PathString path) => Shopping.ShoppingShareEndpoints.IsPublicShare(path);
}

/// <summary>
/// Checks an <c>Authorization: Basic ...</c> header against the configured
/// site credentials. Shared by the site gate and the Verdict API, so the
/// browser extension can use the site password for the hosted instance.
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
