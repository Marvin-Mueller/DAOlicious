using DAOlicious.Data;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Operations;

/// <summary>
/// "Download everything as a ZIP" from the privacy page. Behind the site password and
/// sign-in like every page; a plain GET, it changes nothing.
/// </summary>
public static class DataExportEndpoints
{
    /// <summary>Path of the download.</summary>
    public const string Path = "/daten/export";

    /// <summary>Maps <see cref="Path"/>.</summary>
    public static WebApplication MapDataExportEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // Version from the startup configuration, resolved once (not a handler parameter, see /ops/backup).
        var paths = app.Services.GetRequiredService<OpsPaths>();
        _ = app.MapGet(Path, (HttpContext ctx, IRecipeQuery recipes, RecipeExtrasStore extras, Profiles.ProfileStore people, Diary.DiaryStore diary,
            Household.HouseholdRegistry households, TimeProvider time, ILogger<DataExportMarker> logger) =>
        {
            var now = time.GetUtcNow();
            // Only the diaries this account may see (ADR 0025), never the whole file.
            var visibleDiary = Diary.DiaryAccess.Visible(ctx, people.GetAll()).SelectMany(p => diary.For(p.Id).Concat(diary.Tests(p.Id))).ToList();
            var file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"dao-export-{Guid.NewGuid():N}.zip");
            try
            {
                using var output = File.Create(file);
                _ = DataExport.Write(HouseholdFiles.Of(households.For(ctx)), paths.Version, recipes, extras.GetAll(), output, now, visibleDiary);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                File.Delete(file);
                DataExportMarker.LogFailed(logger, ex);
                return Results.Problem(statusCode: StatusCodes.Status500InternalServerError);
            }

            // Built in a temp file first, so a failure is a clean error instead of a cut download.
            var stream = new FileStream(
                file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 81920, FileOptions.DeleteOnClose);
            ctx.Response.Headers.CacheControl = "no-store";
            return Results.File(stream, "application/zip", $"daolicious-{now:yyyy-MM-dd}.zip");
        });

        return app;
    }
}

/// <summary>Log category of the export.</summary>
public sealed partial class DataExportMarker
{
    [LoggerMessage(Level = LogLevel.Error, Message = "Data export failed")]
    internal static partial void LogFailed(ILogger logger, Exception exception);
}
