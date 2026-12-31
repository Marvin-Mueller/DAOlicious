using System.Security.Cryptography;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Household;

/// <summary>One further household in <c>households.json</c> (ADR 0036, decision 2).</summary>
/// <param name="Id">Random id, 10 base32 characters.</param>
/// <param name="Name">The name given when it was created (may be empty).</param>
/// <param name="Directory">Its folder, relative to the data root (<c>households/&lt;id&gt;</c>).</param>
/// <param name="CreatedAt">When it was created.</param>
public sealed record HouseholdEntry(string Id, string Name, string Directory, DateTimeOffset CreatedAt);

/// <summary>
/// The global index of further households, <c>households.json</c> in the data root (ADR 0036,
/// decision 2). Household one is never listed: it is the data root itself, and a
/// missing index means "only household one". Entries are never moved: a household's folder
/// stays where it was created until the household is deleted.
/// </summary>
/// <param name="dataRoot">The data root (household one's folder).</param>
/// <param name="clock">Clock for the creation date.</param>
public sealed class HouseholdIndex(string dataRoot, TimeProvider clock)
{
    /// <summary>File name of the index in the data root.</summary>
    public const string FileName = "households.json";

    /// <summary>Folder under the data root that holds the further households.</summary>
    public const string Folder = "households";

    /// <summary>Length of a household id.</summary>
    public const int IdLength = 10;

    private const string Base32 = "abcdefghijklmnopqrstuvwxyz234567";

    private readonly Lock _lock = new();
    private readonly JsonListFile<HouseholdEntry> _file = new(Path.Combine(dataRoot, FileName));

    /// <summary>The data root the entries' directories are relative to.</summary>
    public string DataRoot { get; } = dataRoot;

    /// <summary>Every listed household, oldest first.</summary>
    public IReadOnlyList<HouseholdEntry> All()
    {
        lock (_lock)
        {
            return [.. _file.Load(IsValid) ?? []];
        }
    }

    /// <summary>
    /// Whether there is no further household for certain. <see cref="All"/> is empty for a damaged
    /// file too; whoever may only do something for a single household must not take that as a yes.
    /// </summary>
    public bool IsSurelyEmpty()
    {
        lock (_lock)
        {
            try
            {
                return _file.Load(IsValid) is not { Count: > 0 }
                    && (!File.Exists(_file.FilePath) || File.ReadAllText(_file.FilePath).Trim() == "[]");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }

    /// <summary>The listed household with this id, or null.</summary>
    public HouseholdEntry? Find(string? id) =>
        string.IsNullOrEmpty(id) ? null : All().FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.Ordinal));

    /// <summary>The absolute folder of a listed household.</summary>
    public string DirectoryOf(HouseholdEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return Path.GetFullPath(Path.Combine(DataRoot, entry.Directory));
    }

    /// <summary>Creates a new, empty household: a fresh id, its folder and its entry.</summary>
    /// <param name="name">Its name (trimmed, at most 60 characters).</param>
    public HouseholdEntry Create(string? name)
    {
        var trimmed = (name ?? string.Empty).Trim();
        lock (_lock)
        {
            var entries = _file.Load(IsValid) ?? [];
            string id;
            do
            {
                id = NewId();
            }
            while (entries.Any(e => e.Id == id));

            var entry = new HouseholdEntry(id, trimmed.Length > 60 ? trimmed[..60] : trimmed, $"{Folder}/{id}", clock.GetUtcNow());
            _ = System.IO.Directory.CreateDirectory(DirectoryOf(entry));
            _file.Save([.. entries, entry]);
            return entry;
        }
    }

    /// <summary>Drops a household's entry; its folder is the caller's to delete.</summary>
    /// <returns>The dropped entry, or null when it was not listed.</returns>
    public HouseholdEntry? Remove(string id)
    {
        lock (_lock)
        {
            var entries = _file.Load(IsValid) ?? [];
            if (entries.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.Ordinal)) is not { } entry)
            {
                return null;
            }

            _file.Save([.. entries.Where(e => e != entry)]);
            return entry;
        }
    }

    /// <summary>Whether a value has the shape of a household id (no path characters).</summary>
    public static bool IsId(string? value) =>
        value is { Length: IdLength } && value.All(c => Base32.Contains(c, StringComparison.Ordinal));

    private static string NewId() =>
        string.Concat(RandomNumberGenerator.GetBytes(IdLength).Select(b => Base32[b % Base32.Length]));

    /// <summary>
    /// Only entries whose folder is the one the id names: a hand-edited index cannot point a
    /// household at another folder (household one's included).
    /// </summary>
    private static bool IsValid(HouseholdEntry entry) =>
        IsId(entry.Id) && string.Equals(entry.Directory, $"{Folder}/{entry.Id}", StringComparison.Ordinal);
}
