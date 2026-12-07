using System.Text.Json;

namespace DAOlicious.Web.Operations;

/// <summary>One recorded error (log level Error or Critical).</summary>
public sealed record ErrorEntry(DateTimeOffset Time, string Category, string Message, string? Exception);

/// <summary>
/// Keeps the latest errors in a small JSON-lines file on the data volume, so they
/// survive the machine sleeping and the scheduled ops check (<c>/ops/status</c>) can
/// count them. Writing never throws: monitoring must not take the app down.
/// </summary>
public sealed class ErrorJournal(string filePath, TimeProvider time)
{
    /// <summary>How many entries the file keeps at most.</summary>
    public const int MaxEntries = 500;

    private const int TrimEvery = 50;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly Lock _gate = new();
    private int _appendsSinceTrim;

    /// <summary>Path of the journal file.</summary>
    public string FilePath => filePath;

    /// <summary>Appends an error. Long texts are cut, nothing is thrown.</summary>
    public void Record(string category, string message, Exception? exception)
    {
        ArgumentNullException.ThrowIfNull(message);
        var entry = new ErrorEntry(
            time.GetUtcNow(),
            category,
            Cut(message, 500),
            exception is null ? null : Cut($"{exception.GetType().Name}: {exception.Message}", 500));
        lock (_gate)
        {
            try
            {
                _ = Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
                File.AppendAllText(filePath, JsonSerializer.Serialize(entry, Json) + "\n");
                if (++_appendsSinceTrim >= TrimEvery)
                {
                    _appendsSinceTrim = 0;
                    Trim();
                }
            }
            catch (IOException)
            {
                // Disk full or read-only: losing a log line is better than failing the request.
            }
            catch (UnauthorizedAccessException)
            {
                // Same as above.
            }
        }
    }

    /// <summary>Entries at or after <paramref name="since"/>, newest first.</summary>
    public IReadOnlyList<ErrorEntry> Since(DateTimeOffset since)
    {
        lock (_gate)
        {
            return [.. ReadAll().Where(e => e.Time >= since).OrderByDescending(e => e.Time)];
        }
    }

    private void Trim()
    {
        var all = ReadAll();
        if (all.Count > MaxEntries)
        {
            File.WriteAllLines(filePath, all.Skip(all.Count - MaxEntries).Select(e => JsonSerializer.Serialize(e, Json)));
        }
    }

    private List<ErrorEntry> ReadAll()
    {
        if (!File.Exists(filePath))
        {
            return [];
        }

        var entries = new List<ErrorEntry>();
        foreach (var line in File.ReadLines(filePath))
        {
            try
            {
                if (JsonSerializer.Deserialize<ErrorEntry>(line, Json) is { } e)
                {
                    entries.Add(e);
                }
            }
            catch (JsonException)
            {
                // A half-written line after a crash: skip it.
            }
        }

        return entries;
    }

    private static string Cut(string text, int max) => text.Length <= max ? text : text[..max] + "…";
}
