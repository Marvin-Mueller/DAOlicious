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
/// <param name="First">Day of the person's first answer when this one replaced it; null when it is <paramref name="On"/>.</param>
/// <param name="At">
/// The moment of an "all good" right after cooking (docs/features/after-cooking.md): too early to know
/// whether complaints follow. Null for an answer to "Tolerated it?" itself.
/// </param>
/// <param name="Withdrawn">Complaints followed an "all good", so the question is open again; the note stays.</param>
public sealed record TriedEntry(string PersonId, bool Tolerated, DateOnly On, string? Note = null, DateOnly? First = null, DateTimeOffset? At = null, bool Withdrawn = false)
{
    /// <summary>
    /// "All good" right after cooking, and nothing since: no proof that the person tolerated it, so
    /// only the recipe page shows it, in its own words.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Early => Tolerated && At is not null;

    /// <summary>"Not tolerated", or an "all good" that complaints took back: no dish to suggest to this person.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Doubtful => !Tolerated || Withdrawn;

    /// <summary>Whether complaints at <paramref name="complaintsAt"/> put an "all good" of <paramref name="at"/> in doubt.</summary>
    public static bool Doubts(DateTimeOffset at, DateTimeOffset complaintsAt) =>
        complaintsAt >= at && complaintsAt <= at + DAOlicious.Domain.DiaryPatterns.Window;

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

/// <summary>The words for a stored answer.</summary>
public static class RecipeTriedText
{
    /// <summary>Text key: an "all good" right after cooking is no "tolerated" yet.</summary>
    public static string State(TriedEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry switch
        {
            { Tolerated: false } => "Recipe.Tried.No.State",
            { At: null } => "Recipe.Tried.Yes.State",
            _ => "Cook.Finish.Good",
        };
    }
}

/// <summary>Who still owes a "Tolerated it?" answer or stars (pure, no I/O).</summary>
public static class TriedOpen
{
    /// <summary>
    /// People of today's party who have not answered "Tolerated it?" or given stars for this
    /// recipe yet, in the party's order: the end of the cooking mode asks only them.
    /// </summary>
    /// <param name="tried">Stored answers of the recipe; null when nobody answered.</param>
    /// <param name="people">Today's party.</param>
    /// <param name="ratings">Stored stars of the recipe (docs/features/rating.md); null when nobody rated.</param>
    public static IReadOnlyList<PersonProfile> For(IReadOnlyList<TriedEntry>? tried, IReadOnlyList<PersonProfile>? people, IReadOnlyList<RatingEntry>? ratings) =>
        people is not { Count: > 0 }
            ? []
            : [.. people.Where(p => tried?.Any(t => string.Equals(t.PersonId, p.Id, StringComparison.Ordinal)) != true
                || ratings?.Any(r => string.Equals(r.PersonId, p.Id, StringComparison.Ordinal)) != true)];
}

/// <summary>Likely causes per person who did not tolerate a recipe (pure, no I/O).</summary>
public static class TriedSuspects
{
    /// <summary>
    /// For each person whose latest answer is "not tolerated" and for whom the recipe is green or
    /// yellow: the flagged ingredients with a load that are not on their "does not tolerate" list
    /// yet (<see cref="ToleranceSuspects"/>). People without suspects are left out.
    /// </summary>
    /// <param name="stored">The recipe as stored (all flags, not evaluated for a party).</param>
    /// <param name="tried">Stored answers; null when nobody answered.</param>
    /// <param name="people">Everyone known.</param>
    public static IReadOnlyDictionary<string, IReadOnlyList<ToleranceSuspect>> For(
        DAOlicious.Data.RecipeDetail stored, IReadOnlyList<TriedEntry>? tried, IReadOnlyList<PersonProfile> people)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(people);
        var result = new Dictionary<string, IReadOnlyList<ToleranceSuspect>>(StringComparer.Ordinal);
        if (tried is not { Count: > 0 })
        {
            return result;
        }

        var flags = stored.Flags.Select(DAOlicious.Data.RecipeEvaluation.ToDomain).ToList();
        foreach (var person in people)
        {
            if (tried.FirstOrDefault(t => string.Equals(t.PersonId, person.Id, StringComparison.Ordinal)) is not { Tolerated: false })
            {
                continue;
            }

            var verdict = DAOlicious.Data.RecipeEvaluation.EvaluatedFor(stored, [person.Settings]).Verdict;
            var suspects = ToleranceSuspects.For(flags, person.Settings, verdict);
            if (suspects.Count > 0)
            {
                result[person.Id] = suspects;
            }
        }

        return result;
    }
}

/// <summary>Who sent a recipe and how it went for them, shown on the recipe page.</summary>
/// <param name="Household">Id of the sending household (household one is <c>home</c>).</param>
/// <param name="On">Day it was sent.</param>
/// <param name="Tolerated">How many of the sender's people tolerated it after cooking.</param>
/// <param name="Tried">How many of the sender's people answered "Tolerated it?".</param>
public sealed record RecipeSharedFrom(string Household, DateOnly On, int Tolerated, int Tried);
