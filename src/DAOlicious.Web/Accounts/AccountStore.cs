using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace DAOlicious.Web.Accounts;

/// <summary>
/// Accounts and open invitations of the household in <c>accounts.json</c> next to the
/// profiles (ADR 0015). A handful of entries, so the whole file is read and written at
/// once, atomically. The file is read again when another process changed it (the machine
/// command <c>invite</c>), so the running app never overwrites such a change.
/// </summary>
public sealed class AccountStore
{
    /// <summary>File name next to the profiles.</summary>
    public const string FileName = "accounts.json";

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

    /// <summary>Adds or replaces an account (matched by id).</summary>
    public void Save(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        lock (_lock)
        {
            var data = Current();
            var accounts = data.Accounts.Where(a => a.Id != account.Id).Append(account.Copy()).ToList();
            Write(data with { Accounts = accounts });
        }
    }

    /// <summary>Removes an account and the device links made for it. False when it did not exist.</summary>
    public bool Delete(string id)
    {
        lock (_lock)
        {
            var data = Current();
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
            var data = Current();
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
            var data = Current();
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
        var dir = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(dir))
        {
            _ = Directory.CreateDirectory(dir);
        }

        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(data, JsonOptions));
        File.Move(tmp, FilePath, overwrite: true);
        _data = data;
        _stamp = File.GetLastWriteTimeUtc(FilePath);
    }

    private sealed record AccountsFile(List<Account> Accounts, List<Invitation> Invitations)
    {
        public static readonly AccountsFile Empty = new([], []);
    }
}
