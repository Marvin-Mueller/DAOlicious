namespace DAOlicious.Data;

/// <summary>The household's note on a recipe: the server and the app clean it alike, so a note looks the same before and after it was sent.</summary>
public static class RecipeNotes
{
    /// <summary>Longest note that is kept.</summary>
    public const int MaxLength = 2000;

    /// <summary>The note as it is stored: trimmed and cut to <see cref="MaxLength"/>; null when nothing is left.</summary>
    /// <param name="note">What was typed.</param>
    public static string? Clean(string? note)
    {
        var text = (note ?? "").Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
        if (text.Length > MaxLength)
        {
            text = text[..MaxLength].TrimEnd();
        }

        return text.Length == 0 ? null : text;
    }
}
