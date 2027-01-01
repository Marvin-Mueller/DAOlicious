using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.History;
using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Import;

/// <summary>
/// The camera that stays open (ADR 0098): js/pages/scan-keep.js asks here how far a photo is, and
/// sends the stills and barcodes of a walk along the shelves. Nothing here waits for a model.
/// </summary>
public static class ScanKeepEndpoints
{
    /// <summary>Form field with the ticked lines of a walk (<see cref="StockLine.Id"/>).</summary>
    public const string FoodField = "food";

    private static readonly Lock QueueLock = new();

    /// <summary>What the open camera shows of a scan.</summary>
    /// <param name="Phase">Name of the <see cref="ScanPhase"/>, in lower case.</param>
    /// <param name="Title">What it is, in the person's language.</param>
    /// <param name="Href">Where a tap leads.</param>
    /// <param name="Foods">Foods found on a walk so far.</param>
    /// <param name="Full">No further photo is taken.</param>
    /// <param name="Unread">Photos of the walk that are still to be read.</param>
    /// <param name="Added">What was added from it, for the message.</param>
    /// <param name="Asks">How much of the walk the person has to answer at the end.</param>
    /// <param name="Refused">The photo or barcode just sent was not taken.</param>
    /// <param name="Things">Scans of what else the photo showed.</param>
    internal sealed record State(
        string Phase, string Title, string? Href, IReadOnlyList<string>? Foods = null, bool Full = false, int Unread = 0, bool Refused = false, AddedPart? Added = null, int Asks = 0,
        IReadOnlyList<string>? Things = null);

    /// <summary>Address that has the walk's unread photos read again.</summary>
    public static string AgainHref(string id) => $"{ScanEndpoints.PageHref(id)}/again";

    /// <summary>Address the walk's checked list is posted to.</summary>
    public static string TakeHref(string id) => $"{ScanEndpoints.PageHref(id)}/stock";

    /// <summary>Maps the routes (antiforgery checked by the form binding).</summary>
    public static IEndpointRouteBuilder MapScanKeepEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapGet(ScanEndpoints.Path + "/{id}/state", (string id, Guid? job, [AsParameters] Tools tools) =>
            Results.Json(StateOf(id, job, tools) with { Things = [.. tools.Drafts.ThingsOf(tools.Drafts.ThingsBehind(id)).Where(thing => thing != id && thing != tools.Drafts.ScanJoined(id))] }));

        _ = app.MapPost(ScanEndpoints.Path + "/{id}/photos", async (string id, IFormCollection form, [AsParameters] Tools tools, CancellationToken ct) =>
        {
            var files = form.Files.Where(static f => f.Length > 0).Take(1).ToList();
            if (files.Count == 0 || EatingOut.MenuEndpoints.Check(files, tools.Reading) is not null)
            {
                return Results.Text("photo", statusCode: StatusCodes.Status400BadRequest);
            }

            var content = files[0].OpenReadStream();
            await using (content.ConfigureAwait(false))
            {
                var added = await tools.Drafts.AddStockPhotoAsync(id, new DraftFile(files[0].FileName, files[0].ContentType, content), ct).ConfigureAwait(false);
                if (added == StockAdd.Taken)
                {
                    ReadOn(id, tools);
                }

                return Results.Json(StateOf(id, null, tools) with { Refused = added != StockAdd.Taken });
            }
        }).WithMetadata(new RequestSizeLimitAttribute(DraftEndpoints.MaxFileBytes + (1024 * 1024)));

        _ = app.MapPost(ScanEndpoints.Path + "/{id}/codes", (string id, [FromForm] string? code, [AsParameters] Tools tools,
            CheckedProductStore history, AudienceResolver audiences, TimeProvider time, ILoggerFactory logs) =>
        {
            var added = StockAdd.Gone;
            if (tools.Drafts.IsStock(id) && Gtin.Normalise(code) is { } barcode)
            {
                _ = ProductEndpoints.LookUp(barcode, tools.Products, tools.Jobs, history, time, logs);
                added = tools.Drafts.AddStockCode(id, barcode);
                tools.Drafts.SetStockProducts(id, tools.Stock.ProductsOf(id, tools.Drafts).Select(static p => p.Name));
                // A product known already; any other goes home when its lookup ends (ImportJobWorker).
                _ = StockPutAway.Sure(id, tools.Drafts, tools.Stock, tools.Http.RequestServices.CurrentHousehold(), time.GetUtcNow(), audiences.Today());
            }

            return Results.Json(StateOf(id, null, tools) with { Refused = added != StockAdd.Taken });
        });

        _ = app.MapPost(ScanEndpoints.Path + "/{id}/again", (string id, [FromForm] string? again, [AsParameters] Tools tools) =>
        {
            if (again is not null && tools.Drafts.IsStock(id) && tools.Drafts.StockUnread(id) > 0 && !IsBusy(id, tools.Drafts, tools.Jobs, tools.Stock))
            {
                ReadOn(id, tools);
            }

            return Results.LocalRedirect(ScanEndpoints.PageHref(id));
        });

