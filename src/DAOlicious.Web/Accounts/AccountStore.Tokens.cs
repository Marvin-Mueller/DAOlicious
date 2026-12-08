using System.Security.Cryptography;
using System.Text;

namespace DAOlicious.Web.Accounts;

/// <summary>Personal tokens for the browser extension (ADR 0015).</summary>
public sealed partial class AccountStore
{
    /// <summary>
    /// Creates a new personal token for the browser extension and returns it (shown once; only
    /// its hash is stored). Replaces the previous one. Null when the account does not exist.
    /// </summary>
    public string? CreateApiToken(string accountId)
    {
        var token = ApiTokenPrefix + EncodeId(RandomNumberGenerator.GetBytes(32));
        return ChangeAccount(accountId, changed =>
        {
            changed.ApiTokenHash = Hash(token);
            changed.ApiTokenCreatedAt = _time.GetUtcNow();
            return true;
        })
            ? token
            : null;
    }

    /// <summary>Removes the account's extension token (nothing happens when it has none).</summary>
    public void RevokeApiToken(string accountId)
    {
        _ = ChangeAccount(accountId, changed =>
        {
            if (changed.ApiTokenHash is null)
            {
                return false;
            }

            changed.ApiTokenHash = null;
            changed.ApiTokenCreatedAt = null;
            return true;
        });
    }

    /// <summary>
    /// Changes one account under the file lock: <paramref name="change"/> gets a copy and
    /// returns whether to save it. False when the account does not exist or nothing changed.
    /// </summary>
    private bool ChangeAccount(string accountId, Func<Account, bool> change)
    {
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            if (data.Accounts.FirstOrDefault(a => a.Id == accountId) is not { } account)
            {
                return false;
            }

            var changed = account.Copy();
            if (!change(changed))
            {
                return false;
            }

            Write(data with { Accounts = data.Accounts.ConvertAll(a => a.Id == accountId ? changed : a) });
            return true;
        }
    }

    /// <summary>The account whose extension token is <paramref name="token"/>, or null.</summary>
    public Account? FindByApiToken(string? token)
    {
        if (string.IsNullOrEmpty(token) || !token.StartsWith(ApiTokenPrefix, StringComparison.Ordinal) || token.Length > 100)
        {
            return null;
        }

        var hash = Encoding.ASCII.GetBytes(Hash(token));
        lock (_lock)
        {
            return Current().Accounts.FirstOrDefault(a =>
                a.ApiTokenHash is { } stored
                && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(stored), hash))?.Copy();
        }
    }
}
