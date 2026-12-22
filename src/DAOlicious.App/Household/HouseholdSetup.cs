using DAOlicious.App.Core;

namespace DAOlicious.App.Household;

/// <summary>Registers the household's data on the device and its sync.</summary>
public static class HouseholdSetup
{
    /// <summary>Adds the data; needs the sign-in.</summary>
    /// <param name="services">The app's services.</param>
    public static IServiceCollection AddHouseholdData(this IServiceCollection services) => services
        .AddSingleton(sp => new DeviceData(Path.Combine(PrivateFolder(), "household.db"), sp.GetRequiredService<AppApiClient>()))
        .AddSingleton<HouseholdSync>();

    /// <summary>
    /// A folder of its own, because it holds the diary, which is health data: encrypted until the
    /// first unlock after a restart and not in backups. SQLite's side files inherit both. Android
    /// encrypts the app's files itself, and the manifest turns backups off.
    /// </summary>
    private static string PrivateFolder()
    {
        var folder = Path.Combine(FileSystem.Current.AppDataDirectory, "household");
#if IOS || MACCATALYST
        // Not "complete" protection: a sync still running when the screen locks could not write any more.
        _ = Foundation.NSFileManager.DefaultManager.CreateDirectory(folder, createIntermediates: true,
            new Foundation.NSFileAttributes { ProtectionKey = Foundation.NSFileProtection.CompleteUntilFirstUserAuthentication }, out _);
        using var url = Foundation.NSUrl.CreateFileUrl(folder, isDirectory: true, relativeToUrl: null);
        _ = url.SetResource(Foundation.NSUrl.IsExcludedFromBackupKey, Foundation.NSNumber.FromBoolean(true));
#else
        _ = Directory.CreateDirectory(folder);
#endif
        return folder;
    }
}
