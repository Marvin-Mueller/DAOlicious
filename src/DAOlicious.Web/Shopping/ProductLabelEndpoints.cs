using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using DAOlicious.Web.Shopping.Receipts;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// "Photograph the label" in the scan sheet (scanner-label-photo):
/// for a barcode Open Food Facts does not know or has no German list for, the photo becomes a
/// label folder of the draft store and is read by the ingest in the background (one Claude
/// request). The sheet then shows what was read for checking; only the checked text is rated,
/// by the save job, into the household's own label row of the barcode (never another
/// household's answer). Both routes refuse a barcode Open Food Facts has a German list for: the
/// sheet offers the photo only without one, and a stale sheet or a hand-made request must not
/// put free text next to a rated list. Everything ends back on the list with the sheet open.
/// Antiforgery is checked by the form binding.
/// </summary>
public static class ProductLabelEndpoints
{
    /// <summary>Upload route of the photo.</summary>
    public const string PhotoPath = "/shopping/label";

    /// <summary>Route that saves the checked text.</summary>
    public const string SavePath = "/shopping/label/save";

    /// <summary>Query key of the label folder whose text is read or checked.</summary>
    public const string LabelParam = "label";

    /// <summary>Query key of a problem with the photo (empty, type, large, off) or the text (list).</summary>
    public const string ProblemParam = "label-problem";

    /// <summary>The allergens a "may contain" statement can name (the EU's 14, wheat, rye, buckwheat, pine nuts and the legumes, as the ingest maps them).</summary>
    public static readonly IReadOnlyList<FoodTraits> TraceTraits =
    [
        FoodTraits.Gluten, FoodTraits.Crustaceans, FoodTraits.Egg, FoodTraits.Fish, FoodTraits.Peanut,
        FoodTraits.Soy, FoodTraits.Milk, FoodTraits.TreeNuts, FoodTraits.Celery, FoodTraits.Mustard,
        FoodTraits.Sesame, FoodTraits.Sulphites, FoodTraits.Lupin, FoodTraits.Molluscs,
        FoodTraits.Wheat, FoodTraits.Rye, FoodTraits.Buckwheat, FoodTraits.PineNuts,
        FoodTraits.Pea, FoodTraits.Lentil, FoodTraits.Chickpea, FoodTraits.Bean, FoodTraits.Fenugreek, FoodTraits.Legumes,
    ];

    private static readonly HashSet<string> TraceNames = [.. TraceTraits.Select(t => t.ToString())];

    /// <summary>Maps both routes.</summary>
    public static IEndpointRouteBuilder MapProductLabelEndpoints(this IEndpointRouteBuilder app)
    {
        _ = app.MapPost(PhotoPath, async (IFormCollection form, DraftStore drafts, DraftReading reading,
            IProductQuery products, IImportJobScheduler jobs, CancellationToken ct) =>
            Results.LocalRedirect(await UploadAsync(form, drafts, reading, products, jobs, ct).ConfigureAwait(false)))
            .WithMetadata(new RequestSizeLimitAttribute(DraftEndpoints.MaxFileBytes + (1024 * 1024)));
        _ = app.MapPost(SavePath, (IFormCollection form, DraftStore drafts, IProductQuery products, IImportJobScheduler jobs,
            CheckedProductStore history, TimeProvider time, ILoggerFactory logs) =>
        {
            // A barcode was remembered when it was scanned; a package without one is first known here.
            if (drafts.LabelBarcodeOf(form["id"]) is { } barcode && Gtin.IsOwn(barcode))
            {
                ProductEndpoints.Remember(barcode, history, time, logs);
            }

            return Results.LocalRedirect(Save(form, drafts, products, jobs));
        });
        return app;
    }

    /// <summary>The sheet with what was read from a label, to check.</summary>
    public static string CheckHref(string barcode, string labelId) =>
        $"{ShoppingEndpoints.PagePath}?{ProductEndpoints.ScanParam}={barcode}&{LabelParam}={labelId}";

    /// <summary>Stores the photo for the barcode <c>code</c>, starts reading it and returns where the sheet goes.</summary>
    public static async Task<string> UploadAsync(IFormCollection form, DraftStore drafts, DraftReading reading,
        IProductQuery products, IImportJobScheduler jobs, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentNullException.ThrowIfNull(reading);
        ArgumentNullException.ThrowIfNull(products);
        ArgumentNullException.ThrowIfNull(jobs);
        if (Gtin.Normalise(form["code"].ToString()) is not { } barcode)
        {
            return ProductEndpoints.StartAddress;
        }

        var address = $"{ShoppingEndpoints.PagePath}?{ProductEndpoints.ScanParam}={barcode}";
        if (HasGermanList(products, barcode))
        {
            return address;
        }

        var file = form.Files.GetFile("file");
        var problem = reading.Enabled ? ReceiptUploadEndpoints.Problem(file) : "off";
        if (problem is not null)
        {
            return $"{address}&{ProblemParam}={problem}";
        }

        var upload = new DraftFile(file!.FileName, file.ContentType, file.OpenReadStream());
        await using (upload.Content.ConfigureAwait(false))
        {
            var id = await drafts.CreateLabelAsync([upload], barcode, ct).ConfigureAwait(false);
            var job = jobs.EnqueueExtractLabel(id);
            return $"{address}&{LabelParam}={id}&{ProductEndpoints.JobParam}={job.Id}";
        }
    }

    /// <summary>Stores the checked text of the label folder <c>id</c> and starts rating it.</summary>
    public static string Save(IFormCollection form, DraftStore drafts, IProductQuery products, IImportJobScheduler jobs)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentNullException.ThrowIfNull(products);
        ArgumentNullException.ThrowIfNull(jobs);
        var id = form["id"].ToString();
        if (drafts.LabelBarcodeOf(id) is not { } barcode)
        {
            return ProductEndpoints.StartAddress;
        }

        var address = $"{ShoppingEndpoints.PagePath}?{ProductEndpoints.ScanParam}={barcode}";
        if (HasGermanList(products, barcode))
        {
            drafts.DeleteLabel(id);
            return address;
        }

        var label = new ProductLabel(
            barcode,
            form["name"].ToString(),
            form["brand"].ToString(),
            form["quantity"].ToString(),
            form["serving"].ToString(),
            form["ingredients"].ToString(),
            [.. form["traces"].OfType<string>()]);
        if (string.IsNullOrWhiteSpace(label.Ingredients))
        {
            return $"{address}&{LabelParam}={id}&{ProblemParam}=list";
        }

        _ = drafts.SaveLabel(id, label, TraceNames);
        var job = jobs.EnqueueSaveLabel(id, barcode);
        return $"{address}&{ProductEndpoints.JobParam}={job.Id}";
    }

    /// <summary>Whether Open Food Facts has a rated German list for the barcode (then no label photo).</summary>
    internal static bool HasGermanList(IProductQuery products, string barcode) =>
        products.Find(barcode) is { FromLabel: false, State: ProductState.Ok };
}
