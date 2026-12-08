using System.Globalization;

namespace DAOlicious.Web.Import;

/// <summary>Drafts from leftovers (wish 28c, docs/features/leftovers.md): a request file and a daily cap.</summary>
public sealed partial class DraftStore
{
    /// <summary>At most this many drafts from leftovers per household within a day.</summary>
    public const int MaxGeneratedPerDay = 5;

    private const string GeneratedLog = "generated.log";
    private const string GenerateFile = "generate.json";
    private const string BackFile = "back.txt";

    /// <summary>
    /// Check and append of the cap must not interleave (a double tap at 4 of 5 made 6 calls).
    /// Static: the store may be created per household and request, the log file is what counts.
    /// </summary>
    private static readonly Lock GenerateLock = new();

    /// <summary>
    /// Creates a draft folder with <c>generate.json</c> for the reading job and returns its id,
    /// or null when today's cap is reached. Each draft is counted, also when it is later
    /// discarded or saved. <paramref name="back"/> is the list address "Try again" returns to.
    /// </summary>
    public string? CreateGenerated(LeftoverDraftRequest request, string? back = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        string id;
        lock (GenerateLock)
        {
            if (GeneratedToday() >= MaxGeneratedPerDay)
            {
                return null;
            }

            _ = Directory.CreateDirectory(Root);
            File.AppendAllLines(Path.Combine(Root, GeneratedLog), [time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture)]);
            id = Guid.NewGuid().ToString("N");
        }

        PruneOld();
        var dir = Directory.CreateDirectory(FolderOf(id)).FullName;
        if (back is { Length: > 0 })
        {
            File.WriteAllText(Path.Combine(dir, BackFile), back);
        }

        File.WriteAllText(Path.Combine(dir, GenerateFile), request.ToJson());
        return id;
    }

    /// <summary>True when the draft is drafted from leftovers rather than read from a source.</summary>
    public bool IsGenerated(string id) =>
        IsValidId(id) && File.Exists(Path.Combine(FolderOf(id), GenerateFile));

    /// <summary>The list address a draft from leftovers was started from, or null.</summary>
    public string? GeneratedBackOf(string id)
    {
        var path = IsValidId(id) ? Path.Combine(FolderOf(id), BackFile) : null;
        return path is not null && File.Exists(path) ? File.ReadAllText(path).Trim() : null;
    }

    /// <summary>Drafts from leftovers started within the last 24 hours.</summary>
    public int GeneratedToday()
    {
        var path = Path.Combine(Root, GeneratedLog);
        if (!File.Exists(path))
        {
            return 0;
        }

        var since = time.GetUtcNow() - TimeSpan.FromDays(1);
        return File.ReadLines(path).Count(line =>
            DateTimeOffset.TryParse(line, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at) && at > since);
    }
}
