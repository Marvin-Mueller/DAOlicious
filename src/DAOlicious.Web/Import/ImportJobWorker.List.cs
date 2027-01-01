using DAOlicious.Web.Household;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Import;

/// <summary>A photographed shopping list: read, and when nothing in it is in doubt, on ours at once.</summary>
public sealed partial class ImportJobWorker
{
    private async Task<ImportOutcome> ReadListAsync(IServiceScope scope, IRecipeImporter importer, ImportJob job, CancellationToken ct)
    {
        var drafts = DraftsOf(scope, job);
        var id = job.DraftId!;
        var outcome = await ExtractAsync(drafts, importer, id, ct).ConfigureAwait(false);
        if (outcome.IsSuccess && !drafts.ListHasGaps(id) && drafts.ListLinesOf(id) is { } lines && drafts.ScanBehind(id) is { } scan
            && HouseholdOf(scope, job) is { } household && scope.ServiceProvider.GetService<SharedRecipes>() is { } shared)
        {
            var departments = new OwnEntryDepartment(
                new FailSafeRecipeQuery(shared.For(household.Id).Query, logger), household.Aisles, scope.ServiceProvider.GetRequiredService<ILogger<OwnEntryDepartment>>());
            var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();
            // Nothing new on it: its check page says that everything is there already.
            if (ScannedList.Add(household, departments, lines, now, drafts.ScannedBy(scan), scan) is { } entry)
            {
                drafts.SetAddedFrom(scan, entry.Id);
                drafts.Delete(id);
            }
        }

        return outcome;
    }

    private static HouseholdStores? HouseholdOf(IServiceScope scope, ImportJob job) =>
        scope.ServiceProvider.GetService<HouseholdRegistry>()?.Find(job.HouseholdId ?? HouseholdRegistry.HomeId);
}
