using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>The secret that unlocks the public, read-only view of the shopping list.</summary>
/// <param name="Token">Unguessable token in the link.</param>
/// <param name="Created">When the link was created.</param>
/// <param name="Language">
/// UI language code of whoever created the link; the public page uses it, because the
/// fetching server (Bring!) has no say in the household's language. Null in old files.
/// </param>
public sealed record ShoppingShare(string Token, DateTimeOffset Created, string? Language = null);

/// <summary>
/// The shared shopping-list link in <c>shopping-share.json</c> next to the list. At most one
/// link exists; revoking deletes it, a new link gets a new token, so old links stop working.
/// </summary>
public sealed class ShoppingShareStore(string filePath, TimeProvider clock)
{
    private const int TokenBytes = 24;

    private readonly Lock _gate = new();
    private readonly JsonListFile<ShoppingShare> _file = new(filePath);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>The active link, or null when sharing is off.</summary>
    public ShoppingShare? Current()
    {
        lock (_gate)
        {
            return Load();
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
            if (Load() is { } existing)
            {
                if (language is null || existing.Language == language)
                {
                    return existing;
                }

                var updated = existing with { Language = language };
                _file.Save([updated]);
                return updated;
            }

            var share = new ShoppingShare(
                Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes)),
                clock.GetUtcNow(),
                language);
            _file.Save([share]);
            return share;
        }
    }

    /// <summary>Turns sharing on (keeps an existing link) in the given UI language.</summary>
    public void Enable(string? language = null) => _ = Ensure(language);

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

    private ShoppingShare? Load() =>
        _file.Load(s => !string.IsNullOrWhiteSpace(s.Token))?.FirstOrDefault();
}