        _ = app.MapPost(ScanEndpoints.Path + "/{id}/stock", (string id, IFormCollection form, [AsParameters] Tools tools,
            AudienceResolver audiences, TimeProvider time) =>
        {
            // What is still being read or looked up would go with the walk.
            if (!tools.Drafts.IsStock(id) || IsBusy(id, tools.Drafts, tools.Jobs, tools.Stock))
            {
                return Results.LocalRedirect(ScanEndpoints.PageHref(id));
            }

            // Only names the server listed itself, never one from the form.
            var ticked = form[FoodField].ToHashSet(StringComparer.Ordinal);
            var seen = tools.Stock.Of(id, tools.Drafts).Where(l => ticked.Contains(l.Id)).ToList();
            _ = StockPutAway.Take(id, seen, tools.Drafts, tools.Http.RequestServices.CurrentHousehold(), time.GetUtcNow(), audiences.Today());
            tools.Drafts.Delete(id);
            return Results.LocalRedirect(PantryEndpoints.PagePath);
        });

        return app;
    }

    /// <summary>What every route here needs.</summary>
    internal sealed record Tools(
        DraftStore Drafts, DraftReading Reading, IImportJobScheduler Jobs, IProductQuery Products, StockList Stock, Texts Texts, HttpContext Http);

    /// <summary>
    /// Queues reading the new photo, unless a job that has not begun will read it anyway. One that is
    /// running may have looked into the folder already.
    /// </summary>
    private static void ReadOn(string id, Tools tools)
    {
        lock (QueueLock)
        {
            if (tools.Drafts.StockJob(id) is not { } last || tools.Jobs.Find(last) is not { State: ImportJobState.Queued })
            {
                tools.Drafts.SetStockJob(id, tools.Jobs.EnqueueTakeStock(id).Id);
            }
        }
    }

    private static State StateOf(string id, Guid? job, Tools tools)
    {
        var progress = ScanProgress.Of(id, job, tools.Drafts, tools.Jobs);
        var (phase, _, href) = progress;
#pragma warning disable CA1308 // A name for the script, not a comparison.
        var name = phase.ToString().ToLowerInvariant();
#pragma warning restore CA1308
        var title = NameOf(id, progress, tools.Drafts, tools.Texts);
        if (phase != ScanPhase.Stock)
        {
            return new State(name, title, href, Added: AddedOf(id, phase, tools));
        }

        var lines = tools.Stock.Of(id, tools.Drafts);
        var unknown = tools.Stock.IsLookingUp(id, tools.Drafts, tools.Jobs) ? 0 : tools.Stock.UnknownCodes(id, tools.Drafts).Count;
        return new State(name, title, href, [.. lines.Select(static l => l.Text)], tools.Drafts.IsStockFull(id), tools.Drafts.StockUnread(id),
            Added: AddedOf(id, phase, tools), Asks: lines.Count(static l => l.IsOpen) + unknown);
    }

    /// <summary>What a row calls a scan: what it is, as soon as that is known.</summary>
    internal static string NameOf(string id, ScanProgress progress, DraftStore drafts, Texts texts) => (progress.Kind, progress.Phase) switch
    {
        (ScanKind.Recipe, ScanPhase.Ready) => RecipeTitle(id, drafts) ?? texts.Text(TitleOf(ScanKind.Recipe)),
        (ScanKind.Food, _) when drafts.ScanOf(id)?.Foods is [var food, ..] => $"{food.Text}?",
        ({ } known, _) => texts.Text(TitleOf(known)),
        (null, ScanPhase.Ask) => texts["Recognise.What"],
        _ => texts["Recognise.Working"],
    };

    private static AddedPart? AddedOf(string id, ScanPhase phase, Tools tools) =>
        phase is ScanPhase.Added or ScanPhase.Stock && tools.Drafts.AddedFrom(id) is { } entry
            ? AddedPart.Find(tools.Http, entry, tools.Texts)
            : null;

    /// <summary>What the read recipe is called, so two of them can be told apart in the rows.</summary>
    private static string? RecipeTitle(string id, DraftStore drafts) =>
        drafts.ScanTargetOf(id) is { } target && drafts.Read(target.DraftId)?.Title is { Length: > 0 } title ? title : null;

    /// <summary>True while photos of a walk are read or its barcodes are looked up.</summary>
    public static bool IsBusy(string id, DraftStore drafts, IImportJobScheduler jobs, StockList stock)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(stock);
        return (drafts.StockJob(id) is { } last && jobs.Find(last) is { IsFinished: false }) || stock.IsLookingUp(id, drafts, jobs);
    }

    /// <summary>True when everything a walk saw is decided, so there is nothing left to ask.</summary>
    public static bool IsSettled(string id, DraftStore drafts, IImportJobScheduler jobs, StockList stock)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentNullException.ThrowIfNull(stock);
        return !IsBusy(id, drafts, jobs, stock) && drafts.StockUnread(id) == 0 && drafts.StockTaken(id).Count > 0
            && stock.UnknownCodes(id, drafts).Count == 0 && !stock.Of(id, drafts).Any(static l => l.IsOpen);
    }

    /// <summary>A kind's name.</summary>
    public static TextRef TitleOf(ScanKind kind) => kind switch
    {
        ScanKind.Recipe => new TextRef("Recognise.Recipe"),
        ScanKind.Menu => new TextRef("EatingOut.Tab.Menu"),
        ScanKind.Meal => new TextRef("Menu.Review.Dish"),
        ScanKind.Package => new TextRef("Recognise.Package"),
        ScanKind.Food => new TextRef("Recognise.Food"),
        ScanKind.ShoppingList => new TextRef("Shopping.Title"),
        ScanKind.Receipt => new TextRef("Recognise.Receipt"),
        ScanKind.Stock => new TextRef("Stock.Title"),
        ScanKind.Other or _ => new TextRef("Recognise.What"),
    };
}
