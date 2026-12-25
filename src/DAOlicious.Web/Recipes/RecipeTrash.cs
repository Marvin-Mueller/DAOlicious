using DAOlicious.Data;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Deleting with undo (ADR 0013): a delete only marks the recipe in <c>recipe-extras.json</c>
/// and hides it; after <see cref="KeepDays"/> days the purge removes the DB row, its
/// downloaded image, own photos, voice recordings and extras for good. The purge runs at start-up and after
/// every delete, so no timer is needed.
/// </summary>
public sealed partial class RecipeTrash(
    IRecipeCommands commands,
    RecipeExtrasStore extras,
    RecipePhotoStore photos,
    RecipeVoiceStore voices,
    ShoppingListStore shopping,
    OpsPaths paths,
    TimeProvider time,
    ILogger<RecipeTrash> logger)
{
    /// <summary>Days a deleted recipe can still be restored.</summary>
    public const int KeepDays = 7;

    private const string ImageWebPrefix = "/recipe-images/";

    [LoggerMessage(Level = LogLevel.Information, Message = "Deleted recipe {RecipeId} (restorable)")]
    private static partial void LogDeleted(ILogger logger, string recipeId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Purged recipe {RecipeId}")]
    private static partial void LogPurged(ILogger logger, string recipeId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not remove file {File}")]
    private static partial void LogFileNotDeleted(ILogger logger, Exception ex, string file);

    /// <summary>Hides a recipe (restorable) and takes it off the shopping list.</summary>
    public void Delete(string recipeId)
    {
        extras.SetDeleted(recipeId, time.GetUtcNow());
        shopping.RemoveRecipe(recipeId);
        LogDeleted(logger, recipeId);
        _ = Purge();
    }

    /// <summary>Brings a deleted recipe back.</summary>
    public void Restore(string recipeId) => extras.SetDeleted(recipeId, null);

    /// <summary>Removes for good what was deleted more than <see cref="KeepDays"/> days ago; returns how many.</summary>
    public int Purge()
    {
        var due = time.GetUtcNow().AddDays(-KeepDays);
        var purged = 0;
        foreach (var entry in extras.GetAll().Values.Where(e => e.DeletedAt is { } at && at <= due))
        {
            var row = commands.Delete(entry.RecipeId);
            DeleteImage(paths.ImagesPath, row?.ImagePath, logger);
            foreach (var photo in entry.AllPhotoFiles)
            {
                photos.Delete(photo);
            }

            foreach (var voice in entry.Voices ?? [])
            {
                voices.Delete(voice);
            }

            extras.Remove(entry.RecipeId);
            LogPurged(logger, entry.RecipeId);
            purged++;
        }

        return purged;
    }

    /// <summary>
    /// Removes the recipe's downloaded image. Only plain file names under <c>/recipe-images/</c>
    /// are touched, so a stored path can never point outside the images folder.
    /// </summary>
    internal static void DeleteImage(string imagesPath, string? imagePath, ILogger logger)
    {
        if (imagePath?.StartsWith(ImageWebPrefix, StringComparison.Ordinal) != true)
        {
            return;
        }

        var name = imagePath[ImageWebPrefix.Length..];
        if (name.Length == 0 || name != Path.GetFileName(name) || name is "." or "..")
        {
            return;
        }

        try
        {
            File.Delete(Path.Combine(imagesPath, name));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The recipe is gone; a leftover image only costs space.
            LogFileNotDeleted(logger, ex, name);
        }
    }
}
