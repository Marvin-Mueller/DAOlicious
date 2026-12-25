using System.Text.Json;

namespace DAOlicious.Web.Import;

/// <summary>The household's cookbook as a PDF for a book printer.</summary>
/// <param name="Id">Its folder.</param>
/// <param name="Pages">Number of pages; null while it is not laid out.</param>
/// <param name="SkippedPhotos">Photos that could not be printed: their place in the book is empty.</param>
/// <param name="Gift">Laid out to be given away: without notes and what the household does not tolerate.</param>
/// <param name="Title">The name printed on it; the book may be called something else by now.</param>
/// <param name="Path">The file.</param>
public sealed record CookbookPdfFile(string Id, int? Pages, int SkippedPhotos, bool Gift, string Title, string Path);

/// <summary>
/// The cookbook for a book printer (docs/features/printed-cookbook.md): a folder with <c>sheets.json</c>, which the
/// ingest (<c>daolicious_ingest.book_pdf</c>) turns into <c>book.pdf</c> and, last, <c>pages.json</c>.
/// </summary>
public sealed partial class DraftStore
{
    private const string BookFile = "book.pdf";
    private const string PagesFile = "pages.json";

    /// <summary>Not <c>book.json</c>: that names the printed book a draft comes from.</summary>
    private const string SheetsFile = "sheets.json";
    private const string GiftMark = "gift.txt";
    private const string TitleFile = "title.txt";

    /// <summary>Held while the household's book is looked up, replaced and queued: two phones may order at once.</summary>
    public Lock CookbookGate { get; } = new();

    /// <summary>Creates the folder for a book and drops the household's last one: a book with photos is large, and the volume small.</summary>
    /// <param name="sheets">What the ingest lays out.</param>
    /// <param name="title">The name printed on it.</param>
    /// <param name="gift">Whether it is the book to give away.</param>
    public string CreateCookbook(string sheets, string title, bool gift)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sheets);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        RemoveExpired();
        while (Cookbook() is { } last)
        {
            Drop(last.Id);
        }

        var id = Guid.NewGuid().ToString("N");
        var folder = Directory.CreateDirectory(FolderOf(id)).FullName;
        if (gift)
        {
            File.WriteAllText(Path.Combine(folder, GiftMark), "");
        }

        File.WriteAllText(Path.Combine(folder, TitleFile), title);
        File.WriteAllText(Path.Combine(folder, SheetsFile), sheets);
        return id;
    }

    /// <summary>Whether the book of a folder is made from exactly these sheets.</summary>
    public bool IsCookbookOf(string id, string sheets)
    {
        try
        {
            return File.ReadAllText(Path.Combine(FolderOf(id), SheetsFile)) == sheets;
        }
        catch (IOException)
        {
            return false;
        }
    }

    /// <summary>The household's last book; null without one.</summary>
    public CookbookPdfFile? Cookbook()
    {
        var id = Directory.Exists(Root)
            ? Directory.EnumerateDirectories(Root).Select(d => Path.GetFileName(d)).FirstOrDefault(d => IsValidId(d) && File.Exists(Path.Combine(FolderOf(d), SheetsFile)))
            : null;
        if (id is null)
        {
            return null;
        }

        var (pages, skipped) = ResultOf(id);
        return new CookbookPdfFile(id, pages, skipped, File.Exists(Path.Combine(FolderOf(id), GiftMark)), TitleOf(id), Path.Combine(FolderOf(id), BookFile));
    }

    private void Drop(string id)
    {
        // Without its sheets the folder is no book any more, even if the rest stays for a moment.
        File.Delete(Path.Combine(FolderOf(id), SheetsFile));
        try
        {
            Delete(id);
        }
        catch (IOException)
        {
            // The ingest is still writing into it: RemoveExpired takes the folder later.
        }
    }

    private string TitleOf(string id)
    {
        try
        {
            return File.ReadAllText(Path.Combine(FolderOf(id), TitleFile));
        }
        catch (IOException)
        {
            // The folder is being dropped right now.
            return "";
        }
    }

    private (int? Pages, int SkippedPhotos) ResultOf(string id)
    {
        try
        {
            using var result = JsonDocument.Parse(File.ReadAllText(Path.Combine(FolderOf(id), PagesFile)));
            return (result.RootElement.GetProperty("pages").GetInt32(), result.RootElement.GetProperty("skipped").GetInt32());
        }
        catch (Exception ex) when (ex is IOException or JsonException or KeyNotFoundException)
        {
            return (null, 0);
        }
    }
}
