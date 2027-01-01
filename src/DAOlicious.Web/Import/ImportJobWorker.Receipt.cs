using DAOlicious.Web.History;
using DAOlicious.Web.Shopping.Abroad;
using DAOlicious.Web.Shopping.Receipts;

namespace DAOlicious.Web.Import;

/// <summary>
/// A photographed receipt: read for its check page. An export slip with its customs stamp that belongs to
/// one slip of the household needs no check, it is marked at once and the history undoes it.
/// </summary>
public sealed partial class ImportJobWorker
{
    private async Task<ImportOutcome> ReadReceiptAsync(IServiceScope scope, IRecipeImporter importer, ImportJob job, CancellationToken ct)
    {
        var drafts = DraftsOf(scope, job);
        var id = job.DraftId!;
        var outcome = await ExtractAsync(drafts, importer, id, ct).ConfigureAwait(false);
        if (outcome.IsSuccess && drafts.PaperSlipOf(id) is PaperStamp.Stamped && HouseholdOf(scope, job) is { } household
            && PaperSlip.Find(household.ExportSlips.All(), household.Markets.Favourites(), ReceiptText.Read(drafts.ReceiptTextOf(id))).Sure is { } slip)
        {
            var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();
            var scan = drafts.ScanBehind(id);
            var entry = household.Record(
                HistorySource.Slip, now, () => household.ExportSlips.Stamp(slip.Id, stamped: true, now), scan is null ? null : drafts.ScannedBy(scan), slip.Market);
            if (entry is not null && scan is not null)
            {
                drafts.SetAddedFrom(scan, entry.Id);
                drafts.Delete(id);
            }
        }

        return outcome;
    }
}
