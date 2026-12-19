using System.Text.Json;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Import;

/// <summary>
/// The cookbook a draft comes from (docs/features/cookbook-pages.md): kept next to the draft as <c>book.json</c>, so
/// the ingest never sees it, and written into the household's extras by the save job once the
/// recipe has its id (<see cref="ImportJobWorker"/>).
/// </summary>
public sealed partial class DraftStore
{
    private static readonly JsonSerializerOptions BookJson = new(JsonSerializerDefaults.Web);

    /// <summary>Stores the book of a draft; null removes it.</summary>
    public void SaveBook(string id, BookReference? book)
    {
        var path = Path.Combine(FolderOf(id), "book.json");
        if (book is null)
        {
            File.Delete(path);
            return;
        }

        File.WriteAllText(path, JsonSerializer.Serialize(book, BookJson));
    }

    /// <summary>The book of a draft, or null when none was given (or the file is unreadable).</summary>
    public BookReference? Book(string id)
    {
        var path = Path.Combine(FolderOf(id), "book.json");
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<BookReference>(File.ReadAllText(path), BookJson) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
