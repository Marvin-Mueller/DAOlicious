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
public sealed partial class AccountStore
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

    private readonly Lock _lock;
    private readonly TimeProvider _time;
    private DateTime _stamp = DateTime.MinValue;
    private AccountsFile _data = AccountsFile.Empty;
    private bool _readOnce;

    /// <summary>Creates the store for <paramref name="filePath"/>.</summary>
    /// <param name="filePath">Path of <c>accounts.json</c>.</param>
    /// <param name="time">Clock for invitations and tokens.</param>
    /// <param name="gate">The household's lock (ADR 0027); without one the store locks on its own.</param>
    public AccountStore(string filePath, TimeProvider time, Lock? gate = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(time);
        FilePath = filePath;
        _time = time;
        _lock = gate ?? new();
    }

    /// <summary>Path of the JSON file.</summary>
    public string FilePath { get; }

    /// <summary>True as long as no account exists (the first one comes from the machine command, in development from the settings).</summary>
    public bool IsEmpty
    {
        get
        {
            lock (_lock)
            {
                var data = Current();
                return data.Accounts.Count == 0 && !data.Unreadable;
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

    /// <summary>
    /// The accounts of one household, oldest first (copies). Accounts without a household
    /// belong to household one (ADR 0036). Anything that links accounts to a household's people
    /// reads these, so a person id that two households share never reaches the other's accounts.
    /// </summary>
    public IReadOnlyList<Account> OfHousehold(string householdId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(householdId);
        return [.. All().Where(a => string.Equals(a.HouseholdId ?? Household.HouseholdRegistry.HomeId, householdId, StringComparison.Ordinal))];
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

    /// <summary>
    /// Adds a new account. False when the id is taken, or when <see cref="Account.OnlyAsFirst"/>
    /// is set and another account exists (two first-account setups at once).
    /// </summary>
    public bool TryCreate(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            if (data.Accounts.Any(a => a.Id == account.Id) || (account.OnlyAsFirst && data.Accounts.Count > 0))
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
    /// one account of a household. False, with nothing changed, when another account of the
    /// household is that person already, the account is gone, or the person's diary is kept for
    /// them (<see cref="KeptPeople"/>) and this is not their invitation.
    /// </summary>
    /// <param name="accountId">The account.</param>
    /// <param name="profileId">The person, or null.</param>
    /// <param name="invited">The account came with an invitation for exactly this person.</param>
    public bool SetPerson(string accountId, string? profileId, bool invited = false)
    {
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            if (data.Accounts.FirstOrDefault(a => a.Id == accountId) is not { } account
                || (profileId is not null && data.Accounts.Any(a => a.Id != accountId && a.ProfileId == profileId
                    && Household.HouseholdInvites.HouseholdOf(a) == Household.HouseholdInvites.HouseholdOf(account))))
            {
                return false;
            }

            var person = new KeptPerson(Household.HouseholdInvites.HouseholdOf(account), profileId ?? "");
            if (!invited && data.Kept.Contains(person))
            {
                return false;
            }

            if (account.ProfileId != profileId)
            {
                var changed = account.Copy();
                changed.ProfileId = profileId;
                Write(data with
                {
                    Accounts = data.Accounts.ConvertAll(a => a.Id == accountId ? changed : a),
                    Kept = [.. data.Kept.Where(k => k != person)],
                });
            }

            return true;
        }
    }

    /// <summary>
    /// Removes an account, its device links and the invitations it created (a removed person
    /// cannot come back through a link they still have). The diary of the account's person stays
    /// theirs (<see cref="KeptPeople"/>). False when it did not exist.
    /// </summary>
    public bool Delete(string id)
    {
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            if (data.Accounts.FirstOrDefault(a => a.Id == id) is not { } gone)
            {
                return false;
            }

            Write(data with
            {
                Kept = gone.ProfileId is { Length: > 0 } person
                    ? [.. data.Kept.Append(new KeptPerson(Household.HouseholdInvites.HouseholdOf(gone), person)).Distinct()]
                    : data.Kept,
                Accounts = [.. data.Accounts.Where(a => a.Id != id)],
                Invitations = [.. data.Invitations.Where(i => i.ForAccountId != id && i.CreatedBy != id)],
            });
            return true;
        }
    }

    /// <summary>
    /// Removes every account of a further household with their device links and tokens, and
    /// every invitation into it or made by them. Household one's accounts
    /// are never reached: they carry no household id. Returns how many accounts went.
    /// </summary>
    public int DeleteHousehold(string householdId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(householdId);
        lock (_lock)
        {
            using var guard = LockFile();
            var data = Fresh();
            var gone = data.Accounts.Where(a => a.HouseholdId == householdId).Select(a => a.Id).ToHashSet(StringComparer.Ordinal);
            Write(data with
            {
                Kept = [.. data.Kept.Where(k => k.HouseholdId != householdId)],
                Accounts = [.. data.Accounts.Where(a => !gone.Contains(a.Id))],
                Invitations = [.. data.Invitations.Where(i => i.HouseholdId != householdId && !gone.Contains(i.CreatedBy) && !gone.Contains(i.ForAccountId ?? ""))],
            });
            return gone.Count;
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
            _readOnce = true;
            return file is null ? AccountsFile.Empty : file with
            {
                Accounts = [.. file.Accounts ?? []],
                Invitations = [.. file.Invitations ?? []],
                Kept = file.Kept ?? [],
            };
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or IOException)
        {
            // Keep the unreadable file for a human and fail closed: the last good state stays,
            // or (right after a start) no first-account setup. The machine command (invite)
            // writes a fresh file.
            TryBackup();
            return _readOnce ? _data : AccountsFile.Broken;
        }
    }

    private void TryBackup()
    {
        try
        {
            File.Copy(FilePath, FilePath + ".defekt", overwrite: false);
        }
        catch (IOException)
        {
            // A copy exists already (the first broken version is kept) or the file vanished.
        }
    }

    private void Write(AccountsFile data)
    {
        var tmp = $"{FilePath}.{Guid.NewGuid():N}.tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(data, JsonOptions));
        File.Move(tmp, FilePath, overwrite: true);
        _data = data with { Unreadable = false };
        _readOnce = true;
        _stamp = File.GetLastWriteTimeUtc(FilePath);
    }

    private sealed record AccountsFile(List<Account> Accounts, List<Invitation> Invitations)
    {
        public static readonly AccountsFile Empty = new([], []);

        public static readonly AccountsFile Broken = new([], []) { Unreadable = true };

        /// <summary>The household's agent key for automated checks (ADR 0038), or null.</summary>
        public AgentKey? AgentKey { get; init; }

        /// <summary>People whose account went and whose diary waits for them.</summary>
        public IReadOnlyList<KeptPerson> Kept { get; init; } = [];

        /// <summary>The file could not be read and no good state is known (never written).</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public bool Unreadable { get; init; }
    }
}
