using DAOlicious.App.Core;
using Microsoft.Extensions.Logging;

namespace DAOlicious.App.Accounts;

/// <summary>
/// The sign-in in the Keychain (Apple) or encrypted with a Keystore key (Android), through MAUI's
/// secure storage. Unsigned builds have no Keychain access; there it keeps nothing.
/// </summary>
/// <param name="log">Where a refusing safe is reported, without the secret.</param>
internal sealed partial class DeviceSafe(ILogger<DeviceSafe> log) : ISecretStore
{
    private const string Key = "sign-in";
    private const string Installed = "installed";

    /// <inheritdoc/>
    public async Task<string?> ReadAsync()
    {
        try
        {
            // The Keychain outlives a deleted app, preferences do not: without this mark the entry
            // is from an earlier installation, maybe somebody else's.
            if (!Preferences.Default.ContainsKey(Installed))
            {
                Clear();
                Preferences.Default.Set(Installed, true);
                return null;
            }

            return await SecureStorage.Default.GetAsync(Key);
        }
        catch (Exception e) // Every platform throws its own kinds.
        {
            Refused(log, e);
            throw new SecretUnreadableException("The device's safe could not be read.", e);
        }
    }

    /// <inheritdoc/>
    public async Task WriteAsync(string secret)
    {
        try
        {
#if IOS || MACCATALYST
            // Stays on this device: not in backups, not synced to other devices.
            SecureStorage.DefaultAccessible = Security.SecAccessible.AfterFirstUnlockThisDeviceOnly;
#endif
            await SecureStorage.Default.SetAsync(Key, secret);
        }
#pragma warning disable CA1031 // Every platform throws its own kinds; the contract is "never throws".
        catch (Exception e)
#pragma warning restore CA1031
        {
            Refused(log, e);
        }
    }

    /// <inheritdoc/>
    public void Clear()
    {
        try
        {
            _ = SecureStorage.Default.Remove(Key);
        }
#pragma warning disable CA1031 // As above.
        catch (Exception e)
#pragma warning restore CA1031
        {
            Refused(log, e);
        }
    }

    [LoggerMessage(LogLevel.Warning, "The device's safe refused the sign-in.")]
    private static partial void Refused(ILogger log, Exception e);
}
