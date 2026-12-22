using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>The secret that unlocks the public, read-only view of the shopping list.</summary>
/// <param name="Token">Unguessable token in the link.</param>
/// <param name="Created">When the link was created.</param>
/// <param name="Language">
/// UI language code of whoever created the link; the public page uses it, because the
/// fetching server (Bring!) has no say in the household's language. Null in old files.
/// </param>
/// <param name="Pending">
/// Prepared for the "Open in Bring!" button but not used yet: the public page does not open.
/// The tap that opens Bring! activates it in the background (one tap). False in old files.
/// </param>
public sealed record ShoppingShare(string Token, DateTimeOffset Created, string? Language = null, bool Pending = false);

/// <summary>
/// The shared shopping-list link in <c>shopping-share.json</c> next to the list. At most one
/// link exists; revoking deletes it, a new link gets a new token, so old links stop working.
/// <paramref name="gate"/> is the household's lock (ADR 0027); without one the store locks on its own.
/// </summary>
public sealed class ShoppingShareStore(string filePath, TimeProvider clock, Lock? gate = null, HouseholdStamp? stamp = null)
{
    /// <summary>File name next to the profiles (also in the backup, so the shared link survives a restore).</summary>
    public const string FileName = "shopping-share.json";

    private const int TokenBytes = 24;

    private readonly Lock _gate = gate ?? new();
    private readonly JsonListFile<ShoppingShare> _file = new(filePath, stamp);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>The active link, or null when sharing is off (a pending link does not count).</summary>
    public ShoppingShare? Current()
    {
        lock (_gate)
        {
            return Load() is { Pending: false } share ? share : null;
        }
    }

    /// <summary>
    /// The link for the "Open in Bring!" button: the active one, else a pending one (created
    /// once and reused) that the public page ignores until <see cref="Activate"/>.
    /// </summary>
    public ShoppingShare Prepare(string? language = null)
    {
        lock (_gate)
        {
            if (Load() is { } existing)
            {
                return existing;
            }

            var share = NewShare(language) with { Pending = true };
            _file.Save([share]);
            return share;
        }
    }

    /// <summary>Turns a pending link on (or creates an active one); returns the active link.</summary>
    public ShoppingShare Activate(string? language = null)
    {
        lock (_gate)
        {
            var share = Load() is { } existing
                ? existing with { Pending = false, Language = language ?? existing.Language }
                : NewShare(language);
            _file.Save([share]);
            return share;
        }
    }

    /// <summary>
    /// Returns the active link, creating one when sharing is off. <paramref name="language"/>
    /// updates the stored language of an existing link without changing its token.
    /// </summary>
    public ShoppingShare Ensure(string? language = null)
    {
        lock (_gate)
        {
            if (Load() is { Pending: false } existing && (language is null || existing.Language == language))
            {
                return existing;
            }
        }

        return Activate(language);
    }

    /// <summary>Turns sharing on (activates the prepared link) in the given UI language.</summary>
    public void Enable(string? language = null) => _ = Activate(language);

    /// <summary>Turns sharing off: the old link no longer opens anything.</summary>
    public void Revoke()
    {
        lock (_gate)
        {
            _file.Save([]);
        }
    }

    /// <summary>True when <paramref name="token"/> is the active link's token (constant-time compare).</summary>
    public bool IsValid(string? token) => Find(token) is not null;

    /// <summary>The active link when <paramref name="token"/> matches it (constant-time compare), else null.</summary>
    public ShoppingShare? Find(string? token) =>
        !string.IsNullOrEmpty(token)
        && Current() is { } share
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(token), Encoding.UTF8.GetBytes(share.Token))
            ? share
            : null;

    private ShoppingShare NewShare(string? language) =>
        new(Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes)), clock.GetUtcNow(), language);

    private ShoppingShare? Load() =>
        _file.Load(s => !string.IsNullOrWhiteSpace(s.Token))?.FirstOrDefault();
}
