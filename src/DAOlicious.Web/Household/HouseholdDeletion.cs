using DAOlicious.Web.Accounts;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Household;

/// <summary>
/// Deletes a further household for good (wish 17f stage 2, ADR 0036 amendment): its recipe
/// memberships first, while everything else is still there (so a failure can be retried), then
/// its accounts, so nobody signs in to it any more, its index entry and cached stores, own photos
/// and the images of rows no other household has, and its folder last. Household one and the agent's demo household are never deleted. Backups keep the data
/// about 14 days, as for deleted recipes.
/// </summary>
/// <param name="registry">The households.</param>
/// <param name="accounts">The accounts of every household.</param>
/// <param name="shared">The shared recipe DB.</param>
/// <param name="paths">Where the downloaded recipe images live.</param>
/// <param name="logger">Logs what was deleted, never names or content.</param>
public sealed partial class HouseholdDeletion(
    HouseholdRegistry registry, AccountStore accounts, SharedRecipes shared, OpsPaths paths, ILogger<HouseholdDeletion> logger)
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Deleted household {HouseholdId}: {Accounts} accounts, {Recipes} recipe memberships")]
    private static partial void LogDeleted(ILogger logger, string householdId, int accounts, int recipes);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not take household {HouseholdId} out of the recipe DB; it stays listed for another try")]
    private static partial void LogPurgeFailed(ILogger logger, Exception ex, string householdId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not remove a photo of deleted household {HouseholdId}")]
    private static partial void LogPhotoLeft(ILogger logger, Exception ex, string householdId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not remove the folder of deleted household {HouseholdId}")]
    private static partial void LogFolderLeft(ILogger logger, Exception ex, string householdId);

    /// <summary>
    /// Whether <paramref name="me"/> may delete <paramref name="householdId"/>: a further
    /// household that is their own, or any further one for an account of household one (abuse).
    /// </summary>
    public static bool MayDelete(Account me, string? householdId)
    {
        ArgumentNullException.ThrowIfNull(me);

        return householdId is { Length: > 0 } id
            && id is not (HouseholdRegistry.HomeId or HouseholdRegistry.DemoId)
            && (HouseholdInvites.HouseholdOf(me) == id || HouseholdInvites.IsOperator(me));
    }

    /// <summary>What a person types to confirm: the household's name, or its id when it has none.</summary>
    public static string ConfirmWord(HouseholdEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return string.IsNullOrWhiteSpace(entry.Name) ? entry.Id : entry.Name;
    }

    /// <summary>Whether <paramref name="typed"/> confirms deleting <paramref name="entry"/> (case and outer spaces ignored).</summary>
    public static bool IsConfirmed(HouseholdEntry entry, string? typed) =>
        string.Equals(typed?.Trim(), ConfirmWord(entry), StringComparison.OrdinalIgnoreCase);

    /// <summary>The listed further household with this id, or null.</summary>
    public HouseholdEntry? Find(string? householdId) => registry.Index?.Find(householdId);

    /// <summary>Every further household, oldest first (none when this app keeps only household one).</summary>
    public IReadOnlyList<HouseholdEntry> All() => registry.Index?.All() ?? [];

    /// <summary>
    /// Deletes the household for good. The step that can fail (the shared recipe DB) runs first,
    /// so a failure leaves the household listed, with its accounts, and deletable again; after
    /// that, photos, images and the folder are best-effort and never stop the folder's removal.
    /// </summary>
    public HouseholdDeleteResult Delete(string householdId)
    {
        if (householdId is HouseholdRegistry.HomeId or HouseholdRegistry.DemoId
            || registry.Index is not { } index
            || registry.Find(householdId) is not { } household)
        {
            return HouseholdDeleteResult.NotListed;
        }

        var photos = household.Extras.GetAll().Values.SelectMany(e => e.AllPhotoFiles).ToList();
        var photoStore = shared.For(householdId).Photos;
        // The recipe DB first, the only step that can fail for reasons outside this app (busy or
        // broken DB): on a failure the household, its accounts and its folder are all still
        // there, so its own people can try again.
        IReadOnlyList<DAOlicious.Data.RecipeDeletion> recipes;
        try
        {
            recipes = shared.DeleteHousehold(householdId);
        }
#pragma warning disable CA1031 // Any failure (busy or broken DB, full volume) must keep the household listed for a retry.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogPurgeFailed(logger, ex, householdId);
            return HouseholdDeleteResult.Failed;
        }

        var removedAccounts = accounts.DeleteHousehold(householdId);
        if (index.Remove(householdId) is null)
        {
            // A parallel delete removed it meanwhile; its folder goes there.
            return HouseholdDeleteResult.NotListed;
        }

        registry.Forget(householdId);
        foreach (var image in recipes.Select(r => r.ImagePath))
        {
            RecipeTrash.DeleteImage(paths.ImagesPath, image, logger);
        }

        foreach (var photo in photos)
        {
            try
            {
                photoStore.Delete(photo);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LogPhotoLeft(logger, ex, householdId);
            }
        }

        DeleteFolder(household);
        LogDeleted(logger, householdId, removedAccounts, recipes.Count);
        return HouseholdDeleteResult.Deleted;
    }

    private void DeleteFolder(HouseholdStores household)
    {
        lock (household.Folder.Gate)
        {
            try
            {
                if (Directory.Exists(household.Folder.Directory))
                {
                    Directory.Delete(household.Folder.Directory, recursive: true);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The household is gone from the index, so nothing reads the folder any more.
                LogFolderLeft(logger, ex, household.Id);
            }
        }
    }
}

/// <summary>How deleting a household ended.</summary>
public enum HouseholdDeleteResult
{
    /// <summary>It is gone with its data.</summary>
    Deleted = 0,

    /// <summary>Not a listed further household (any more): nothing was done.</summary>
    NotListed = 1,

    /// <summary>The recipe DB could not be cleaned; the household stays as it was (some recipes may be gone) and can be deleted again.</summary>
    Failed = 2,
}
