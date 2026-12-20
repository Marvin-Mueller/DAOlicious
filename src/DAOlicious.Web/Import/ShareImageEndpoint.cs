using System.Collections.Concurrent;
using System.Globalization;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Security;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Import;

/// <summary>
/// <c>POST /share/image</c> for the iPhone image Shortcut (ADR 0081): the share key in
/// <see cref="Header"/> lets one or more images in as a photo draft of the key owner's
/// household, nothing else. The request gets no identity; the answer is a plain sentence in
/// the phone's language for the Shortcut's notification.
/// </summary>
public static class ShareImageEndpoint
{
    /// <summary>Request header with the share key (never in the address).</summary>
    public const string Header = "X-DAO-Share";

    /// <summary>The endpoint's path.</summary>
    public const string Path = "/share/image";

    /// <summary>Form field with the images.</summary>
    public const string Field = "image";

    private const long MaxRequestBytes = (DraftEndpoints.MaxFiles * DraftEndpoints.MaxFileBytes) + (1024 * 1024);

    /// <summary>Maps the endpoint; it checks the key itself, so it is open without a sign-in.</summary>
    public static IEndpointRouteBuilder MapShareImageEndpoint(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, HandleAsync)
            .AllowAnonymous()
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes));
        return app;
    }

    private static async Task<IResult> HandleAsync(
        HttpContext ctx,
        AccountStore accounts,
        LoginThrottle throttle,
        ShareImageQuota quota,
        DraftReading reading,
        IImportJobScheduler jobs,
        Household.HouseholdRegistry households,
        Localization.Texts t,
        CancellationToken ct)
    {
        var client = LoginThrottle.ClientKey(ctx);
        if (throttle.RetryAfterSeconds(client) is { } retryAfter)
        {
            ctx.Response.Headers.RetryAfter = retryAfter.ToString(CultureInfo.InvariantCulture);
            return Answer(t["Share.Image.WrongKey"], StatusCodes.Status429TooManyRequests);
        }

        if (accounts.FindByShareKey(ctx.Request.Headers[Header].ToString()) is not { } owner)
        {
            throttle.RecordFailure(client);
            return Answer(t["Share.Image.WrongKey"], StatusCodes.Status401Unauthorized);
        }

        throttle.RecordSuccess(client);
        if (!reading.Enabled)
        {
            return Answer(t["Share.Image.Off"], StatusCodes.Status503ServiceUnavailable);
        }

        if (!ctx.Request.HasFormContentType)
        {
            return Answer(t["Share.Image.Empty"], StatusCodes.Status400BadRequest);
        }

        IFormCollection form;
        try
        {
            form = await ctx.Request.ReadFormAsync(ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is InvalidDataException or BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge })
        {
            // Over the request or multipart limits: a plain sentence, not the error page (ADR 0081).
            return Answer(t["Share.Image.Large"], StatusCodes.Status413PayloadTooLarge);
        }
        catch (BadHttpRequestException)
        {
            return Answer(t["Share.Image.Empty"], StatusCodes.Status400BadRequest);
        }

        var files = Images(form.Files);
        if (Problem(files, reading) is { } problem)
        {
            return problem switch
            {
                "large" => Answer(t["Share.Image.Large"], StatusCodes.Status413PayloadTooLarge),
                "type" => Answer(t["Share.Image.Type"], StatusCodes.Status415UnsupportedMediaType),
                _ => Answer(t["Share.Image.Empty"], StatusCodes.Status400BadRequest),
            };
        }

        if (!quota.TryTake(owner.Id))
        {
            return Answer(t["Share.Image.Daily"], StatusCodes.Status429TooManyRequests);
        }

        // The draft and its job belong to the key owner's household (ADR 0036), never household one by default.
        var drafts = households.Pin(ctx, owner).Drafts;
        var uploads = files.ConvertAll(static f => new DraftFile(f.FileName, f.ContentType, f.OpenReadStream()));
        try
        {
            var id = await drafts.CreateAsync(uploads, text: null, url: null, ct).ConfigureAwait(false);
            var job = jobs.EnqueueExtractDraft(id);
            _ = jobs.RunInBackground(job);
            var status = $"{ctx.Request.Scheme}://{ctx.Request.Host}/import/status/{job.Id}";
            return Answer($"{t["Share.Image.Thanks"]}\n{status}", StatusCodes.Status202Accepted);
        }
        finally
        {
            foreach (var upload in uploads)
            {
                await upload.Content.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>The images of the request: the <see cref="Field"/> files, else every file sent.</summary>
    internal static List<IFormFile> Images(IFormFileCollection files)
    {
        var named = files.GetFiles(Field);
        return [.. (named.Count > 0 ? named : files).Where(static f => f.Length > 0)];
    }

    /// <summary>
    /// A problem code like the photo upload's (<see cref="DraftEndpoints.Check"/>: empty, large,
    /// type), with only images allowed; null when the images can be read.
    /// </summary>
    internal static string? Problem(List<IFormFile> files, DraftReading reading) =>
        DraftEndpoints.Check(files, text: null, link: null, reading) switch
        {
            null when !files.TrueForAll(static f => IsImage(f)) => "type",
            var problem => problem,
        };

    private static bool IsImage(IFormFile file) =>
        !System.IO.Path.GetExtension(file.FileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(file.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase);

    private static IResult Answer(string text, int status) =>
        Results.Text(text, "text/plain; charset=utf-8", statusCode: status);
}

/// <summary>
/// At most <see cref="PerDay"/> shared drafts per account and UTC day (ADR 0081, point 4): each
/// costs a Claude request from the household's budget. Kept in memory: a restart starts the
/// day's count anew, which only allows a few more drafts.
/// </summary>
public sealed class ShareImageQuota(TimeProvider time)
{
    /// <summary>Drafts per account and day.</summary>
    public const int PerDay = 30;

    private readonly ConcurrentDictionary<string, (DateOnly Day, int Count)> _counts = new(StringComparer.Ordinal);

    /// <summary>Counts one draft for <paramref name="accountId"/>; false when today's are used up.</summary>
    public bool TryTake(string accountId)
    {
        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var taken = false;
        _ = _counts.AddOrUpdate(
            accountId,
            _ =>
            {
                taken = true;
                return (today, 1);
            },
            (_, current) =>
            {
                var count = current.Day == today ? current.Count : 0;
                taken = count < PerDay;
                return (today, taken ? count + 1 : count);
            });
        return taken;
    }
}
