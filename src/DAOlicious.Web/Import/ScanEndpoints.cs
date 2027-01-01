using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Import;

/// <summary>
/// The one entry for anything (ADR 0095): <c>/scan</c> takes a barcode, a link, a text or photos and
/// leads to the feature that knows what to do with it. Nothing is read or rated here.
/// </summary>
public static class ScanEndpoints
{
    /// <summary>The page, and where its forms post.</summary>
    public const string Path = "/scan";

    /// <summary>Where the camera page says that a photo may come soon.</summary>
    public const string ReadyPath = Path + "/ready";

    /// <summary>Query key of the job that recognises the photo.</summary>
    public const string JobParam = "job";

    /// <summary>Query key of the reason why nothing was started.</summary>
    public const string ProblemParam = "problem";

    /// <summary>Query key that offers the other kinds although one was read.</summary>
    public const string ChooseParam = "choose";

    /// <summary>Form field that says what the words are when the app took them for something else (<see cref="ScanKind.Recipe"/>).</summary>
    public const string AsField = "as";

    /// <summary>At most this many photos of one thing (what the menu reader takes).</summary>
    public const int MaxFiles = EatingOut.MenuEndpoints.MaxFiles;

    /// <summary>A single line up to this length is the name of a food or dish, not a recipe.</summary>
    internal const int MaxNameChars = 60;

    private const long MaxRequestBytes = (MaxFiles * DraftEndpoints.MaxFileBytes) + (1024 * 1024);

    private static readonly FormFileCollection NoFiles = [];

    /// <summary>What pasted or typed words are.</summary>
    internal enum Words
    {
        /// <summary>Nothing.</summary>
        Empty = 0,

        /// <summary>The number of a barcode.</summary>
        Barcode = 1,

        /// <summary>A number that is no barcode (a digit is wrong or missing).</summary>
        WrongNumber = 2,

        /// <summary>A link to a recipe page or post.</summary>
        Link = 3,

        /// <summary>The name of a food or dish.</summary>
        Name = 4,

        /// <summary>A recipe as text.</summary>
        Text = 5,

        /// <summary>A shopping list.</summary>
        ShoppingList = 6,
    }

    /// <summary>Query key with the history entry the message on the page is about.</summary>
    public const string AddedParam = "added";

    /// <summary>Address of the page with the message about something just added.</summary>
    public static string AddedHref(string entryId) => $"{Path}?{AddedParam}={entryId}";

    /// <summary>Form field and query key naming the scan taken before with the same open camera (ADR 0098).</summary>
    public const string AfterParam = "after";

    /// <summary>Address of the camera that goes on with a scan: its next page, or the next shelf.</summary>
    public static string GoOnHref(string id) => $"{Path}?{AfterParam}={id}";

    /// <summary>Address of a scan.</summary>
    public static string PageHref(string id, Guid? job = null) => $"{Path}/{id}" + (job is null ? "" : $"?{JobParam}={job}");

    /// <summary>Query key that lists everything that came with a scan.</summary>
    public const string ThingsParam = "things";

    /// <summary>Address of the list of everything that came with a scan.</summary>
    public static string ThingsHref(string id) => $"{Path}/{id}?{ThingsParam}=1";

    /// <summary>Address of the scanned photo itself.</summary>
    public static string PhotoHref(string id) => $"{Path}/{id}/photo";

    /// <summary>Address that offers the other kinds for a scan.</summary>
    public static string ChooseHref(string id) => $"{Path}/{id}?{ChooseParam}=1";

