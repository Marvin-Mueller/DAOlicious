using System.Text.Json;

namespace DAOlicious.Web.Operations;

/// <summary>One message from the in-app feedback form.</summary>
/// <param name="Id">Stable id, used to mark it as filed.</param>
/// <param name="Time">When it was sent (UTC).</param>
/// <param name="Text">What the user wrote.</param>
/// <param name="Version">App version at that time.</param>
/// <param name="Language">UI language of the sender.</param>
public sealed record FeedbackItem(string Id, DateTimeOffset Time, string Text, string Version, string Language);

/// <summary>
/// Feedback waits in a JSON-lines file on the data volume until the hourly watch
/// (<c>watch.yml</c>, <c>scripts/watch-live.py</c>) has filed it as an issue in the private data repo.
/// So the app needs no GitHub token: only the workflow talks to GitHub.
/// </summary>
public sealed class FeedbackStore(string directory, TimeProvider time)
{
    /// <summary>Longest accepted message.</summary>
    public const int MaxLength = 2000;

    /// <summary>Most messages that may wait at once (protects the 1 GB volume).</summary>
    public const int MaxPending = 200;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly Lock _gate = new();

    private string PendingPath => Path.Combine(directory, "feedback.jsonl");

    private string FiledPath => Path.Combine(directory, "feedback-filed.jsonl");

    /// <summary>Stores a message. Returns false when it is empty or too many are waiting.</summary>
    public bool Add(string? text, string version, string language)
    {
        var clean = text?.Trim() ?? "";
        if (clean.Length == 0)
        {
            return false;
        }

        if (clean.Length > MaxLength)
        {
            clean = clean[..MaxLength];
        }

        lock (_gate)
        {
            if (Read(PendingPath).Count >= MaxPending)
            {
                return false;
            }

            var item = new FeedbackItem(Guid.NewGuid().ToString("N")[..12], time.GetUtcNow(), clean, version, language);
            _ = Directory.CreateDirectory(directory);
            // Starts on a new line: a message cut off by a crash must not take this one with it.
            File.AppendAllText(PendingPath, "\n" + JsonSerializer.Serialize(item, Json) + "\n");
            return true;
        }
    }

    /// <summary>Messages not yet filed as issues, oldest first.</summary>
    public IReadOnlyList<FeedbackItem> Pending()
    {
        lock (_gate)
        {
            return Read(PendingPath);
        }
    }

    /// <summary>Moves the given messages from pending to the filed log. Returns how many moved.</summary>
    public int MarkFiled(IEnumerable<string> ids)
    {
        var done = ids.ToHashSet(StringComparer.Ordinal);
        lock (_gate)
        {
            var pending = Read(PendingPath);
            var filed = pending.Where(f => done.Contains(f.Id)).ToList();
            if (filed.Count == 0)
            {
                return 0;
            }

            File.AppendAllLines(FiledPath, filed.Select(f => JsonSerializer.Serialize(f, Json)));
            // In one step: the watchdog may kill the app at any moment, and these are not filed yet.
            var temp = PendingPath + ".tmp";
            File.WriteAllLines(temp, pending.Where(f => !done.Contains(f.Id)).Select(f => JsonSerializer.Serialize(f, Json)));
            File.Move(temp, PendingPath, overwrite: true);
            return filed.Count;
        }
    }

    private static List<FeedbackItem> Read(string path)
    {
        if (!File.Exists(path))
        {
            return [];
        }

        var items = new List<FeedbackItem>();
        foreach (var line in File.ReadLines(path))
        {
            try
            {
                if (JsonSerializer.Deserialize<FeedbackItem>(line, Json) is { } item)
                {
                    items.Add(item);
                }
            }
            catch (JsonException)
            {
                // Half-written line after a crash: skip it.
            }
        }

        return items;
    }
}
