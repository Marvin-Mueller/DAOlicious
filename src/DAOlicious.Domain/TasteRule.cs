using System.Globalization;

namespace DAOlicious.Domain;

/// <summary>A person of the selection does not like an ingredient of the recipe.</summary>
/// <param name="Person">Name of the person.</param>
/// <param name="Dislike">The person's own word for it, as saved in the profile.</param>
/// <param name="Ingredient">Canonical name of the recipe line that matched.</param>
public sealed record TasteNote(string Person, string Dislike, string Ingredient);

/// <summary>
/// Tastes (ADR 0006): compares the dislikes of the chosen people with the canonical ingredient
/// names stored at import. A second axis that never changes the <see cref="Verdict"/>; only string
/// comparisons, no knowledge base, deterministic.
/// </summary>
public static class TasteRule
{
    /// <summary>At most this many dislikes per person.</summary>
    public const int MaxDislikes = 20;

    /// <summary>At most this many characters per dislike.</summary>
    public const int MaxLength = 40;

    /// <summary>Shortest dislike that is kept ("Ei").</summary>
    private const int MinLength = 2;

    /// <summary>
    /// A form this long may also be the end of a compound ("Garnelen" in "Riesengarnelen"); shorter
    /// ones only match whole words, so "Eis" does not match "Reis".
    /// </summary>
    private const int MinCompoundTail = 4;

    /// <summary>
    /// Cleans what a person typed: split at commas and new lines, trimmed, without duplicates
    /// (case-insensitive), each at most <see cref="MaxLength"/> characters, at most
    /// <see cref="MaxDislikes"/> entries, in the order typed.
    /// </summary>
    public static IReadOnlyList<string> Clean(string? typed) =>
        Clean((typed ?? "").Split([',', ';', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries));

    /// <inheritdoc cref="Clean(string?)"/>
    public static IReadOnlyList<string> Clean(IEnumerable<string>? dislikes)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        List<string> result = [];
        foreach (var raw in dislikes ?? [])
        {
            var word = string.Join(' ', (raw ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            word = word.Length > MaxLength ? word[..MaxLength].TrimEnd() : word;
            if (Normalize(word).Length < MinLength || !seen.Add(Normalize(word)))
            {
                continue;
            }

            result.Add(word);
            if (result.Count == MaxDislikes)
            {
                break;
            }
        }

        return result;
    }

    /// <summary>
    /// Whether a dislike matches a canonical ingredient name: the whole name or one of its words is
    /// the dislike or its singular ("Oliven" → "olive", "Bohnen" → "bohne"), or ends with it as the
    /// head of a German compound ("Garnelen" → "riesengarnele"). The head decides what a compound
    /// is, so "Oliven" does not match "olivenöl".
    /// </summary>
    public static bool Matches(string dislike, string? canonicalName)
    {
        var name = Normalize(canonicalName);
        var forms = Forms(Normalize(dislike));
        if (name.Length == 0 || forms.Count == 0)
        {
            return false;
        }

        var words = name.Split([' ', '-', '/'], StringSplitOptions.RemoveEmptyEntries);
        return forms.Contains(name) || words.Any(word => forms.Any(form =>
            word == form || (form.Length >= MinCompoundTail && word.EndsWith(form, StringComparison.Ordinal))));
    }

    /// <summary>
    /// Strict match for lifting a load (own tolerance): the whole canonical name is the word or
    /// its singular. No single words of the name, no compound tails: tolerating "Käse" does not
    /// lift "Hartkäse", tolerating "Tomate" does not lift "getrocknete Tomate".
    /// </summary>
    public static bool MatchesWhole(string word, string? canonicalName)
    {
        var name = Normalize(canonicalName);
        return name.Length > 0 && Forms(Normalize(word)).Contains(name);
    }

    /// <summary>
    /// One note per person and dislike that occurs in the recipe, in the order of the people
    /// and their dislikes; the first matching recipe line is named.
    /// </summary>
    public static IReadOnlyList<TasteNote> Find(IEnumerable<PersonProfile> people, IEnumerable<string?> canonicalNames)
    {
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(canonicalNames);
        var names = canonicalNames.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n?.Trim() ?? "").ToList();
        List<TasteNote> notes = [];
        foreach (var person in people)
        {
            foreach (var dislike in person.Dislikes ?? [])
            {
                if (names.FirstOrDefault(n => Matches(dislike, n)) is { } hit)
                {
                    notes.Add(new TasteNote(person.Name, dislike, hit));
                }
            }
        }

        return notes;
    }

#pragma warning disable CA1308 // comparison key only, never shown
    private static string Normalize(string? text) => (text ?? "").Trim().ToLower(CultureInfo.InvariantCulture);
#pragma warning restore CA1308

    /// <summary>The word and its likely singulars (German plural endings), each long enough.</summary>
    private static List<string> Forms(string word)
    {
        if (word.Length < MinLength)
        {
            return [];
        }

        List<string> forms = [word];
        foreach (var ending in (string[])["en", "n", "e", "s"])
        {
            if (word.EndsWith(ending, StringComparison.Ordinal) && word.Length - ending.Length >= 3)
            {
                forms.Add(word[..^ending.Length]);
            }
        }

        return forms;
    }
}
