using System.Buffers.Text;
using DAOlicious.Web.Api;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Accounts;

/// <summary>
/// Which builds of the native app may use this site's passkeys (<c>Daolicious:NativeApp</c>). All
/// values are public. Empty until the app is signed for a store; then only the browser signs in.
/// </summary>
public sealed class NativeAppOptions
{
    /// <summary>The app's id on both platforms (<c>ApplicationId</c> of DAOlicious.App).</summary>
    public string AppId { get; set; } = "dev.daolicious.app";

    /// <summary>SHA-256 fingerprints of the Android signing certificates, as keytool prints them (<c>AB:CD:…</c>).</summary>
    public IList<string> AndroidCertificates { get; } = [];

    /// <summary>The Apple Developer team id that signs the app.</summary>
    public string? AppleTeamId { get; set; }
}

/// <summary>
/// Makes the site's passkeys work in the native app (ADR 0037, point 5): the two public
/// <c>.well-known</c> files in which the site names its app, and the check of the origin an app's
/// passkey dialog signs.
/// </summary>
public static class NativeAppIdentity
{
    private const string AndroidOriginPrefix = "android:apk-key-hash:";

    /// <summary>
    /// The relations Android's Credential Manager guide asks for. The first alone would only allow
    /// app links, which the app does not register for.
    /// </summary>
    private static readonly string[] SharedPasskeys =
        ["delegate_permission/common.handle_all_urls", "delegate_permission/common.get_login_creds"];

    /// <summary>Reads the options and sets the passkey origin check.</summary>
    public static IServiceCollection AddNativeAppIdentity(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        _ = services.AddOptions<NativeAppOptions>()
            .Bind(configuration.GetSection("Daolicious:NativeApp"))
            .Validate(
                o => o.AndroidCertificates.All(c => Fingerprint(c) is not null),
                "Daolicious:NativeApp:AndroidCertificates needs SHA-256 fingerprints (32 bytes as AB:CD:…).")
            .ValidateOnStart();
        _ = services.AddOptions<IdentityPasskeyOptions>().Configure<IOptions<NativeAppOptions>>((passkeys, app) =>
            passkeys.ValidateOrigin = ctx => ValueTask.FromResult(IsOwnOrigin(ctx, app.Value)));
        return services;
    }

    /// <summary>Maps <c>/.well-known/assetlinks.json</c> (Android) and <c>/.well-known/apple-app-site-association</c>.</summary>
    public static IEndpointRouteBuilder MapNativeAppIdentity(this IEndpointRouteBuilder app)
    {
        _ = app.MapGet("/.well-known/assetlinks.json", (IOptions<NativeAppOptions> options) =>
            options.Value.AndroidCertificates.Count == 0
                ? Results.NotFound()
                : Results.Json(new[]
                {
                    new
                    {
                        relation = SharedPasskeys,
                        target = new
                        {
                            @namespace = "android_app",
                            package_name = options.Value.AppId,
                            sha256_cert_fingerprints = options.Value.AndroidCertificates.Select(Published),
                        },
                    },
                })).AllowAnonymous();

        _ = app.MapGet("/.well-known/apple-app-site-association", (IOptions<NativeAppOptions> options) =>
            string.IsNullOrWhiteSpace(options.Value.AppleTeamId)
                ? Results.NotFound()
                : Results.Json(new { webcredentials = new { apps = new[] { $"{options.Value.AppleTeamId}.{options.Value.AppId}" } } }))
            .AllowAnonymous();
        return app;
    }

    /// <summary>
    /// Whether the origin a passkey dialog signed is this site or its app. A browser sends an
    /// <c>Origin</c> header to compare with (Identity's own rule). An app sends none: Apple signs
    /// the site's address, Android the hash of the certificate the app was signed with.
    /// </summary>
    internal static bool IsOwnOrigin(PasskeyOriginValidationContext ctx, NativeAppOptions options)
    {
        var request = ctx.HttpContext.Request;
        return !ctx.CrossOrigin && (request.Path.StartsWithSegments(AppApi.Prefix, StringComparison.OrdinalIgnoreCase)
            ? IsAppOrigin(ctx.Origin, request, options)
            : request.Headers.Origin is [{ } sent] && SameSite(ctx.Origin, sent));
    }

    private static bool IsAppOrigin(string origin, HttpRequest request, NativeAppOptions options) =>
        origin.StartsWith(AndroidOriginPrefix, StringComparison.Ordinal)
            ? options.AndroidCertificates.Any(c => Fingerprint(c) is { } hash
                && string.Equals(origin[AndroidOriginPrefix.Length..], Base64Url.EncodeToString(hash), StringComparison.Ordinal))
            : SameSite(origin, AccountEndpoints.Origin(request));

    private static bool SameSite(string origin, string other) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var a) && Uri.TryCreate(other, UriKind.Absolute, out var b) && a.Equals(b);

    /// <summary>The form Android compares with (<c>AB:CD:…</c>), however the fingerprint was typed in.</summary>
    private static string Published(string text) =>
        Fingerprint(text) is { } hash ? BitConverter.ToString(hash).Replace('-', ':') : text;

    private static byte[]? Fingerprint(string text)
    {
        try
        {
            return Convert.FromHexString(text.Replace(":", "", StringComparison.Ordinal)) is { Length: 32 } hash ? hash : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
