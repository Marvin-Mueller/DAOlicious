using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Security;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Api;

/// <summary>
/// Minimal-API extension that maps both Verdict API routes.
///
/// Architectural invariant (CLAUDE.md + plan §3):
///   POST /api/recipe-verdict  — cache-first; import only on miss.
///   POST /api/verdicts/batch  — pure DB-read; NEVER imports.
///
/// Verdicts are evaluated per person from the persisted flags (no scoring):
/// optional query parameter <c>?profile=&lt;key&gt;</c> (person id, comma-separated ids, group id
/// or <c>alle</c>); without it, the default group applies, or everyone together (strictest
/// verdict) when there is no default group.
/// </summary>
public static partial class VerdictEndpoints
{
    /// <summary>At most this many IDs and addresses together per batch request.</summary>
    private const int MaxBatchEntries = 100;

    /// <summary>Longer addresses are skipped in a batch (no recipe page needs more).</summary>
    private const int MaxUrlLength = 2048;

    // Valid batch ID pattern: chefkoch-<digits> or web-<16 hex digits>
    [GeneratedRegex(@"^(chefkoch-[0-9]+|web-[0-9a-f]{16})$", RegexOptions.CultureInvariant)]
    private static partial Regex ValidIdRegex();

    // Source-generated LoggerMessage to satisfy CA1848.
    [LoggerMessage(Level = LogLevel.Warning,
        Message = "No API credentials configured (Daolicious:Api:Token is empty and no account exists). " +
                  "All requests are rejected. Set the token via User Secrets or appsettings.Development.json, or create an account.")]
    private static partial void LogNoTokenConfigured(ILogger logger);

