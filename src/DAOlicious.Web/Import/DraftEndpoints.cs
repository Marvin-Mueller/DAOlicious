using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Import;

/// <summary>Whether drafts from photos, PDFs and text can be read (needs a Claude key).</summary>
public sealed record DraftReading(bool Enabled);

/// <summary>
/// Form posts that start reading a draft (photo, PDF, text, Instagram/TikTok) and the
/// share target of the installed app (<c>/share</c>, ADR 0011). They only store the
/// inputs and queue a job; the reading itself runs in the Python ingest.
/// </summary>
public static partial class DraftEndpoints
{
    /// <summary>At most this many files per draft (pages of one recipe).</summary>
    public const int MaxFiles = 6;

    /// <summary>Largest single upload; phones take photos of 3 to 8 MB.</summary>
    public const long MaxFileBytes = 15L * 1024 * 1024;

    /// <summary>Largest pasted text.</summary>
    public const int MaxTextChars = 20_000;

    /// <summary>Shared text shorter than this next to a post link is not the recipe.</summary>
    private const int MinSharedTextChars = 60;

    private const long MaxRequestBytes = (MaxFiles * MaxFileBytes) + (1024 * 1024);

    [GeneratedRegex(@"https?://[^\s<>""'“”„«»‹›]+", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex LinkRegex();

    /// <summary>Maps the draft endpoints.</summary>
    public static IEndpointRouteBuilder MapDraftEndpoints(this IEndpointRouteBuilder app)
    {
        // Upload or pasted text from the import page (antiforgery checked by the form binding).
        _ = app.MapPost("/import/extract", async (
            [FromForm] IFormFileCollection? files,
            [FromForm] string? text,
            [FromForm] string? url,
            DraftStore drafts,
            DraftReading reading,
            IImportJobScheduler jobs,
            CancellationToken ct) =>
        {
            var input = new ShareInput(url, text, files ?? EmptyFiles);
            return await StartAsync(input, drafts, reading, jobs, ct).ConfigureAwait(false);
        }).WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes));

        // Share target of the installed app (Android): a top-level navigation the person
        // started in another app, so it carries no antiforgery token. A cross-site form
        // could post here too; it is only accepted when the browser says the person
        // started it (Sec-Fetch-Site: none) or it comes from this site.
        _ = app.MapPost("/share", async (
            HttpContext ctx,
            DraftStore drafts,
            DraftReading reading,
            IImportJobScheduler jobs,
            CancellationToken ct) =>
        {
            var form = await ctx.Request.ReadFormAsync(ct).ConfigureAwait(false);
            var input = new ShareInput(form["url"], $"{form["title"]}\n{form["text"]}".Trim(), form.Files);
            return IsUserInitiated(ctx.Request)
                ? await StartAsync(input, drafts, reading, jobs, ct).ConfigureAwait(false)
                : Results.Redirect(PrefillAddress(input));
        }).DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes));

        // "Discard" in the open drafts on the import page (antiforgery checked by the form binding).
        // Drafts being saved or already saved stay: the page simply no longer lists them.
        _ = app.MapPost("/import/draft/discard", ([FromForm] string? id, DraftStore drafts, IImportJobScheduler jobs) =>
        {
            _ = jobs.TryDiscard(drafts, id);
            return Results.Redirect("/import");
        });

        // iPhone shortcut and links: GET never starts work, it fills the import page.
        _ = app.MapGet("/share", (HttpRequest request, string? url, string? text, string? title) =>
            Results.Redirect(ShareAddress(request.QueryString, url, $"{title}\n{text}".Trim())));

        _ = app.MapLeftoverDraftEndpoints();
        _ = app.MapComebackEndpoints();
        _ = app.MapShareImageEndpoint();
        return app;
    }

    private static readonly FormFileCollection EmptyFiles = [];

    /// <summary>What another app or the import page hands over.</summary>
    internal sealed record ShareInput(string? Url, string? Text, IFormFileCollection Files)
    {
        /// <summary>The shared link: the url field, else the first link inside the text.</summary>
        public string? Link => (Url, Text) switch
        {
            ({ } url, _) when !string.IsNullOrWhiteSpace(url) => url.Trim(),
            (_, { Length: > 0 } text) when LinkRegex().Match(text) is { Success: true } m => m.Value.TrimEnd('.', ',', ';', ':', '!', '?', '…', ')', ']'),
            _ => null,
        };

        /// <summary>The text without the link and without the shared title repeating it.</summary>
        public string? TextWithoutLink =>
            Text is null ? null : (Link is { } l ? Text.Replace(l, string.Empty, StringComparison.Ordinal) : Text).Trim();
    }

    internal static bool IsUserInitiated(HttpRequest request)
    {
        var site = request.Headers["Sec-Fetch-Site"].ToString();
        return site is "none" or "same-origin";
    }

    /// <summary>
    /// Where a shared GET lands. A shortcut that puts its input into the address without
    /// encoding it can split it over several parameters; the link is then looked for in the
    /// whole query. When nothing arrived, the import page says so instead of staying blank.
    /// </summary>
    internal static string ShareAddress(QueryString query, string? url, string text)
    {
        var address = FindShared(query, url, text);
        return IsOldShortcut(query) ? WithQuery(address, "shortcut=old") : address;
    }

    /// <summary>
    /// A shortcut from before the guide had the "URL encode" step: its link arrives unencoded
    /// (<c>url=https://…</c>), which breaks as soon as the shared text holds <c>&amp;</c> or <c>#</c>.
    /// </summary>
    internal static bool IsOldShortcut(QueryString query) =>
        (query.Value ?? string.Empty).Contains("://", StringComparison.Ordinal);

    /// <summary>Adds a query parameter in front of the address's fragment.</summary>
    internal static string WithQuery(string address, string parameter)
    {
        var hash = address.IndexOf('#', StringComparison.Ordinal);
        var (path, fragment) = hash < 0 ? (address, string.Empty) : (address[..hash], address[hash..]);
        return $"{path}{(path.Contains('?', StringComparison.Ordinal) ? '&' : '?')}{parameter}{fragment}";
    }

    private static string FindShared(QueryString query, string? url, string text)
    {
        var input = new ShareInput(url, text, EmptyFiles);
        if (input.Link is null && string.IsNullOrWhiteSpace(input.Text))
        {
            var raw = Uri.UnescapeDataString(query.Value ?? string.Empty);
            input = new ShareInput(null, raw, EmptyFiles);
            if (input.Link is null)
            {
                return "/import?problem=share-empty";
            }

            input = new ShareInput(input.Link, null, EmptyFiles);
        }

        return PrefillAddress(input);
    }

    /// <summary>Import page with the shared link or text filled in (nothing started).</summary>
    internal static string PrefillAddress(ShareInput input) => input.Link switch
    {
        { } link when !IsSocial(link) => $"/import?url={Uri.EscapeDataString(link)}",
        // Instagram hands out no caption: screenshots of it are the way (InstagramAddress).
        { } link when IsInstagram(link) && (input.TextWithoutLink?.Length ?? 0) < MinSharedTextChars => InstagramAddress(link),
        var social => $"/import?text={Uri.EscapeDataString(Truncate(input.TextWithoutLink ?? string.Empty, 2000))}"
            + (social is not null ? $"&url={Uri.EscapeDataString(social)}" : string.Empty)
            + "#text",
    };

    /// <summary>
    /// Import page for an Instagram link: says why and offers screenshots of the caption
    /// (photo reading keeps the link as the source). Instagram's oEmbed gives no caption.
    /// </summary>
    public static string InstagramAddress(string link) =>
        $"/import?url={Uri.EscapeDataString(link)}&problem=instagram#foto";

    /// <summary>Instagram links: no caption through oEmbed, screenshots instead.</summary>
    public static bool IsInstagram(string? link) =>
        Uri.TryCreate(link?.Trim(), UriKind.Absolute, out var uri)
        && (uri.Host.Equals("instagram.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith(".instagram.com", StringComparison.OrdinalIgnoreCase));

    /// <summary>Instagram and TikTok links: the recipe is in the caption, not on a page.</summary>
    public static bool IsSocial(string? link) =>
        Uri.TryCreate(link?.Trim(), UriKind.Absolute, out var uri)
        && (uri.Host.Equals("instagram.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith(".instagram.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("tiktok.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith(".tiktok.com", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Starts importing what was handed over and leads to the recipe list, which shows it, or back to
    /// the import page with the reason why not.
    /// </summary>
    internal static async Task<IResult> StartAsync(
        ShareInput input, DraftStore drafts, DraftReading reading, IImportJobScheduler jobs, CancellationToken ct)
    {
        var link = input.Link;
        var files = input.Files.Where(static f => f.Length > 0).ToList();
        var text = input.TextWithoutLink;

        // Apps share a post as "Look at this! <link>": too short to be the recipe, and it
        // would hide that the caption is missing.
        if (IsSocial(link) && (text?.Length ?? 0) < MinSharedTextChars)
        {
            text = null;
        }

        // A plain recipe page goes the normal way, no Claude needed.
        if (files.Count == 0 && link is not null && !IsSocial(link)
            && RecipeImportHelper.ValidateRecipeAddress(link) is null)
        {
            _ = jobs.RunInBackground(jobs.EnqueueRecipe(link));
            return Results.Redirect(Recipes.RecipeListView.Page);
        }

        var problem = Check(files, text, link, reading);
        if (problem is not null)
        {
            return Results.Redirect($"/import?problem={problem}");
        }

        var uploads = files.ConvertAll(static f => new DraftFile(f.FileName, f.ContentType, f.OpenReadStream()));
        try
        {
            var id = await drafts.CreateAsync(uploads, text, link is not null && IsSocial(link) ? link : null, ct)
                .ConfigureAwait(false);
            // Back to the list, which shows the reading until it is done (ImportActivityLink).
            _ = jobs.RunInBackground(jobs.EnqueueExtractDraft(id));
            return Results.Redirect(Recipes.RecipeListView.Page);
        }
        finally
        {
            foreach (var upload in uploads)
            {
                await upload.Content.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>Returns a problem code for the import page, or null when the input is fine.</summary>
    internal static string? Check(List<IFormFile> files, string? text, string? link, DraftReading reading)
    {
        return true switch
        {
            _ when !reading.Enabled => "off",
            _ when files.Count == 0 && string.IsNullOrWhiteSpace(text) && !IsSocial(link) => "empty",
            _ when files.Count > MaxFiles
                || files.Exists(static f => f.Length > MaxFileBytes)
                || (text?.Length ?? 0) > MaxTextChars => "large",
            _ when !files.TrueForAll(static f => DraftStore.IsSupported(new DraftFile(f.FileName, f.ContentType, Stream.Null))) => "type",
            _ => null,
        };
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}
