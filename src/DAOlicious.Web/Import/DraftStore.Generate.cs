using System.Globalization;

namespace DAOlicious.Web.Import;

/// <summary>Drafts from leftovers (docs/features/leftovers.md): a request file and a daily cap.</summary>
public sealed partial class DraftStore
{
    /// <summary>At most this many drafts from leftovers per household within a day.</summary>
    public const int MaxGeneratedPerDay = 5;

    /// <summary>The draft's <c>source_kind</c> when the model wrote it.</summary>
    public const string GeneratedKind = "generated";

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
        return CreateGenerated(request.ToJson(), back);
    }

    private string? CreateGenerated(string request, string? back)
    {
        if (!CountToday(GeneratedLog, MaxGeneratedPerDay))
        {
            return null;
        }

        var id = Guid.NewGuid().ToString("N");
        RemoveExpired();
        var dir = Directory.CreateDirectory(FolderOf(id)).FullName;
        if (back is { Length: > 0 })
        {
            File.WriteAllText(Path.Combine(dir, BackFile), back);
        }

        File.WriteAllText(Path.Combine(dir, GenerateFile), request);
        return id;
    }

    /// <summary>True when the model drafts the recipe (leftovers, a missed dish) rather than reading it from a source.</summary>
    public bool IsGenerated(string id) =>
        IsValidId(id) && File.Exists(Path.Combine(FolderOf(id), GenerateFile));

    /// <summary>The address a drafted recipe was asked for from, or null.</summary>
    public string? GeneratedBackOf(string id)
    {
        var path = IsValidId(id) ? Path.Combine(FolderOf(id), BackFile) : null;
        return path is not null && File.Exists(path) ? File.ReadAllText(path).Trim() : null;
    }

    /// <summary>Drafts from leftovers started within the last 24 hours.</summary>
    public int GeneratedToday() => LoggedToday(GeneratedLog);

    /// <summary>Counts one more use in a log file; false when <paramref name="max"/> is reached within 24 hours.</summary>
    private bool CountToday(string log, int max)
    {
        lock (GenerateLock)
        {
            if (LoggedToday(log) >= max)
            {
                return false;
            }

            _ = Directory.CreateDirectory(Root);
            File.AppendAllLines(Path.Combine(Root, log), [time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture)]);
            return true;
        }
    }

    private int LoggedToday(string log)
    {
        var path = Path.Combine(Root, log);
        if (!File.Exists(path))
        {
            return 0;
        }

        var since = time.GetUtcNow() - TimeSpan.FromDays(1);
        return File.ReadLines(path).Count(line =>
            DateTimeOffset.TryParse(line, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at) && at > since);
    }
}
