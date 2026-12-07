using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace DAOlicious.Web.Accounts;

/// <summary>
/// Accounts and open invitations of the household in <c>accounts.json</c> next to the
/// profiles (ADR 0015). A handful of entries, so the whole file is read and written at
/// once, atomically. The file is read again when another process changed it (the machine
/// command <c>invite</c>), and every change holds a lock file, so the running app never
/// overwrites such a change.
/// </summary>
public sealed class AccountStore
{
    /// <summary>File name next to the profiles.</summary>
    public const string FileName = "accounts.json";

    /// <summary>Start of every extension token, so it is recognisable (and never a site password).</summary>
    public const string ApiTokenPrefix = "dao_";

    /// <summary>How long an invitation link works.</summary>
    public static readonly TimeSpan InvitationLifetime = TimeSpan.FromDays(7);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly Lock _lock = new();
    private readonly TimeProvider _time;
    private DateTime _stamp = DateTime.MinValue;
    private AccountsFile _data = AccountsFile.Empty;

    /// <summary>Creates the store for <paramref name="filePath"/>.</summary>
    public AccountStore(string filePath, TimeProvider time)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(time);
        FilePath = filePath;
        _time = time;
    }

    /// <summary>Path of the JSON file.</summary>
    public string FilePath { get; }

    /// <summary>True as long as no account exists (the first one is set up behind the site password).</summary>
    public bool IsEmpty
    {
        get
        {
            lock (_lock)
            {
                return Current().Accounts.Count == 0;
            }
        }
    }

    /// <summary>
    /// Whether the shared site password still signs in browsers and the extension (ADR 0015,
    /// transition). Off: only passkeys and personal tokens; the password then only opens
    /// <c>/ops</c> for the scheduled ops check and the deploy.
    /// </summary>
    public bool PasswordSignIn
    {
        get
        {
            lock (_lock)
            {
                return Current().PasswordSignIn ?? true;
            }
        }
    }

    /// <summary>Turns the shared password on or off for people (see <see cref="PasswordSignIn"/>).</summary>
    public void SetPasswordSignIn(bool on)
    {
        lock (_lock)
        {
            using var guard = LockFile();
            Write(Fresh() with { PasswordSignIn = on });
        }
    }

    /// <summary>
    /// Creates a new personal token for the browser extension and returns it (shown once; only
    /// its hash is stored). Replaces the previous one. Null when the account does not exist.
    /// </summary>
    public string? CreateApiToken(string accountId)
    {
        var token = ApiTokenPrefix + EncodeId(RandomNumberGenerator.GetBytes(32));
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            if (data.Accounts.FirstOrDefault(a => a.Id == accountId) is not { } account)
            {
                return null;
            }

            var changed = account.Copy();
            changed.ApiTokenHash = Hash(token);
            changed.ApiTokenCreatedAt = _time.GetUtcNow();
            Write(data with { Accounts = [.. data.Accounts.Select(a => a.Id == accountId ? changed : a)] });
        }

        return token;
    }

    /// <summary>Removes the account's extension token (nothing happens when it has none).</summary>
    public void RevokeApiToken(string accountId)
    {
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            if (data.Accounts.FirstOrDefault(a => a.Id == accountId) is not { ApiTokenHash: not null } account)
            {
                return;
            }

            var changed = account.Copy();
            changed.ApiTokenHash = null;
            changed.ApiTokenCreatedAt = null;
            Write(data with { Accounts = [.. data.Accounts.Select(a => a.Id == accountId ? changed : a)] });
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

    /// <summary>All accounts, oldest first (copies).</summary>
    public IReadOnlyList<Account> All()
    {
        lock (_lock)
        {
            return [.. Current().Accounts.OrderBy(a => a.CreatedAt).Select(a => a.Copy())];
        }
    }

    /// <summary>The account with <paramref name="id"/>, or null.</summary>
    public Account? Find(string? id)
    {
        lock (_lock)
        {
            return Current().Accounts.FirstOrDefault(a => a.Id == id)?.Copy();
        }
    }

    /// <summary>The account that owns the passkey <paramref name="credentialId"/> (Base64url), or null.</summary>
    public Account? FindByPasskey(string credentialId)
    {
        lock (_lock)
        {
            return Current().Accounts
                .FirstOrDefault(a => a.Passkeys.Any(p => p.CredentialId == credentialId))?.Copy();
        }
    }

    /// <summary>Adds a new account. False when the id is taken.</summary>
    public bool TryCreate(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            if (data.Accounts.Any(a => a.Id == account.Id))
            {
                return false;
            }

            var created = account.Copy();
            created.Version = 1;
            Write(data with { Accounts = [.. data.Accounts, created] });
            account.Version = created.Version;
            return true;
        }
    }

    /// <summary>
    /// Saves name, passkeys and stamp of an account (what Identity changes). False when the
    /// account is gone or changed since <paramref name="account"/> was read (its
    /// <see cref="Account.Version"/>); person link and extension token stay as stored.
    /// </summary>
    public bool TryUpdate(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            if (data.Accounts.FirstOrDefault(a => a.Id == account.Id) is not { } stored || stored.Version != account.Version)
            {
                return false;
            }

            var changed = stored.Copy();
            changed.Name = account.Name;
            changed.SecurityStamp = account.SecurityStamp;
            changed.Passkeys = [.. account.Passkeys];
            changed.Version = stored.Version + 1;
            Write(data with { Accounts = data.Accounts.ConvertAll(a => a.Id == account.Id ? changed : a) });
            account.Version = changed.Version;
            return true;
        }
    }

    /// <summary>
    /// Links an account to a person ("that's me"); null unlinks. A person belongs to at most
    /// one account: another account linked to the same person loses the link.
    /// </summary>
    public void SetPerson(string accountId, string? profileId)
    {
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            if (data.Accounts.All(a => a.Id != accountId))
            {
                return;
            }

            var accounts = data.Accounts.ConvertAll(a =>
            {
                var link = a.Id == accountId ? profileId : KeepUnlessTaken(a.ProfileId, profileId);
                if (link == a.ProfileId)
                {
                    return a;
                }

                var changed = a.Copy();
                changed.ProfileId = link;
                return changed;
            });
            Write(data with { Accounts = accounts });
        }
    }

    /// <summary>Removes an account and the device links made for it. False when it did not exist.</summary>
    public bool Delete(string id)
    {
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            if (data.Accounts.All(a => a.Id != id))
            {
                return false;
            }

            Write(data with
            {
                Accounts = [.. data.Accounts.Where(a => a.Id != id)],
                Invitations = [.. data.Invitations.Where(i => i.ForAccountId != id)],
            });
            return true;
        }
    }

    /// <summary>
    /// Creates a one-time invitation and returns the secret token for the link (shown once,
    /// only its hash is stored). <paramref name="forAccountId"/> makes it a link that adds a
    /// device to that account.
    /// </summary>
    public string Invite(string createdBy, string? name = null, string? forAccountId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(createdBy);
        var token = EncodeId(RandomNumberGenerator.GetBytes(32));
        var now = _time.GetUtcNow();
        var invitation = new Invitation(
            EncodeId(RandomNumberGenerator.GetBytes(6)),
            Hash(token),
            (name ?? string.Empty).Trim(),
            forAccountId,
            createdBy,
            now,
            now + InvitationLifetime);
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            Write(data with { Invitations = [.. data.Invitations.Where(i => i.ExpiresAt > now), invitation] });
        }

        return token;
    }

    /// <summary>The open (unused, unexpired) invitation behind <paramref name="token"/>, or null.</summary>
    public Invitation? FindInvitation(string? token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 100)
        {
            return null;
        }

        var hash = Hash(token);
        var now = _time.GetUtcNow();
        lock (_lock)
        {
            return Current().Invitations.FirstOrDefault(i =>
                i.ExpiresAt > now
                && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(i.TokenHash), Encoding.ASCII.GetBytes(hash)));
        }
    }

    /// <summary>Open invitations, newest first.</summary>
    public IReadOnlyList<Invitation> OpenInvitations()
    {
        var now = _time.GetUtcNow();
        lock (_lock)
        {
            return [.. Current().Invitations.Where(i => i.ExpiresAt > now).OrderByDescending(i => i.CreatedAt)];
        }
    }

    /// <summary>Ends an invitation (used or revoked). False when it was not open.</summary>
    public bool RemoveInvitation(string id)
    {
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            if (data.Invitations.All(i => i.Id != id))
            {
                return false;
            }

            Write(data with { Invitations = [.. data.Invitations.Where(i => i.Id != id)] });
            return true;
        }
    }

    /// <summary>Base64url without padding (also the format of WebAuthn ids).</summary>
    public static string EncodeId(ReadOnlySpan<byte> bytes) => System.Buffers.Text.Base64Url.EncodeToString(bytes);

    /// <summary>Decodes Base64url (with or without padding).</summary>
    public static byte[] DecodeId(string value) => System.Buffers.Text.Base64Url.DecodeFromChars(value);

    private static string? KeepUnlessTaken(string? current, string? taken) =>
        current is not null && current == taken ? null : current;

    private static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private AccountsFile Current()
    {
        var stamp = File.Exists(FilePath) ? File.GetLastWriteTimeUtc(FilePath) : DateTime.MinValue;
        if (stamp != _stamp)
        {
            _data = Read();
            _stamp = stamp;
        }

        return _data;
    }

    /// <summary>Reads the file again (under the file lock, before a change).</summary>
    private AccountsFile Fresh()
    {
        _data = Read();
        _stamp = File.Exists(FilePath) ? File.GetLastWriteTimeUtc(FilePath) : DateTime.MinValue;
        return _data;
    }

    /// <summary>
    /// Holds <c>accounts.json.lock</c> while a change is read, made and written, so the app and
    /// the machine command (another process) never overwrite each other's change.
    /// </summary>
    private FileStream LockFile()
    {
        var dir = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(dir))
        {
            _ = Directory.CreateDirectory(dir);
        }

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return new FileStream(FilePath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (attempt < 100)
            {
                Thread.Sleep(20);
            }
        }
    }

    private AccountsFile Read()
    {
        if (!File.Exists(FilePath))
        {
            return AccountsFile.Empty;
        }

        try
        {
            var file = JsonSerializer.Deserialize<AccountsFile>(File.ReadAllText(FilePath), JsonOptions);
            return file is null ? AccountsFile.Empty : file with
            {
                Accounts = [.. file.Accounts ?? []],
                Invitations = [.. file.Invitations ?? []],
            };
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or IOException)
        {
            // Keep the unreadable file for a human; starting empty only locks out passkeys,
            // the site password and the machine command still work.
            File.Copy(FilePath, FilePath + ".defekt", overwrite: true);
            return AccountsFile.Empty;
        }
    }

    private void Write(AccountsFile data)
    {
        var tmp = $"{FilePath}.{Guid.NewGuid():N}.tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(data, JsonOptions));
        File.Move(tmp, FilePath, overwrite: true);
        _data = data;
        _stamp = File.GetLastWriteTimeUtc(FilePath);
    }

    private sealed record AccountsFile(List<Account> Accounts, List<Invitation> Invitations, bool? PasswordSignIn = null)
    {
        public static readonly AccountsFile Empty = new([], []);
    }
}
