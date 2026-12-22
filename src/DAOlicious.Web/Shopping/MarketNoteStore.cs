using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Shopping;

/// <summary>
/// A note the household keeps about one of its markets ("laktosefreier Rahm: Kühlregal
/// hinten links"). Plain text, no rating and no knowledge base behind it.
/// </summary>
/// <param name="Id">Stable id of the note.</param>
/// <param name="MarketId">OSM id of the market ("node/123").</param>
/// <param name="Text">The note, trimmed and at most <see cref="MaxLength"/> characters.</param>
/// <param name="Author">Name of the signed-in account that wrote it; null with the shared site password.</param>
/// <param name="At">When it was written.</param>
public sealed record MarketNote(string Id, string MarketId, string Text, string? Author, DateTimeOffset At)
{
    /// <summary>Longest note that is kept.</summary>
    public const int MaxLength = 300;

    /// <summary>Most notes kept per market (a list in the store, not a document).</summary>
    public const int MaxPerMarket = 20;
}

/// <summary>
/// The household's notes per market in <c>market-notes.json</c> next to the profiles (also
/// in the backup). Notes are kept when a market stops being a favourite, so marking it again
/// brings them back. Runtime path: file reads and writes only.
/// <paramref name="gate"/> is the household's lock (ADR 0027); without one the store locks on its own.
/// </summary>
public sealed class MarketNoteStore(string filePath, Lock? gate = null, HouseholdStamp? stamp = null)
{
    /// <summary>File name next to the profiles (also in the backup).</summary>
    public const string FileName = "market-notes.json";

    private readonly Lock _gate = gate ?? new();
    private readonly JsonListFile<MarketNote> _file = new(filePath, stamp);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>Notes by market id, oldest first within a market.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<MarketNote>> ByMarket()
    {
        lock (_gate)
        {
            return Load()
                .GroupBy(n => n.MarketId, StringComparer.Ordinal)
                .ToDictionary(
                    g => g.Key,
                    g => (IReadOnlyList<MarketNote>)[.. g.OrderBy(n => n.At)],
                    StringComparer.Ordinal);
        }
    }

    /// <summary>The notes of one market, oldest first.</summary>
    public IReadOnlyList<MarketNote> For(string marketId) =>
        ByMarket().TryGetValue(marketId, out var notes) ? notes : [];

    /// <summary>
    /// Adds a note (line breaks kept, trimmed, cut to <see cref="MarketNote.MaxLength"/>).
    /// Returns false and stores nothing for an empty text, a missing market id or a market
    /// that already has <see cref="MarketNote.MaxPerMarket"/> notes.
    /// </summary>
    public bool Add(string? marketId, string? text, string? author, DateTimeOffset at)
    {
        var clean = Clean(text);
        if (string.IsNullOrWhiteSpace(marketId) || clean.Length == 0)
        {
            return false;
        }

        lock (_gate)
        {
            var all = Load();
            if (all.Count(n => n.MarketId == marketId) >= MarketNote.MaxPerMarket)
            {
                return false;
            }

            var name = string.IsNullOrWhiteSpace(author) ? null : author.Trim();
            all.Add(new MarketNote(StoreText.NewId(), marketId, clean, name, at));
            _file.Save(all);
            return true;
        }
    }

    /// <summary>Removes a note of a market; ids that do not match are ignored.</summary>
    public void Remove(string? marketId, string? noteId)
    {
        if (string.IsNullOrWhiteSpace(marketId) || string.IsNullOrWhiteSpace(noteId))
        {
            return;
        }

        lock (_gate)
        {
            var all = Load();
            if (all.RemoveAll(n => n.MarketId == marketId && n.Id == noteId) > 0)
            {
                _file.Save(all);
            }
        }
    }

    /// <summary>Trims a note, unifies line breaks and cuts it to <see cref="MarketNote.MaxLength"/>.</summary>
    public static string Clean(string? text)
    {
        var clean = (text ?? "").Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
        if (clean.Length <= MarketNote.MaxLength)
        {
            return clean;
        }

        // Never split an emoji (a surrogate pair) at the cut.
        var cut = char.IsHighSurrogate(clean[MarketNote.MaxLength - 1]) ? MarketNote.MaxLength - 1 : MarketNote.MaxLength;
        return clean[..cut].TrimEnd();
    }

    private List<MarketNote> Load() =>
        [.. _file.Load(n => n is { Id.Length: > 0, MarketId.Length: > 0, Text.Length: > 0 }) ?? []];
}
