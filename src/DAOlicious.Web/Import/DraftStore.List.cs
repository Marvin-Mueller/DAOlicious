using System.Text.Json;
using System.Text.Json.Serialization;

namespace DAOlicious.Web.Import;

/// <summary>
/// Shopping lists to check before they go on the household's own (ADR 0095): draft folders marked
/// <c>kind.txt</c> = <c>list</c>. The ingest reads a photo into <c>list.json</c>; of a pasted text
/// the app writes it itself, no model is needed for that.
/// </summary>
public sealed partial class DraftStore
{
    private const string ListKind = "list";
    private const string ListFile = "list.json";
    private static readonly Lock TakeLock = new();

    private sealed record ListLines(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("lines")] IReadOnlyList<string>? Lines,
        [property: JsonPropertyName("missed")] bool Missed = false);

    /// <summary>Creates a folder with the photos of a shopping list and returns its id.</summary>
    public async Task<string> CreateListAsync(IReadOnlyList<DraftFile> files, CancellationToken ct)
    {
        var id = await CreateAsync(files, text: null, url: null, ct).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(FolderOf(id), "kind.txt"), ListKind, ct).ConfigureAwait(false);
        return id;
    }

    /// <summary>Creates a folder with a pasted list, already taken apart, and returns its id.</summary>
    public async Task<string> CreateListAsync(string text, IReadOnlyList<string> lines, CancellationToken ct)
    {
        var id = await CreateAsync([], text, url: null, ct).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(FolderOf(id), ListFile), JsonSerializer.Serialize(new ListLines(1, lines)), ct).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(FolderOf(id), "kind.txt"), ListKind, ct).ConfigureAwait(false);
        return id;
    }

    /// <summary>True when the id names a list that still waits to be checked.</summary>
    public bool IsList(string? id) => IsValidId(id) && ReadLine(id!, "kind.txt") == ListKind;

    /// <summary>The lines of a list, or null while it is not read (yet).</summary>
    public IReadOnlyList<string>? ListLinesOf(string? id) =>
        IsList(id) && ReadPlateFile<ListLines>(id!, ListFile) is { Version: 1, Lines: { Count: > 0 } lines } ? lines : null;

    /// <summary>True when part of the photo could not be read.</summary>
    public bool ListHasGaps(string id) => IsList(id) && ReadPlateFile<ListLines>(id, ListFile) is { Missed: true };

    /// <summary>The words a list was pasted as, or null for a photo.</summary>
    public string? ListTextOf(string id) => IsList(id) ? ReadLine(id, "text.txt") : null;

    /// <summary>
    /// Runs <paramref name="add"/> for a checked list and then deletes it, so a write that fails can be
    /// tried again. Does nothing when the list is gone already (a second tap, also one at the same time).
    /// </summary>
    public void TakeList(string? id, Action add)
    {
        ArgumentNullException.ThrowIfNull(add);
        lock (TakeLock)
        {
            if (IsList(id))
            {
                add();
                Delete(id!);
            }
        }
    }
}
