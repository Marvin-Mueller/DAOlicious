using DAOlicious.Data;
using DAOlicious.Web.Import;
using DAOlicious.Web.Journey;
using Microsoft.AspNetCore.Mvc;

namespace DAOlicious.Web.Operations;

/// <summary>
/// "Restore from the ZIP" on the privacy page: a plain form post with the export ZIP and a
/// confirmation box (it replaces the household's data). Behind the site password and sign-in
/// like the download, with antiforgery (form parameters). The outcome comes back as
/// <c>?restore=&lt;code&gt;</c> on the privacy page, which explains it.
/// </summary>
public static class DataRestoreEndpoints
{
    /// <summary>Path of the upload.</summary>
    public const string Path = "/data/import";

    /// <summary>Query key of the outcome on the privacy page.</summary>
    public const string ResultKey = "restore";

    /// <summary>Query key of the number of diary entries brought back.</summary>
    public const string DiaryKey = "diary";

    /// <summary>Maps <see cref="Path"/>.</summary>
    public static WebApplication MapDataRestoreEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        _ = app.MapPost(Path, (
            [FromForm] IFormFile? file,
            [FromForm] string? confirm,
            IRecipeQuery recipes,
            IImportJobScheduler jobs,
            Profiles.ProfileStore people,
            Diary.DiaryStore diary,
            HttpContext context,
            Household.HouseholdRegistry households,
            DraftStore drafts,
            TimeProvider time,
            ILogger<DataRestoreMarker> logger) =>
        {
            if (file is null || file.Length == 0)
            {
                return Back("leer");
            }

            if (confirm != "ja")
            {
                return Back("bestaetigen");
            }

            if (file.Length > DataRestore.MaxZipBytes)
            {
                return Back("gross");
            }

            RestoreResult result;
            try
            {
                using var stream = file.OpenReadStream();
                result = DataRestore.Restore(HouseholdFiles.Of(households.For(context)), stream, time.GetUtcNow());
                // The restore replaces the store files itself, past the stores.
                households.For(context).Folder.Stamp.Bump();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                DataRestoreMarker.LogFailed(logger, ex);
                return Back("fehler");
            }

            if (result.Problem is { } problem)
            {
                return Back(problem switch
                {
                    RestoreProblem.TooLarge => "gross",
                    RestoreProblem.NotAnExport => "fremd",
                    RestoreProblem.Unreadable or _ => "kaputt",
                });
            }

            // The app has the text of the journey's recipes, but the list and our versions need them to be the household's.
            foreach (var recipe in result.Recipes)
            {
                JourneyTaking.Take(context.RequestServices, recipe.Id);
            }

            var (queued, own, missing) = QueueMissing(result, recipes, jobs, drafts);
            var (ours, oursSkipped) = QueueOurs(result, recipes, jobs, drafts);
            // Diary entries only for people this account may see; the people were just restored.
            var visible = Diary.DiaryAccess.Visible(context, people.GetAll()).Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
            var entries = diary.Restore(result.Diary ?? [], visible, time.GetUtcNow());
            DataRestoreMarker.LogRestored(logger, result.Files, queued, own, missing, entries);
            DataRestoreMarker.LogOursQueued(logger, ours, oursSkipped);
            return Results.LocalRedirect(
                $"/privacy?{ResultKey}=ok&recipes={queued}&own={own}&missing={missing}&{DiaryKey}={entries}#privacy-restore");
        }).WithMetadata(new RequestSizeLimitAttribute(DataRestore.MaxZipBytes + (1024 * 1024)));

