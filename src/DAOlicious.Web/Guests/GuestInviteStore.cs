using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using DAOlicious.Data;
using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Guests;

/// <summary>The party a dish had before guests joined it, and the party this app last wrote.</summary>
/// <param name="Before">The dish's own party key ("Today for" key) before the first guest.</param>
/// <param name="Written">The key the app wrote with the guests; a different key means the host changed it.</param>
public sealed record GuestParty(string Before, string Written);

/// <summary>
/// An invitation for one meal (docs/features/guests.md): only the hash of the link's token is stored.
/// </summary>
/// <param name="Id">Stable id.</param>
/// <param name="TokenHash">SHA-256 of the link token (base64url).</param>
/// <param name="Day">Day of the meal (household's local date).</param>
/// <param name="Meal">The meal slot of the week plan.</param>
/// <param name="CreatedBy">Name shown to the guest ("Robin lädt dich ein").</param>
/// <param name="CreatedAt">When the link was created.</param>
/// <param name="Ended">The host ended the invitation before the day was over.</param>
/// <param name="Language">UI language of the host when the link was made (fallback for the guest page).</param>
public sealed record GuestInvite(
    string Id,
    string TokenHash,
    DateOnly Day,
    MealSlot Meal,
    string CreatedBy,
    DateTimeOffset CreatedAt,
    bool Ended = false,
    string? Language = null)
{
    /// <summary>Ids of the guests who answered, in order.</summary>
    public IReadOnlyList<string> Answers { get; init; } = [];

    /// <summary>Per planned dish of that meal: its party before the guests and the one last written.</summary>
    public IReadOnlyDictionary<string, GuestParty> Parties { get; init; } = new Dictionary<string, GuestParty>();

    /// <summary>
    /// Hashes of the links this invitation had before "new link" (newest last, at most
    /// <see cref="GuestInviteStore.MaxRetired"/>). They take no new answers, but a guest who
    /// already answered keeps their page to change or withdraw through them.
    /// </summary>
    public IReadOnlyList<string> RetiredHashes { get; init; } = [];

    /// <summary>True while guests can answer: not ended by the host and the day not over.</summary>
    public bool IsOpen(DateOnly today) => !Ended && Day >= today;

    /// <summary>True while a guest who answered can still change or withdraw: the day is not over.</summary>
    public bool CanChange(DateOnly today) => Day >= today;
}

/// <summary>
/// The household's guest invitations in <c>guest-invites.json</c> (docs/features/guests.md). At most one
/// invitation per day and meal; a new link for the same meal replaces the token, so an old
/// link stops working. <paramref name="gate"/> is the household's lock (ADR 0027).
/// </summary>
public sealed class GuestInviteStore(string filePath, TimeProvider clock, Lock? gate = null, HouseholdStamp? stamp = null)
{
    /// <summary>File name in the household folder.</summary>
    public const string FileName = "guest-invites.json";

    private const int TokenBytes = 24;

    /// <summary>How many earlier links of one invitation still open the page of a guest who answered.</summary>
    public const int MaxRetired = 10;

    /// <summary>How far ahead a meal can be planned, and so how long a link can live (days).</summary>
    public const int MaxDaysAhead = Planning.MealPlanEndpoints.DaysAhead;

    private readonly JsonListFile<GuestInvite> _file = new(filePath, stamp);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>The household's lock: callers that also write people or the plan hold it around both.</summary>
    public Lock Gate { get; } = gate ?? new();

    /// <summary>All invitations.</summary>
    public IReadOnlyList<GuestInvite> GetAll()
    {
        lock (Gate)
        {
            return Load();
        }
    }

    /// <summary>The invitation of a day and meal, or null.</summary>
    public GuestInvite? For(DateOnly day, MealSlot meal) =>
        GetAll().FirstOrDefault(i => i.Day == day && i.Meal == meal);

    /// <summary>
    /// Creates the link for a day and meal, or gives the existing invitation a new token
    /// (the old link stops working, answers stay). Returns the invitation and the clear token,
    /// which is never stored.
    /// </summary>
    public (GuestInvite Invite, string Token) Open(DateOnly day, MealSlot meal, string createdBy, string? language)
    {
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));
        lock (Gate)
        {
            var all = Load();
            var index = all.FindIndex(i => i.Day == day && i.Meal == meal);
            var invite = index >= 0
                ? all[index] with
                {
                    TokenHash = Hash(token),
                    Ended = false,
                    CreatedBy = createdBy,
                    Language = language,
                    RetiredHashes = [.. all[index].RetiredHashes.Append(all[index].TokenHash).TakeLast(MaxRetired)],
                }
                : new GuestInvite(StoreText.NewId(), Hash(token), day, meal, createdBy, clock.GetUtcNow(), Language: language);
            if (index >= 0)
            {
                all[index] = invite;
            }
            else
            {
                all.Add(invite);
            }

            _file.Save(all);
            return (invite, token);
        }
    }

    /// <summary>The invitation behind a current link token (constant-time compare of the hashes), or null.</summary>
    public GuestInvite? Find(string? token) => Lookup(token) is { Current: true } found ? found.Invite : null;

    /// <summary>
    /// The invitation behind a link token, current or replaced by "new link"; <c>Current</c> is
    /// false for a replaced one (it only opens the page of a guest who already answered).
    /// </summary>
    public (GuestInvite Invite, bool Current)? Lookup(string? token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 64)
        {
            return null;
        }

        var hash = Encoding.ASCII.GetBytes(Hash(token));
        bool Same(string stored)
        {
            return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(stored), hash);
        }

        foreach (var invite in GetAll())
        {
            if (Same(invite.TokenHash))
            {
                return (invite, true);
            }

            if (invite.RetiredHashes.Any(Same))
            {
                return (invite, false);
            }
        }

        return null;
    }

    /// <summary>Replaces one invitation (matched by id); returns false when it is gone.</summary>
    public bool Update(GuestInvite invite)
    {
        ArgumentNullException.ThrowIfNull(invite);
        lock (Gate)
        {
            var all = Load();
            var index = all.FindIndex(i => i.Id == invite.Id);
            if (index < 0)
            {
                return false;
            }

            all[index] = invite;
            _file.Save(all);
            return true;
        }
    }

    /// <summary>Removes invitations; returns how many were removed.</summary>
    public int RemoveWhere(Func<GuestInvite, bool> remove)
    {
        lock (Gate)
        {
            var all = Load();
            var removed = all.RemoveAll(i => remove(i));
            if (removed > 0)
            {
                _file.Save(all);
            }

            return removed;
        }
    }

    /// <summary>
    /// The invitations as rows of the history (docs/features/history.md), noted only by a write that
    /// asks for the plan. One that got an answer since is no longer as the history left it and stays.
    /// </summary>
    internal History.IHistoryRows HistoryRows => new History.HistoryRows<GuestInvite>("invites", Gate, Load, i => i.Id, rows => _file.Save([.. rows]));

    /// <summary>SHA-256 of a secret, base64url (link tokens and guests' edit secrets).</summary>
    public static string Hash(string secret) =>
        Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    /// <summary>A new random secret (link token, edit cookie).</summary>
    public static string NewSecret() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));

    private List<GuestInvite> Load() =>
        _file.Load(i => !string.IsNullOrWhiteSpace(i.Id) && !string.IsNullOrWhiteSpace(i.TokenHash))
            ?.Select(i => i with { Answers = i.Answers ?? [], Parties = i.Parties ?? new Dictionary<string, GuestParty>() })
            .ToList()
        ?? [];
}
