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
    /// Whether the site password still opens the app next to the accounts (ADR 0015).
    /// Off: only signed-in accounts get in, everyone else is sent to <c>/anmelden</c>.
    /// </summary>
    public bool BasicAuth { get; set; } = true;
}

/// <summary>
/// Minimal HTTP Basic auth gate for the hosted instance, so the private app is
/// not open to the internet. The Verdict API (<c>/api</c>) is excluded because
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

    /// <summary>Creates the middleware with the configured credentials.</summary>
    public SitePasswordMiddleware(RequestDelegate next, SitePasswordOptions options, LoginThrottle throttle)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(throttle);
        _next = next;
        _options = options;
        _throttle = throttle;
    }

    /// <summary>Checks the Basic auth header before passing the request on.</summary>
    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!SiteCredentials.IsEnabled(_options)
            || context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
            || context.Request.Path.Equals("/healthz", StringComparison.OrdinalIgnoreCase)
            || IsInstallAsset(context.Request.Path)
            || IsPublicShare(context.Request.Path)
            || context.User.Identity?.IsAuthenticated == true
            || Accounts.AccountEndpoints.IsPublic(context.Request.Path)
            || IsPageAsset(context.Request.Path))
        {
            return _next(context);
        }

        if (!_options.BasicAuth)
        {
            if (HttpMethods.IsGet(context.Request.Method))
            {
                context.Response.Redirect("/anmelden");
            }
            else
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            }

            return Task.CompletedTask;
        }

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

        // A missing header is the browser's normal first request, not a guess.
        if (!string.IsNullOrEmpty(header))
        {
            _throttle.RecordFailure(client);
        }

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers.WWWAuthenticate = "Basic realm=\"DAOlicious\", charset=\"UTF-8\"";
        return Task.CompletedTask;
    }

    /// <summary>
    /// Web app manifest and its icons: browsers fetch them without credentials when
    /// installing the app. They hold no private data (name, colours, logo).
    /// </summary>
    internal static bool IsInstallAsset(PathString path) =>
        path.Equals("/manifest.webmanifest", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/icons", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Styles, fonts and scripts of the sign-in and invitation pages. They are the public
    /// files of this open-source repository and hold no household data.
    /// </summary>
    internal static bool IsPageAsset(PathString path) =>
        path.StartsWithSegments("/css", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/js", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/fonts", StringComparison.OrdinalIgnoreCase)
        || path.StartsWithSegments("/_framework", StringComparison.OrdinalIgnoreCase)
        || (path.Value is { } value && !value[1..].Contains('/', StringComparison.Ordinal)
            && (value.EndsWith(".css", StringComparison.OrdinalIgnoreCase)
                || value.Equals("/favicon.png", StringComparison.OrdinalIgnoreCase)));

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
