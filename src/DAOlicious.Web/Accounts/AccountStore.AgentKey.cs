using System.Security.Cryptography;
using System.Text;

namespace DAOlicious.Web.Accounts;

/// <summary>
/// The household's one agent key (ADR 0038): lets automated checks from the cloud read the
/// live app without a passkey. Only its hash is stored; a signed-in account creates, renews
/// or deletes it on their own person page.
/// </summary>
public sealed partial class AccountStore
{
    /// <summary>Start of every agent key, so it is recognisable and never mistaken for another token.</summary>
    public const string AgentKeyPrefix = "daoagent_";

    /// <summary>The current agent key's metadata (never the key), or null when there is none.</summary>
    public AgentKey? CurrentAgentKey
    {
        get
        {
            lock (_lock)
            {
                return Current().AgentKey;
            }
        }
    }

    /// <summary>
    /// Creates a new agent key and returns it (shown once; only its hash is stored). Replaces
    /// the previous one. Null when <paramref name="accountId"/> does not exist.
    /// </summary>
    public string? CreateAgentKey(string accountId)
    {
        var key = AgentKeyPrefix + EncodeId(RandomNumberGenerator.GetBytes(32));
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            if (data.Accounts.All(a => a.Id != accountId))
            {
                return null;
            }

            Write(data with { AgentKey = new AgentKey(Hash(key), accountId, _time.GetUtcNow()) });
        }

        return key;
    }

    /// <summary>Deletes the agent key (nothing happens when there is none).</summary>
    public void RevokeAgentKey()
    {
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            if (data.AgentKey is not null)
            {
                Write(data with { AgentKey = null });
            }
        }
    }

    /// <summary>True when <paramref name="key"/> is the household's current agent key.</summary>
    public bool IsAgentKey(string? key)
    {
        if (string.IsNullOrEmpty(key) || !key.StartsWith(AgentKeyPrefix, StringComparison.Ordinal) || key.Length > 100)
        {
            return false;
        }

        var hash = Encoding.ASCII.GetBytes(Hash(key));
        lock (_lock)
        {
            return Current().AgentKey is { } stored
                && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(stored.Hash), hash);
        }
    }
}

/// <summary>The stored agent key (ADR 0038): only the hash, who created it and when.</summary>
/// <param name="Hash">Hex SHA-256 of the key.</param>
/// <param name="CreatedBy">Account id of whoever created it.</param>
/// <param name="CreatedAt">When it was created.</param>
public sealed record AgentKey(string Hash, string CreatedBy, DateTimeOffset CreatedAt);