        return app;
    }

    /// <summary>
    /// For every listed recipe that is not in the recipe DB: queues a normal import when it
    /// has a link that the import accepts, else stores it again from its text (own recipes:
    /// a ready draft under the old id, rated anew by the ingest). Returns how many links were
    /// queued, how many own recipes are being stored and how many stay missing (no link and
    /// no usable text).
    /// </summary>
    public static (int Queued, int Own, int Missing) QueueMissing(
        RestoreResult result, IRecipeQuery recipes, IImportJobScheduler jobs, DraftStore drafts)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(drafts);

        int queued = 0, own = 0, missing = 0;
        HashSet<string> seen = [with(StringComparer.OrdinalIgnoreCase)];
        foreach (var recipe in result.Recipes)
        {
            if (recipes.GetById(recipe.Id) is not null)
            {
                continue;
            }

            if (!recipe.IsOwnText && recipe.SourceUrl is { Length: > 0 } url && RecipeImportHelper.ValidateRecipeAddress(url) is null)
            {
                // The same link listed twice is imported once (the queue runs one by one anyway).
                if (seen.Add(url))
                {
                    _ = jobs.EnqueueRecipe(url);
                    queued++;
                }
            }
            else if (recipe.CanBeStoredFromText)
            {
                _ = jobs.EnqueueSaveDraft(drafts.CreateRestored(recipe.ToDraft()));
                own++;
            }
            else
            {
                missing++;
            }
        }

        return (queued, own, missing);
    }

    /// <summary>
    /// For every listed recipe with our version (<c>ours</c>) that the household does
    /// not keep yet: saves it again as our version, after the recipe itself. The queue runs one
    /// job after the other, so call this after <see cref="QueueMissing"/>: the import of the
    /// original is done before our version is saved on top. Only for recipes that will be there
    /// under the same id (<see cref="ComesBackUnderSameId"/>); the others are counted as skipped.
    /// </summary>
    public static (int Queued, int Skipped) QueueOurs(RestoreResult result, IRecipeQuery recipes, IImportJobScheduler jobs, DraftStore drafts)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(drafts);

        int queued = 0, skipped = 0;
        HashSet<string> seen = [with(StringComparer.OrdinalIgnoreCase)];
        foreach (var recipe in result.Recipes.Where(r => r.CanRestoreOurs && seen.Add(r.Id)))
        {
            var current = recipes.GetById(recipe.Id);
            if (current is { Own: not null })
            {
                continue;
            }

            if (current is null && !ComesBackUnderSameId(recipe))
            {
                skipped++;
                continue;
            }

            _ = jobs.EnqueueSaveDraft(drafts.CreateOwnVersion(recipe.OursDraft(current?.RestTimeMinutes)));
            queued++;
        }

        return (queued, skipped);
    }

    /// <summary>
    /// True when <see cref="QueueMissing"/> brings a missing recipe back under its old id: stored
    /// again from its text (same id), or imported from its link when the old id is the one the
    /// ingest derives from a link (<c>web-…</c> or <c>chefkoch-…</c>, <c>recipe_id_for_url</c>).
    /// Ids of other origins may come back under another id, so our version has nothing to sit on.
    /// </summary>
    internal static bool ComesBackUnderSameId(RestoreRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return !recipe.IsOwnText && recipe.SourceUrl is { Length: > 0 } url && RecipeImportHelper.ValidateRecipeAddress(url) is null
            ? recipe.Id.StartsWith("web-", StringComparison.Ordinal) || recipe.Id.StartsWith("chefkoch-", StringComparison.Ordinal)
            : recipe.CanBeStoredFromText;
    }

    private static IResult Back(string code) => Results.LocalRedirect($"/privacy?{ResultKey}={code}#privacy-restore");
}

/// <summary>Log category of the restore.</summary>
public sealed partial class DataRestoreMarker
{
    [LoggerMessage(Level = LogLevel.Error, Message = "Data restore failed")]
    internal static partial void LogFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Data restored: {Files} files, {Queued} recipes queued, {Own} own recipes stored again, {Missing} recipes missing, {DiaryEntries} diary entries added")]
    internal static partial void LogRestored(ILogger logger, int files, int queued, int own, int missing, int diaryEntries);

    [LoggerMessage(Level = LogLevel.Information, Message = "Data restore: {Ours} own versions queued to be saved again, {Skipped} skipped (their recipe does not come back under the same id)")]
    internal static partial void LogOursQueued(ILogger logger, int ours, int skipped);
}
