using DAOlicious.Domain;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// How one person got on with a recipe after cooking it ("Tolerated it?"). Stored with the
/// household's extras (<see cref="RecipeExtras.Tried"/>), one entry per person, the latest
/// answer wins. Only shown, never rated: the traffic light stays what the flags say.
/// </summary>
/// <param name="PersonId">Id of the person in <c>profiles.json</c>.</param>
/// <param name="Tolerated">true = tolerated it, false = did not.</param>
/// <param name="On">Day of the answer (UTC).</param>
/// <param name="Note">Short note, e.g. "half a portion was fine"; null when none.</param>
public sealed record TriedEntry(string PersonId, bool Tolerated, DateOnly On, string? Note = null)
{
    /// <summary>Longest note that is kept.</summary>
    public const int MaxNoteLength = 300;

    /// <summary>Trims the note, folds line breaks into spaces and cuts it to <see cref="MaxNoteLength"/>; empty is null.</summary>
    public static string? CleanNote(string? note)
    {
        var text = string.Join(' ', (note ?? "").Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Trim();
        if (text.Length > MaxNoteLength)
        {
            text = text[..MaxNoteLength].TrimEnd();
        }

        return text.Length == 0 ? null : text;
    }
}

/// <summary>Who still owes a "Tolerated it?" answer (pure, no I/O).</summary>
public static class TriedOpen
{
    /// <summary>
    /// People of today's party who have not answered for this recipe yet, in the party's
    /// order: the end of the cooking mode asks only them.
    /// </summary>
    /// <param name="tried">Stored answers of the recipe; null when nobody answered.</param>
    /// <param name="people">Today's party.</param>
    public static IReadOnlyList<PersonProfile> For(IReadOnlyList<TriedEntry>? tried, IReadOnlyList<PersonProfile>? people) =>
        people is not { Count: > 0 }
            ? []
            : [.. people.Where(p => tried?.Any(t => string.Equals(t.PersonId, p.Id, StringComparison.Ordinal)) != true)];
}
