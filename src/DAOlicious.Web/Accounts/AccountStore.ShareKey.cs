using System.Security.Cryptography;
using System.Text;

namespace DAOlicious.Web.Accounts;

/// <summary>
/// The personal share key for the iPhone image Shortcut (ADR 0081): it can only add image
/// drafts to its owner's household. Only its hash is stored; a new key replaces the old one,
/// and a new security stamp (passkey or account removed) ends it.
/// </summary>
public sealed partial class AccountStore
{
    /// <summary>Start of every share key, so it is recognisable and never mistaken for another token.</summary>
    public const string ShareKeyPrefix = "daoshare_";

    /// <summary>
    /// Creates a new share key for <paramref name="accountId"/> and returns it (shown once).
    /// Replaces the previous one. Null when the account does not exist.
    /// </summary>
    public string? CreateShareKey(string accountId)
    {
        var key = ShareKeyPrefix + EncodeId(RandomNumberGenerator.GetBytes(32));
        return ChangeAccount(accountId, changed =>
        {
            changed.ShareKey = new ShareKey(Hash(key), _time.GetUtcNow(), changed.SecurityStamp);
            return true;
        })
            ? key
            : null;
    }

    /// <summary>Deletes the account's share key (nothing happens when it has none).</summary>
    public void RevokeShareKey(string accountId) =>
        _ = ChangeAccount(accountId, changed =>
        {
            if (changed.ShareKey is null)
            {
                return false;
            }

            changed.ShareKey = null;
            return true;
        });

    /// <summary>
    /// The account whose current share key is <paramref name="key"/>, or null (unknown key, or
    /// the account's security stamp changed since the key was made).
    /// </summary>
    public Account? FindByShareKey(string? key)
    {
        if (string.IsNullOrEmpty(key) || !key.StartsWith(ShareKeyPrefix, StringComparison.Ordinal) || key.Length > 100)
        {
            return null;
        }

        var hash = Encoding.ASCII.GetBytes(Hash(key));
        lock (_lock)
        {
            return Current().Accounts.FirstOrDefault(a =>
                a.ShareKey is { } stored
                && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(stored.Hash), hash)
                && string.Equals(stored.Stamp, a.SecurityStamp, StringComparison.Ordinal))?.Copy();
        }
    }
}

/// <summary>A stored share key (ADR 0081): only the hash, when it was made and the stamp it belongs to.</summary>
/// <param name="Hash">Hex SHA-256 of the key.</param>
/// <param name="CreatedAt">When it was created.</param>
/// <param name="Stamp">The account's security stamp when it was created.</param>
public sealed record ShareKey(string Hash, DateTimeOffset CreatedAt, string Stamp);
