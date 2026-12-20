using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Where a recipe of the household comes from when it is a cookbook page (docs/features/cookbook-pages.md): the
/// book's title, and as far as known its author and the page. Household knowledge, stored in
/// <see cref="RecipeExtras.Book"/>, never in the shared recipe row. Pure.
/// </summary>
/// <param name="Title">Title of the book (required).</param>
/// <param name="Author">Author, or null.</param>
/// <param name="Page">Page as typed ("42", "42–43"), or null.</param>
public sealed record BookReference(string Title, string? Author = null, string? Page = null)
{
    /// <summary>Longest title and author that are kept.</summary>
    public const int MaxLength = 120;

    /// <summary>Longest page text that is kept.</summary>
    public const int MaxPageLength = 20;

    /// <summary>
    /// A reference from what was typed: trimmed, folded to one line, cut to the limits; null
    /// when the title is empty (clearing the title removes the book).
    /// </summary>
    public static BookReference? From(string? title, string? author, string? page) =>
        Clean(title, MaxLength) is { } t ? new BookReference(t, Clean(author, MaxLength), Clean(page, MaxPageLength)) : null;

    /// <summary>The line shown in place of the source link: "Aus „Titel“ von Autor, S. 42".</summary>
    public string Display(Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        var from = t["Book.From", Title] + (Author is { } author ? " " + t["Book.By", author] : "");
        return Page is { } page ? from + ", " + t["Book.Page", page] : from;
    }

    private static string? Clean(string? value, int max)
    {
        var text = string.Join(' ', (value ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length > max)
        {
            text = text[..max].TrimEnd();
        }

        return text.Length == 0 ? null : text;
    }
}
