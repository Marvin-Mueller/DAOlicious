namespace DAOlicious.App;

/// <summary>
/// Where the household's data lies on the device. It holds the diary, which is health data, so it
/// stays out of backups. On Android the manifest turns backups off for the whole app.
/// </summary>
internal static class HouseholdFile
{
    /// <summary>The file's path in a folder of its own, which is created when missing.</summary>
    public static string Path()
    {
        var folder = Directory.CreateDirectory(System.IO.Path.Combine(FileSystem.AppDataDirectory, "household")).FullName;
#if IOS || MACCATALYST
        // Files made in the folder take over its protection: unreadable until the first unlock after a start.
        _ = Foundation.NSFileManager.DefaultManager.SetAttributes(
            new Foundation.NSFileAttributes { ProtectionKey = Foundation.NSFileProtection.CompleteUntilFirstUserAuthentication }, folder, out _);
        using var url = Foundation.NSUrl.FromFilename(folder);
        _ = url.SetResource(Foundation.NSUrl.IsExcludedFromBackupKey, Foundation.NSNumber.FromBoolean(true));
#endif
        return System.IO.Path.Combine(folder, "household.db");
    }
}