    /// <summary>
    /// Registers both Verdict API routes on <paramref name="app"/>.
    /// Call this from Program.cs after <c>var app = builder.Build();</c>.
    /// </summary>
    public static IEndpointRouteBuilder MapVerdictApi(this IEndpointRouteBuilder app)
    {
        // POST /api/recipe-verdict
        _ = app.MapPost("/api/recipe-verdict", async (
            HttpContext ctx,
            VerdictRequest req,
            IRecipeQuery query,
            IImportJobScheduler jobs,
            AudienceResolver audiences,
            string? profile,
            IOptions<ApiTokenOptions> tokenOpts,
            LoginThrottle throttle,
            Accounts.AccountStore accounts,
            ILogger<Program> logger,
            CancellationToken ct) =>
        {
            var tokenCheck = RequireToken(ctx, tokenOpts.Value, throttle, logger, accounts);
            if (tokenCheck is not null)
            {
                return tokenCheck;
            }

            // Derive the stable recipe ID from the URL: chefkoch-<digits> or, for any other
            // recipe site, web-<hash> exactly as the ingest stores it. Chefkoch links in any
            // form (http, no www, mobile) are normalised first, so they never become web- IDs.
            var url = WebRecipeId.NormalizeChefkoch(req.Url);
            var id = WebRecipeId.RecipeIdFor(url);
            if (id is null)
            {
                return Results.Json(new ErrorResponse("invalid_url"),
                    statusCode: StatusCodes.Status400BadRequest);
            }

            // Cache hit — pure read, no import.
            var detail = query.GetById(id);
            if (detail is not null)
            {
                return Results.Ok(ToVerdictResponse(detail, AudienceFor(audiences, profile), imported: false));
            }

            // Cache miss — validate, then run the import through the shared
            // background queue (serialised with imports started in the web UI;
            // a concurrent request for the same URL joins the existing job).
            var urlError = ValidateForImport(id, url!);
            if (urlError is not null)
            {
                return Results.Json(new ErrorResponse("invalid_url", urlError.ToString()),
                    statusCode: StatusCodes.Status400BadRequest);
            }

            var job = jobs.EnqueueRecipe(url!);
            var finished = await jobs.WaitForCompletionAsync(job.Id, ct).ConfigureAwait(false);
            var outcome = finished.Outcome ?? ImportOutcome.Failed(new TextRef("Import.Error.NoResult"));

            return outcome.Kind switch
            {
                ImportOutcome.ResultKind.Success =>
                    HandleImportSuccess(query, outcome.RecipeId ?? id, AudienceFor(audiences, profile)),
                ImportOutcome.ResultKind.Invalid =>
                    Results.Json(new ErrorResponse("invalid_url", outcome.Message.ToString()),
                        statusCode: StatusCodes.Status400BadRequest),
                ImportOutcome.ResultKind.Failed =>
                    Results.Json(new ErrorResponse("import_failed", outcome.Message.ToString()),
                        statusCode: StatusCodes.Status502BadGateway),
                _ => Results.Json(new ErrorResponse("import_failed", "Unknown outcome"),
                    statusCode: StatusCodes.Status502BadGateway),
            };
        });

        // POST /api/verdicts/batch — PURE DB lookup; no import path whatsoever.
        _ = app.MapPost("/api/verdicts/batch", (
            HttpContext ctx,
            BatchRequest req,
            IRecipeQuery query,
            AudienceResolver audiences,
            string? profile,
            IOptions<ApiTokenOptions> tokenOpts,
            LoginThrottle throttle,
            Accounts.AccountStore accounts,
            ILogger<Program> logger) =>
        {
            var tokenCheck = RequireToken(ctx, tokenOpts.Value, throttle, logger, accounts);
            if (tokenCheck is not null)
            {
                return tokenCheck;
            }

            var ids = req.Ids ?? [];
            var urls = req.Urls ?? [];

            // Too many entries.
            if (ids.Count + urls.Count > MaxBatchEntries)
            {
                return Results.Json(new ErrorResponse("bad_request"),
                    statusCode: StatusCodes.Status400BadRequest);
            }

            // Pure DB-read loop. Invalid IDs and addresses are silently skipped; unknown
            // recipes produce no entry in the result map. The importer is never touched.
            var audience = AudienceFor(audiences, profile);
            var verdicts = new Dictionary<string, DAOlicious.Domain.Verdict>(StringComparer.Ordinal);
            foreach (var id in ids)
            {
                // Null entries and entries that are no recipe ID are skipped.
                if (!string.IsNullOrEmpty(id) && ValidIdRegex().IsMatch(id)
                    && query.GetById(id) is { } recipe)
                {
                    verdicts[id] = recipe.EvaluatedFor(audience).Verdict;
                }
            }

            // Addresses (portal list pages): same lookup under the ID the ingest stores, with
            // Chefkoch links normalised first like /api/recipe-verdict.
            var urlIds = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var url in urls)
            {
                if (url is { Length: > 0 and <= MaxUrlLength }
                    && WebRecipeId.RecipeIdFor(WebRecipeId.NormalizeChefkoch(url)) is { } id
                    && query.GetById(id) is { } recipe)
                {
                    verdicts[url] = recipe.EvaluatedFor(audience).Verdict;
                    urlIds[url] = id;
                }
            }

            return Results.Ok(new BatchResponse(verdicts, urls.Count > 0 ? urlIds : null));
        });