    /// <summary>Maps the routes (antiforgery checked by the form binding).</summary>
    public static IEndpointRouteBuilder MapScanEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(Path, async (IFormCollection form, HttpContext ctx, DraftStore drafts, DraftReading reading,
            IImportJobScheduler jobs, CancellationToken ct) =>
        {
            var files = form.Files.Where(static f => f.Length > 0).ToList();
            return Results.LocalRedirect(files.Count > 0
                ? await TakePhotosAsync(files, form[AfterParam].ToString(), ctx, drafts, reading, jobs, ct).ConfigureAwait(false)
                : await TakeWordsAsync(form["text"].ToString().Trim(), form[AsField] == nameof(ScanKind.Recipe), ctx, drafts, reading, jobs, ct).ConfigureAwait(false));
        }).WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes));

        // The camera is open: the reader starts now, so it is up when the photo comes.
        _ = app.MapPost(ReadyPath, static async (HttpContext ctx, WarmReader reader) =>
        {
            ModelAccess.SetFor(ctx.RequestServices.CurrentHousehold().Id);
            await reader.PrepareAsync().ConfigureAwait(false);
            return Results.NoContent();
        });
        _ = app.MapGet(Path + "/{id}/photo", static (string id, HttpContext ctx, DraftStore drafts) =>
        {
            ctx.Response.Headers.CacheControl = "private, max-age=600";
            return drafts.ScanPhotoOf(id) is { } photo ? Results.File(photo.Path, photo.ContentType) : Results.NotFound();
        });

        _ = app.MapPost(Path + "/{id}", async (string id, [FromForm] string? kind, DraftStore drafts, IImportJobScheduler jobs, HistoryUndo history, CancellationToken ct) =>
        {
            var wasWalk = drafts.IsStock(id);
            var next = await ReadAsAsync(id, kind, drafts, jobs, ct).ConfigureAwait(false);
            if (wasWalk && !drafts.IsStock(id))
            {
                // It showed no food stores, so nothing of it came home.
                _ = history.UndoGroup(StockPutAway.GroupOf(id));
            }

            return Results.LocalRedirect(next);
        });
        return app.MapScanKeepEndpoints();
    }

    /// <summary>Tells apart what was pasted or typed, without a model.</summary>
    internal static Words Sort(string text)
    {
        var isNumber = text.Length is > 0 and <= ProductEndpoints.MaxCodeLength && text.All(static c => char.IsAsciiDigit(c) || c is ' ' or '-');
        return true switch
        {
            _ when text.Length == 0 => Words.Empty,
            _ when isNumber => Gtin.Normalise(text) is null ? Words.WrongNumber : Words.Barcode,
            _ when new DraftEndpoints.ShareInput(null, text, NoFiles).Link is not null => Words.Link,
            _ when text.Length <= MaxNameChars && !text.Contains('\n', StringComparison.Ordinal) => Words.Name,
            _ when ListText.IsList(text) => Words.ShoppingList,
            _ => Words.Text,
        };
    }

    private static async Task<string> TakeWordsAsync(
        string text, bool asRecipe, HttpContext ctx, DraftStore drafts, DraftReading reading, IImportJobScheduler jobs, CancellationToken ct)
    {
        var services = ctx.RequestServices;
        var input = new DraftEndpoints.ShareInput(null, text, NoFiles);
        return Sort(text) switch
        {
            Words.Empty => $"{Path}?{ProblemParam}=empty",
            Words.WrongNumber => $"{Path}?{ProblemParam}=number",
            Words.Barcode => ProductEndpoints.Check(
                text,
                services.GetRequiredService<IProductQuery>(),
                jobs,
                services.GetRequiredService<CheckedProductStore>(),
                services.GetRequiredService<TimeProvider>(),
                services.GetRequiredService<ILoggerFactory>()),
            Words.Name => SearchHref(text),
            Words.ShoppingList when !asRecipe && services.GetRequiredService<FeatureAreaStore>().Shows(FeatureArea.Shopping) =>
                ListText.SaysSo(text) && AddList(text, ctx) is { } entry
                    ? AddedHref(entry.Id)
                    : ShoppingScanEndpoints.PageHref(await drafts.CreateListAsync(text, ListText.Items(text), ct).ConfigureAwait(false)),
            Words.Link when NeedsScreenshots(input) => DraftEndpoints.InstagramAddress(input.Link!),
            Words.Link when !DraftEndpoints.IsSocial(input.Link) && (input.TextWithoutLink?.Length ?? 0) <= MaxNameChars
                && RecipeImportHelper.ValidateRecipeAddress(input.Link) is not null =>
                $"{Path}?{ProblemParam}=link",
            Words.Link or Words.Text or Words.ShoppingList or _ => await DraftEndpoints.StartAsync(input, drafts, reading, jobs, ct).ConfigureAwait(false),
        };
    }

    private static HistoryEntry? AddList(string text, HttpContext ctx) =>
        ScannedList.Add(
            ctx.RequestServices.CurrentHousehold(),
            ctx.RequestServices.GetRequiredService<OwnEntryDepartment>(),
            ListText.Items(text),
            ctx.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow(),
            Accounts.SignedIn.Account(ctx)?.Name);

    /// <summary>Why pasted or typed words cannot become a recipe (<c>/import</c>); null when they can.</summary>
    /// <param name="words">What was pasted or typed.</param>
    /// <param name="postUrl">The Instagram or TikTok post the words are the caption of, if any.</param>
    /// <param name="reading">Whether texts and posts can be read here.</param>
    public static TextRef? WhyNoRecipe(string? words, string? postUrl, DraftReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);
        var text = words?.Trim() ?? string.Empty;
        var input = HandedOver(text, postUrl);
        return Sort(text) switch
        {
            Words.Empty => new TextRef("Import.Error.Empty"),
            _ when DraftEndpoints.IsSocial(input.Link) => reading.Enabled ? null : new TextRef("Draft.Error.Off"),
            // A whole recipe with a link no page answers to is still a recipe.
            Words.Link => reading.Enabled && (input.TextWithoutLink?.Length ?? 0) > MaxNameChars
                ? null
                : RecipeImportHelper.ValidateRecipeAddress(input.Link),
            Words.Text or Words.ShoppingList => reading.Enabled ? null : new TextRef("Draft.Error.Off"),
            Words.WrongNumber or Words.Barcode or Words.Name or _ => new TextRef("Import.Error.NotWhole"),
        };
    }

    /// <summary>Starts adding words that <see cref="WhyNoRecipe"/> accepts; returns where to go on.</summary>
    public static Task<string> TakeRecipeAsync(
        string words, string? postUrl, DraftStore drafts, DraftReading reading, IImportJobScheduler jobs, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentNullException.ThrowIfNull(jobs);
        var input = HandedOver(words.Trim(), postUrl);
        return NeedsScreenshots(input)
            ? Task.FromResult(DraftEndpoints.InstagramAddress(input.Link!))
            : DraftEndpoints.StartAsync(input, drafts, reading, jobs, ct);
    }

    /// <summary>
    /// The words with the post they belong to. A link pasted there instead of a caption is what the
    /// person wants now; a whole caption stays the post's, also when it names a link.
    /// </summary>
    private static DraftEndpoints.ShareInput HandedOver(string words, string? postUrl)
    {
        var alone = new DraftEndpoints.ShareInput(null, words, NoFiles);
        return alone.Link is not null && (alone.TextWithoutLink?.Length ?? 0) <= MaxNameChars
            ? alone
            : new DraftEndpoints.ShareInput(postUrl, words, NoFiles);
    }

    /// <summary>Instagram gives no caption: straight to the screenshots, no job that can only fail.</summary>
    private static bool NeedsScreenshots(DraftEndpoints.ShareInput input) =>
        DraftEndpoints.IsInstagram(input.Link) && (input.TextWithoutLink?.Length ?? 0) <= MaxNameChars;

    /// <summary>The recipe list searching for a food: its answer per person stands above the recipes.</summary>
    public static string SearchHref(string name) => $"{RecipeListView.Page}?q={Uri.EscapeDataString(name)}";

    private static async Task<string> TakePhotosAsync(
        List<IFormFile> files, string? after, HttpContext ctx, DraftStore drafts, DraftReading reading, IImportJobScheduler jobs, CancellationToken ct)
    {
        if (EatingOut.MenuEndpoints.Check(files, reading) is { } problem)
        {
            return $"{Path}?{ProblemParam}={problem}";
        }

        var services = ctx.RequestServices;
        var whom = new ScanFor(
            MealPersonOf(ctx),
            services.GetRequiredService<Texts>().Language.BaseLanguage,
            services.GetRequiredService<FeatureAreaStore>().Shows(FeatureArea.Shopping),
            Accounts.SignedIn.Account(ctx)?.Name);
        var uploads = files.ConvertAll(static f => new DraftFile(f.FileName, f.ContentType, f.OpenReadStream()));
        try
        {
            return await drafts.CreateScanAsync(uploads, whom, after, ct).ConfigureAwait(false) is { } id
                ? PageHref(id, jobs.EnqueueRecognise(id).Id)
                : $"{Path}?{ProblemParam}=limit";
        }
        finally
        {
            foreach (var upload in uploads)
            {
                await upload.Content.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>Whose diary a dish goes to, as on the diary's own photo button; null when nobody's or without a diary.</summary>
    internal static string? MealPersonOf(HttpContext ctx) =>
        ctx.RequestServices.GetRequiredService<FeatureAreaStore>().Get().Offers(FeatureArea.Diary)
        && DiaryAccess.Visible(ctx, ctx.RequestServices.GetRequiredService<AudienceResolver>().People) is [var first, ..]
            ? first.Id
            : null;

    private static async Task<string> ReadAsAsync(string id, string? chosen, DraftStore drafts, IImportJobScheduler jobs, CancellationToken ct)
    {
        if (!drafts.IsScan(id) || !Enum.TryParse<ScanKind>(chosen, ignoreCase: true, out var kind) || !drafts.CanRead(id, kind))
        {
            return DraftStore.IsValidId(id) ? ChooseHref(id) : Path;
        }

        var before = drafts.ScanTargetOf(id);
        // A second tap on the same kind waits for the first.
        if (before?.Kind == kind && jobs.Find(before.JobId) is { IsFinished: false })
        {
            return PageHref(id);
        }

        if (kind == ScanKind.Stock && drafts.IsStock(id))
        {
            return PageHref(id);
        }

        // Reading costs more than recognising: sorting one photo again and again must not get around the cap.
        if (!drafts.CountRescan())
        {
            return $"{Path}?{ProblemParam}=limit";
        }

        _ = await ScanHandover.StartAsync(drafts, id, kind, (job, draft) => draft switch
        {
            _ when job == ImportJobKind.ReadMenu => jobs.EnqueueReadMenu(draft),
            _ when job == ImportJobKind.ExtractList => jobs.EnqueueExtractList(draft),
            _ when job == ImportJobKind.TakeStock => jobs.EnqueueTakeStock(draft),
            _ when job == ImportJobKind.ExtractReceipt => jobs.EnqueueExtractReceipt(draft),
            _ when job == ImportJobKind.ExtractLabel => jobs.EnqueueExtractLabel(draft),
            _ when job == ImportJobKind.MatchPlate => jobs.EnqueueMatchPlate(draft),
            _ => jobs.Find(jobs.RunInBackground(jobs.EnqueueExtractDraft(draft)))!,
        }, ct).ConfigureAwait(false);
        // Else the wrong reading would stay behind as an open draft. One still being read is dropped
        // by the worker once it is done (DraftStore.IsSuperseded).
        if (before is not null && jobs.Find(before.JobId) is not { IsFinished: false })
        {
            _ = jobs.TryDiscard(drafts, before.DraftId);
        }

        return PageHref(id);
    }
}
