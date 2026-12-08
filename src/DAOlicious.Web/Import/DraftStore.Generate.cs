using System.Globalization;

namespace DAOlicious.Web.Import;

/// <summary>Drafts from leftovers (wish 28c, ADR 0048): a request file and a daily cap.</summary>
public sealed partial class DraftStore
{
    /// <summary>At most this many drafts from leftovers per household within a day.</summary>
    public const int MaxGeneratedPerDay = 5;

    private const string GeneratedLog = "generated.log";

    /// <summary>
    /// Creates a draft folder with <c>generate.json</c> for the reading job and returns its id,
    /// or null when today's cap is reached. Each draft is counted, also when it is later
    /// discarded or saved.
    /// </summary>
    public string? CreateGenerated(LeftoverDraftRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (GeneratedToday() >= MaxGeneratedPerDay)
        {
            return null;
        }

        PruneOld();
        var id = Guid.NewGuid().ToString("N");
        var dir = Directory.CreateDirectory(FolderOf(id)).FullName;
        File.WriteAllText(Path.Combine(dir, "generate.json"), request.ToJson());
        File.AppendAllLines(Path.Combine(Root, GeneratedLog), [time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture)]);
        return id;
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
