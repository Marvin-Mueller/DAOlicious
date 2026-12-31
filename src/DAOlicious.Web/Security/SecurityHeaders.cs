using System.Buffers.Text;
using System.Security.Cryptography;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Security;

/// <summary>
/// Browser security headers on every response (one place instead of single endpoints). The
/// full Content Security Policy is enforced: scripts only from the app itself or with this
/// response's nonce, no framing, no foreign <c>&lt;base&gt;</c>, no plugins. A violation shows
/// in the browser console and fails the E2E suite, which rejects console errors. Endpoints
/// that set a header themselves keep theirs (the public Bring! page sends
/// <c>Referrer-Policy: no-referrer</c>). HSTS comes from <see cref="HstsMaxAge"/>.
/// </summary>
public static class SecurityHeaders
{
    private const string NonceKey = "dao.csp-nonce";

    /// <summary>The rules the app never needs to bend: no framing, no foreign base, no plugins.</summary>
    public const string FrameAndPluginRules = "frame-ancestors 'none'; base-uri 'self'; object-src 'none'";

    /// <summary>HSTS for one year, subdomains included (the preload list wants at least that).</summary>
    public static readonly TimeSpan HstsMaxAge = TimeSpan.FromDays(365);

    /// <summary>Origin only to other sites: OSM tiles and the video players need a referrer, recipe paths stay here.</summary>
    public const string ReferrerPolicy = "strict-origin-when-cross-origin";

    /// <summary>
    /// Location for "markets near me" and the camera for the product scanner (the image is read
    /// on the device, ADR 0032) and the microphone for someone telling a recipe (ADR 0091), all only
    /// for the app itself; no payment or USB.
    /// </summary>
    public const string PermissionsPolicy = "camera=(self), microphone=(self), geolocation=(self), payment=(), usb=()";

    /// <summary>
    /// The enforced policy. External sources are only those the app uses
    /// on purpose: OpenStreetMap tiles on the market map (ADR 0020), the pictures of recipes
    /// from the web (ADR 0094) and the privacy-mode
    /// video players on the recipe page. Inline style attributes stay allowed (markup and
    /// Leaflet use them); inline scripts only with this response's nonce (the import map).
    /// <c>'wasm-unsafe-eval'</c> lets the self-hosted barcode reader compile its WebAssembly
    /// (<c>/lib/barcode/</c>); it allows no JavaScript eval.
    /// </summary>
    public static string Policy(string nonce) =>
        "default-src 'self'; " +
        $"script-src 'self' 'nonce-{nonce}' 'wasm-unsafe-eval'; " +
        "style-src 'self' 'unsafe-inline'; " +
        $"img-src 'self' data: blob: https://tile.openstreetmap.org {WebRecipePicture.Hosts}; " +
        "media-src 'self' blob:; " +
        "font-src 'self'; " +
        "connect-src 'self'; " +
        "frame-src https://www.youtube-nocookie.com https://player.vimeo.com; " +
        "worker-src 'self'; " +
        "manifest-src 'self'; " +
        "form-action 'self'; " +
        FrameAndPluginRules;

    /// <summary>This request's nonce for inline scripts (created once per request).</summary>
    public static string Nonce(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Items[NonceKey] is string nonce)
        {
            return nonce;
        }

        // URL-safe alphabet: Razor would HTML-encode '+' in the attribute.
        nonce = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16));
        context.Items[NonceKey] = nonce;
        return nonce;
    }

    /// <summary>Sets the HSTS lifetime that <c>UseHsts</c> sends: one year, subdomains included.</summary>
    public static IServiceCollection AddSecurityHeaders(this IServiceCollection services) =>
        services.AddHsts(options =>
        {
            options.MaxAge = HstsMaxAge;
            options.IncludeSubDomains = true;
        });

    /// <summary>
    /// Adds the headers when the response starts, so they survive the exception handler
    /// clearing the response, and only where the endpoint did not set its own.
    /// Register first in the pipeline.
    /// </summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                Apply(context);
                return Task.CompletedTask;
            });
            return next(context);
        });

    /// <summary>Sets every header that is still missing on the response.</summary>
    public static void Apply(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var headers = context.Response.Headers;
        _ = headers.TryAdd("X-Content-Type-Options", "nosniff");
        // Always DENY: antiforgery adds SAMEORIGIN on pages with a form, which is weaker than
        // frame-ancestors 'none' and would make the two headers disagree.
        headers.XFrameOptions = "DENY";
        _ = headers.TryAdd("Referrer-Policy", ReferrerPolicy);
        _ = headers.TryAdd("Permissions-Policy", PermissionsPolicy);
        // Nothing of ours is embedded by other sites: recipe photos and the app shell stay
        // unreadable for a foreign page even through a no-cors <img> or <script>.
        _ = headers.TryAdd("Cross-Origin-Resource-Policy", "same-origin");
        _ = headers.TryAdd("Cross-Origin-Opener-Policy", "same-origin");
        _ = headers.TryAdd("Content-Security-Policy", Policy(Nonce(context)));
    }
}
