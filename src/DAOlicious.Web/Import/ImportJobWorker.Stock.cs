using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Import;

/// <summary>A walk along the shelves: what a reading or a barcode names for certain goes home at once.</summary>
public sealed partial class ImportJobWorker
{
    private async Task<ImportOutcome> TakeStockAsync(IServiceScope scope, IRecipeImporter importer, ImportJob job, CancellationToken ct)
    {
        var outcome = await importer.ExtractDraftAsync(DraftsOf(scope, job).FolderOf(job.DraftId!), ct).ConfigureAwait(false);
        PutAway(scope, job, job.DraftId!);
        return outcome;
    }

    private async Task<ImportOutcome> LookUpProductAsync(IServiceScope scope, IRecipeImporter importer, ImportJob job, CancellationToken ct)
    {
        var barcode = job.Barcode ?? string.Empty;
        var outcome = await importer.ImportProductAsync(barcode, ct).ConfigureAwait(false);
        if (outcome.IsSuccess && HouseholdOf(scope, job) is not null && DraftsOf(scope, job) is var drafts)
        {
            foreach (var walk in drafts.OpenStocks().Where(w => drafts.StockCodes(w).Contains(barcode, StringComparer.Ordinal)))
            {
                PutAway(scope, job, walk);
            }
        }

        return outcome;
    }

    private void PutAway(IServiceScope scope, ImportJob job, string walk)
    {
        if (HouseholdOf(scope, job) is not { } household || scope.ServiceProvider.GetService<SharedRecipes>() is not { } shared)
        {
            return;
        }

        var recipes = household.Recipes ?? shared.For(household.Id);
        // Outside a request the plain query is household one's.
        var products = job.HouseholdId is null ? scope.ServiceProvider.GetRequiredService<IProductQuery>() : recipes.Products;
        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();
        var today = scope.ServiceProvider.GetRequiredService<AudienceResolver>().Today();
        _ = StockPutAway.Sure(
            walk, DraftsOf(scope, job), new StockList(products, household.Pantry, DepartmentsOf(scope, household, recipes)), household, now, today);
    }

    private OwnEntryDepartment DepartmentsOf(IServiceScope scope, HouseholdStores household, HouseholdRecipes recipes) => new(
        new FailSafeRecipeQuery(recipes.Query, logger), household.Aisles, scope.ServiceProvider.GetRequiredService<ILogger<OwnEntryDepartment>>());
}
