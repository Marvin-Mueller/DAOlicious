using DAOlicious.Web.Diary;
using DAOlicious.Web.Shopping.Receipts;

namespace DAOlicious.Web.Import;

/// <summary>
/// Hands a scanned photo to the reader for what it shows (ADR 0095): the same folders, jobs and check
/// pages as when the photo is taken in that reader's own place.
/// </summary>
public static class ScanHandover
{
    /// <summary>The kinds a photo can be read as, in the order the page offers them.</summary>
    public static readonly IReadOnlyList<ScanKind> Readable = [ScanKind.Recipe, ScanKind.Menu, ScanKind.Meal, ScanKind.Package, ScanKind.ShoppingList, ScanKind.Receipt, ScanKind.Stock];

    /// <summary>
    /// Copies the photo for the reader of <paramref name="kind"/>, queues its job and remembers both.
    /// Null when no reader takes the photo as that.
    /// </summary>
    public static async Task<ScanTarget?> StartAsync(
        DraftStore drafts, string id, ScanKind kind, Func<ImportJobKind, string, ImportJob> enqueue, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentNullException.ThrowIfNull(enqueue);
        if (kind == ScanKind.Stock)
        {
            // No copy: the scan itself goes on collecting photos (ADR 0098).
            if (drafts.StartStock(id))
            {
                drafts.ClearScanTarget(id);
                drafts.SetStockJob(id, enqueue(ImportJobKind.TakeStock, id).Id);
            }

            return null;
        }

        if (await drafts.CopyScanForAsync(id, kind, ct).ConfigureAwait(false) is not { } draft)
        {
            return null;
        }

        drafts.EndStock(id);
        // A quick worker would else see the reader before it and drop this draft as superseded.
        drafts.ClearScanTarget(id);
        var target = new ScanTarget(kind, draft, enqueue(JobOf(kind), draft).Id);
        drafts.SetScanTarget(id, target);
        return target;
    }

    /// <summary>The check page of what the reader found, or null while there is nothing to check.</summary>
    public static string? CheckPage(DraftStore drafts, ScanTarget target)
    {
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentNullException.ThrowIfNull(target);
        var id = target.DraftId;
        return target.Kind switch
        {
            ScanKind.Recipe when drafts.Read(id) is not null => $"/import/draft/{id}",
            ScanKind.Menu when drafts.ReadMenu(id) is not null => $"{EatingOut.MenuEndpoints.PagePath}/draft/{id}",
            ScanKind.Meal when drafts.PlateDishOf(id, drafts.PlateOwner(id)) is not null => PlateDishEndpoints.PageHref(id),
            ScanKind.ShoppingList when drafts.ListLinesOf(id) is not null => Shopping.ShoppingScanEndpoints.PageHref(id),
            ScanKind.Receipt when drafts.ReceiptTextOf(id) is not null => $"{ReceiptCheck.PagePath}?{ReceiptUploadEndpoints.ReceiptParam}={id}",
            ScanKind.Package when drafts.LabelOf(id) is { Ingredients.Length: > 0 } label => Shopping.ProductLabelEndpoints.CheckHref(label.Barcode, id),
            ScanKind.Other or ScanKind.Food or ScanKind.Stock or _ => null,
        };
    }

    private static ImportJobKind JobOf(ScanKind kind) => kind switch
    {
        ScanKind.Menu => ImportJobKind.ReadMenu,
        ScanKind.Meal => ImportJobKind.MatchPlate,
        ScanKind.ShoppingList => ImportJobKind.ExtractList,
        ScanKind.Receipt => ImportJobKind.ExtractReceipt,
        ScanKind.Package => ImportJobKind.ExtractLabel,
        ScanKind.Recipe or ScanKind.Other or ScanKind.Food or ScanKind.Stock or _ => ImportJobKind.ExtractDraft,
    };
}