        return app;
    }

    // -----------------------------------------------------------------------
    // Private helpers
    // -----------------------------------------------------------------------

    /// <summary>
    /// Authorizes an API call. Two credentials are accepted:
    /// <list type="bullet">
    ///   <item>the <c>X-DAO-Token</c> header matching <c>Daolicious:Api:Token</c>
    ///         (local backend), or</item>
    ///   <item>a personal extension token (<c>dao_…</c>, ADR 0015) of an account
    ///         in the same header (hosted instance).</item>
    /// </list>
    /// Returns a 401 <see cref="IResult"/> when auth fails, <see langword="null"/> when ok.
    ///
    /// Uses <see cref="CryptographicOperations.FixedTimeEquals"/> to prevent
    /// timing-based token enumeration.
    ///
    /// When neither credential is configured, all requests are rejected with 401
    /// and a warning is logged — there is no open fallback mode.
    /// </summary>
    internal static IResult? RequireToken(
        HttpContext ctx,
        ApiTokenOptions opts,
        LoginThrottle throttle,
        ILogger logger,
        Accounts.AccountStore? accounts = null)
    {
        var tokenEnabled = !string.IsNullOrEmpty(opts.Token);
        if (!tokenEnabled && accounts?.IsEmpty != false)
        {
            LogNoTokenConfigured(logger);
            return Unauthorized();
        }

        var client = LoginThrottle.ClientKey(ctx);
        if (TooManyAttempts(ctx, throttle, client) is { } tooMany)
        {
            return tooMany;
        }

        var providedHeader = ctx.Request.Headers["X-DAO-Token"].FirstOrDefault();

        // Constant-time comparison to prevent timing attacks.
        var tokenOk = tokenEnabled
            && !string.IsNullOrEmpty(providedHeader)
            && CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(opts.Token), Encoding.UTF8.GetBytes(providedHeader));

        // Personal extension tokens (ADR 0015).
        var accountOk = accounts?.FindByApiToken(providedHeader) is not null;
        if (tokenOk || accountOk)
        {
            throttle.RecordSuccess(client);
            return null; // auth ok
        }

        if (!string.IsNullOrEmpty(providedHeader))
        {
            throttle.RecordFailure(client);
        }

        return Unauthorized();
    }

    /// <summary>
    /// Checks the URL before a cache miss starts an import: Chefkoch links against the
    /// Chefkoch pattern, other sites as a plain web link. Instagram and TikTok posts are no
    /// recipe pages (the recipe is in the caption, read only through the import page).
    /// </summary>
    private static TextRef? ValidateForImport(string id, string url) => id switch
    {
        _ when id.StartsWith("chefkoch-", StringComparison.Ordinal) || IsChefkochLink(url) =>
            RecipeImportHelper.ValidateChefkochAddress(url),
        _ when DraftEndpoints.IsSocial(url) => new TextRef("Import.Error.BadLink"),
        _ => RecipeImportHelper.ValidateRecipeAddress(url),
    };

    /// <summary>
    /// True for any chefkoch.de link: a Chefkoch page that is no recipe (category, search)
    /// must not go through the generic scraper as a web- recipe.
    /// </summary>
    private static bool IsChefkochLink(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && WebRecipeId.IsChefkochHost(uri.Host);

    /// <summary>A 429 answer with <c>Retry-After</c> while <paramref name="client"/> is throttled, else null (shared with the app API).</summary>
    internal static IResult? TooManyAttempts(HttpContext ctx, LoginThrottle throttle, string client)
    {
        if (throttle.RetryAfterSeconds(client) is not { } retryAfter)
        {
            return null;
        }

        ctx.Response.Headers.RetryAfter = retryAfter.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return Results.Json(new ErrorResponse("too_many_attempts"), statusCode: StatusCodes.Status429TooManyRequests);
    }

    private static IResult Unauthorized() =>
        Results.Json(new ErrorResponse("unauthorized"),
            statusCode: StatusCodes.Status401Unauthorized);

    private static IReadOnlyList<DAOlicious.Domain.IntoleranceSettings> AudienceFor(AudienceResolver audiences, string? profile) =>
        audiences.Resolve(profile).Settings;

    private static IResult HandleImportSuccess(
        IRecipeQuery query,
        string id,
        IReadOnlyList<DAOlicious.Domain.IntoleranceSettings> audience)
    {
        var detail = query.GetById(id);
        if (detail is null)
        {
            // Import reported success but the row is still missing — structural inconsistency.
            return Results.Json(new ErrorResponse("import_inconsistent"),
                statusCode: StatusCodes.Status502BadGateway);
        }

        return Results.Ok(ToVerdictResponse(detail, audience, imported: true));
    }

    private static VerdictResponse ToVerdictResponse(
        RecipeDetail stored,
        IReadOnlyList<DAOlicious.Domain.IntoleranceSettings> audience,
        bool imported)
    {
        var detail = stored.EvaluatedFor(audience);

        // Project flags to display strings only — no SIGHI raw data (class codes,
        // tolerance classes, mechanism names) leave the server.
        var flagSummary = detail.Flags
            .Select(static f => f.DisplayName)
            .ToList();

        return new VerdictResponse(
            Id: detail.Id,
            Verdict: detail.Verdict,
            Known: true,
            Imported: imported,
            FlagSummary: flagSummary);
    }
}
