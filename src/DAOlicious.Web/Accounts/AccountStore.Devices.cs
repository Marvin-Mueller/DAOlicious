using System.Security.Cryptography;
using System.Text;

namespace DAOlicious.Web.Accounts;

/// <summary>Tokens for signed-in apps, one per device (wish 18b, ADR 0037 point 5).</summary>
public sealed partial class AccountStore
{
    /// <summary>Start of every app token, so it is recognisable and never mistaken for an extension token.</summary>
    public const string AppTokenPrefix = "daoapp_";

    /// <summary>At most this many apps per account; the oldest is signed out when another one signs in.</summary>
    public const int MaxDevices = 10;

    /// <summary>Longest device name kept.</summary>
    public const int MaxDeviceNameLength = 40;

    /// <summary>
    /// Signs an app in for <paramref name="accountId"/>: creates a token (returned once, only
    /// its hash is stored). Null when the account does not exist.
    /// </summary>
    public (string Token, AppDevice Device)? CreateDeviceToken(string accountId, string? deviceName)
    {
        var token = AppTokenPrefix + EncodeId(RandomNumberGenerator.GetBytes(32));
        AppDevice? device = null;
        _ = ChangeAccount(accountId, changed =>
        {
            device = new AppDevice(
                EncodeId(RandomNumberGenerator.GetBytes(6)),
                CleanDeviceName(deviceName),
                Hash(token),
                changed.SecurityStamp,
                _time.GetUtcNow());
            changed.Devices = [.. changed.Devices.OrderByDescending(d => d.CreatedAt).Take(MaxDevices - 1).Reverse(), device];
            return true;
        });
        return device is null ? null : (token, device);
    }

    /// <summary>The account and device of an app token, or null (unknown, or the account's stamp changed since).</summary>
    public (Account Account, AppDevice Device)? FindByDeviceToken(string? token)
    {
        if (string.IsNullOrEmpty(token) || !token.StartsWith(AppTokenPrefix, StringComparison.Ordinal) || token.Length > 100)
        {
            return null;
        }

        var hash = Encoding.ASCII.GetBytes(Hash(token));
        lock (_lock)
        {
            foreach (var account in Current().Accounts)
            {
                foreach (var device in account.Devices)
                {
                    if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(device.TokenHash), hash))
                    {
                        return device.Stamp == account.SecurityStamp ? (account.Copy(), device) : null;
                    }
                }
            }

            return null;
        }
    }

    /// <summary>Signs one app out (nothing happens when the account or device is unknown).</summary>
    public void RevokeDevice(string accountId, string deviceId)
    {
        _ = ChangeAccount(accountId, changed =>
        {
            if (changed.Devices.All(d => d.Id != deviceId))
            {
                return false;
            }

            changed.Devices = [.. changed.Devices.Where(d => d.Id != deviceId)];
            return true;
        });
    }

    /// <summary>A device name as the app sent it: trimmed, without control characters, at most <see cref="MaxDeviceNameLength"/> long.</summary>
    public static string CleanDeviceName(string? name)
    {
        var clean = new string([.. (name ?? string.Empty).Where(c => !char.IsControl(c))]).Trim();
        return clean.Length == 0 ? "App" : clean[..Math.Min(clean.Length, MaxDeviceNameLength)];
    }
}
