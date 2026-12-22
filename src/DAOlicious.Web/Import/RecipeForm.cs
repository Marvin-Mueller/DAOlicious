using DAOlicious.Web.Recipes;
using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Import;

/// <summary>Times and servings typed into a recipe form, as the draft stores them.</summary>
public sealed record RecipeNumbers(int? PrepTimeMinutes, int? CookTimeMinutes, int? TotalTimeMinutes, int? Servings);

/// <summary>
/// Reads and writes the number fields of the recipe forms (edit page, draft check page).
/// Empty means unknown; anything else must be a whole number in a sane range.
/// </summary>
public static class RecipeFormNumbers
{
    /// <summary>Longest time accepted, in minutes (two days, e.g. a long fermentation).</summary>
    public const int MaxMinutes = 2880;

    /// <summary>A stored number as the field shows it (no grouping), or empty.</summary>
    public static string? Format(int? value) => value?.ToString(CultureInfo.InvariantCulture);

    /// <summary>Minutes from 0 to <see cref="MaxMinutes"/>; empty gives null.</summary>
    public static bool TryMinutes(string? text, out int? minutes) => TryNumber(text, 0, MaxMinutes, out minutes);

    /// <summary>Servings from 1 to <see cref="Portions.MaxServings"/>; empty gives null.</summary>
    public static bool TryServings(string? text, out int? servings) =>
        TryNumber(text, 1, Portions.MaxServings, out servings);

    private static bool TryNumber(string? text, int min, int max, out int? number)
    {
        number = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            && value >= min && value <= max)
        {
            number = value;
            return true;
        }

        return false;
    }
}

/// <summary>
/// The fields both recipe forms share (edit page, draft check page): title, one ingredient or
/// step per line, times and servings. The pages derive their form class from it and check it
/// with <see cref="Check"/> before anything is saved.
/// </summary>
public class RecipeFormInput
{
    public string? Title { get; set; }

    /// <summary>All ingredients as one text, one per line (posted by clients without the rows).</summary>
    public string? Ingredients { get; set; }

    /// <summary>All steps as one text, one per line.</summary>
    public string? Steps { get; set; }

    /// <summary>One ingredient per row (RecipeDraftFields); wins over <see cref="Ingredients"/> when posted.</summary>
    public IReadOnlyList<string?>? IngredientRows { get; set; }

    /// <summary>One step per row; wins over <see cref="Steps"/> when posted.</summary>
    public IReadOnlyList<string?>? StepRows { get; set; }

    public string? Prep { get; set; }
    public string? Cook { get; set; }
    public string? Total { get; set; }
    public string? Servings { get; set; }
    public string? BookTitle { get; set; }
    public string? BookAuthor { get; set; }
    public string? BookPage { get; set; }

    /// <summary>A link to where the recipe comes from (Instagram, TikTok, any page); only for own recipes.</summary>
    public string? SourceLink { get; set; }

    /// <summary>
    /// The typed link as an absolute http(s) address ("instagram.com/p/…" gets https://), or
    /// null when empty or not one.
    /// </summary>
    public string? SourceUrl
    {
        get
        {
            var text = SourceLink?.Trim() ?? string.Empty;
            if (text.Length > 0 && !text.Contains("://", StringComparison.Ordinal))
            {
                text = "https://" + text;
            }

            return Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
                && uri.Host.Contains('.', StringComparison.Ordinal)
                ? uri.AbsoluteUri
                : null;
        }
    }

    /// <summary>The cookbook typed into the form (docs/features/cookbook-pages.md); null when the title is empty.</summary>
    public BookReference? Book => BookReference.From(BookTitle, BookAuthor, BookPage);

    /// <summary>Fills the book fields from a stored reference.</summary>
    public void SetBook(BookReference? book)
    {
        BookTitle = book?.Title;
        BookAuthor = book?.Author;
        BookPage = book?.Page;
    }

    /// <summary>Ingredients, one per non-empty line.</summary>
    public IReadOnlyList<string> IngredientLines => IngredientRows is { } rows ? Rows(rows) : Lines(Ingredients);

    /// <summary>Steps, one per non-empty line.</summary>
    public IReadOnlyList<string> StepLines => StepRows is { } rows ? Rows(rows) : Lines(Steps);

    /// <summary>The first problem as a text, or null with the parsed numbers.</summary>
    public TextRef? Check(out RecipeNumbers numbers)
    {
        numbers = new RecipeNumbers(null, null, null, null);
        if (string.IsNullOrWhiteSpace(Title) || IngredientLines.Count == 0)
        {
            return new TextRef("Draft.Error.Missing");
        }

        if (!RecipeFormNumbers.TryMinutes(Prep, out var prep) || !RecipeFormNumbers.TryMinutes(Cook, out var cook)
            || !RecipeFormNumbers.TryMinutes(Total, out var total))
        {
            return new TextRef("Edit.Error.Time");
        }

        if (!RecipeFormNumbers.TryServings(Servings, out var servings))
        {
            return new TextRef("Draft.Error.Servings");
        }

        if (!string.IsNullOrWhiteSpace(SourceLink) && SourceUrl is null)
        {
            return new TextRef("Source.Error");
        }

        numbers = new RecipeNumbers(prep, cook, total, servings);
        return null;
    }

    /// <summary>A row is one ingredient or step, even when its text box got a line break.</summary>
    private static List<string> Rows(IReadOnlyList<string?> rows) =>
        [.. rows.Select(r => (r ?? string.Empty).ReplaceLineEndings(" ").Trim()).Where(r => r.Length > 0)];

    private static List<string> Lines(string? text) =>
        [.. (text ?? string.Empty).Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];
}
