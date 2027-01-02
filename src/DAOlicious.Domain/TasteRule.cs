using System.Globalization;

namespace DAOlicious.Domain;

/// <summary>A person of the selection does not like an ingredient of the recipe.</summary>
/// <param name="Person">Name of the person.</param>
/// <param name="Dislike">The person's own word for it, as saved in the profile; empty for a hot line.</param>
/// <param name="Ingredient">Canonical name of the recipe line that matched.</param>
/// <param name="Hot">The line makes the dish hot and the person likes it mild (docs/features/kids.md point 4).</param>
public sealed record TasteNote(string Person, string Dislike, string Ingredient, bool Hot = false);

/// <summary>
/// Tastes (ADR 0006): compares the dislikes of the chosen people with the canonical ingredient
/// names stored at import. A second axis that never changes the <see cref="Verdict"/>; only string
/// comparisons, no knowledge base, deterministic.
/// </summary>
public static class TasteRule
{
    /// <summary>At most this many dislikes per person.</summary>
    public const int MaxDislikes = 20;

    /// <summary>Learned tastes a person can take back: far more than anybody taps, it only bounds the file.</summary>
    public const int MaxNotLearned = 500;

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
    /// <param name="dislikes">The words.</param>
    /// <param name="most">At most this many entries.</param>
    public static IReadOnlyList<string> Clean(IEnumerable<string>? dislikes, int most = MaxDislikes)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        List<string> result = [];
        foreach (var raw in dislikes ?? [])
        {
            var word = string.Join(' ', (raw ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            word = word.Length > MaxLength ? word[..MaxLength].TrimEnd() : word;
            // Two spellings of one food may both stay: each is the person's own word, with its own amount.
            var key = LowerCase(word);
            if (key.Length < MinLength || !seen.Add(key))
            {
                continue;
            }

            result.Add(word);
            if (result.Count == most)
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
    /// is, so "Oliven" does not match "olivenöl". The name may be the plural as well, because the
    /// ingest keeps it next to an adjective ("Tomate" → "getrocknete tomaten", "Apfel" →
    /// "säuerliche äpfel"). Spellings of one food meet, here and in the other matches
    /// ("Clementinen" → "klementine", <see cref="FoodSpelling"/>).
    /// </summary>
    public static bool Matches(string? dislike, string? canonicalName)
    {
        var name = Normalize(canonicalName);
        var forms = Forms(Normalize(dislike));
        if (name.Length == 0 || forms.Count == 0)
        {
            return false;
        }

        var (words, nameKey) = (Words(name), name);
        if (forms.Contains(name) || words.Any(forms.Contains))
        {
            return true;
        }

        // Runs for thousands of names per page, so the keys are only made anew for the rare accent.
        if (FoodSpelling.EndsInAccent(LowerCase(dislike)))
        {
            (var partKey, nameKey) = CompoundKeys(dislike, canonicalName);
            (forms, words) = (Forms(partKey), Words(nameKey));
        }

        return words.Any(word => forms.Any(form =>
                form.Length >= MinCompoundTail && word.EndsWith(form, StringComparison.Ordinal)))
            || MatchesPlural(forms, nameKey);
    }

    /// <summary>
    /// German plural endings, the empty one for "Äpfel". "er" is left out, it makes other words
    /// ("Rind", "rinder…").
    /// </summary>
    private static readonly string[] PluralEndings = ["en", "n", "e", "s", ""];

    /// <summary>
    /// Words that only look like another number of a food: peel is not beef, wild rocket no game, charcoal no
    /// cabbage, seafood no fruit, and nutmeg, squash, coconut and a cut of veal are no nuts.
    /// </summary>
    private static readonly (string Food, string[] Others)[] NoPlurals =
    [
        ("rind", ["rinde"]),
        ("wild", ["wilde"]),
        ("wein", ["schweine", "schweins"]),
        ("kohl", ["kohle"]),
        ("essig", ["fluessige"]),
        ("ghee", ["karraghee"]),
        ("frucht", ["meeresfrüchte", "hülsenfrüchte"]),
        ("frücht", ["eierfrucht"]),
        ("apfel", ["erdäpfel", "granatäpfel"]),
        ("äpfel", ["erdapfel", "granatapfel"]),
        ("nüss", ["muskatnuss", "butternuss", "kokosnuss", "tigernuss", "pfeffernuss", "kalbsnuss", "rindsnuss", "schweinsnuss"]),
    ];

    /// <summary>
    /// Whether a word of the name is a plural of one of the forms, or the other way round with an
    /// umlaut ("Äpfel", "apfel"). In front of a hyphen a plural only describes what follows
    /// ("tomaten-saft"). Compares in place: it runs for every name that did not match.
    /// </summary>
    private static bool MatchesPlural(List<string> forms, string name)
    {
        foreach (var part in name.Split([' ', '/'], StringSplitOptions.RemoveEmptyEntries))
        {
            var word = part.AsSpan((part.LastIndexOf('-', StringComparison.Ordinal) + 1)..);
            foreach (var ending in PluralEndings)
            {
                // Behind an "e" German adds "n" alone: "kamillentee" is no "kamillente" with an ending.
                if (word.Length - ending.Length < 3 || !word.EndsWith(ending, StringComparison.Ordinal)
                    || (ending is "e" && word.EndsWith("ee", StringComparison.Ordinal)))
                {
                    continue;
                }

                for (var i = 0; i < forms.Count; i++)
                {
                    // An umlaut may differ when just one side lost its plural ending, else "Käse" would be "kase".
                    var umlauts = i == 0 ? ending.Length > 0 || word.EndsWith("el", StringComparison.Ordinal) : ending.Length == 0;
                    if (EndsWithForm(word[..^ending.Length], forms[i], umlauts) && !IsNoPlural(word, forms[i]))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool IsNoPlural(ReadOnlySpan<char> word, string form)
    {
        foreach (var (food, others) in NoPlurals)
        {
            if (form != food)
            {
                continue;
            }

            foreach (var other in others)
            {
                if (word.TrimEnd('n').EndsWith(other, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Whether the word is the form, or a compound that ends with it when it is long enough.</summary>
    private static bool EndsWithForm(ReadOnlySpan<char> word, string form, bool umlauts)
    {
        if (word.Length < form.Length || (word.Length > form.Length && form.Length < MinCompoundTail))
        {
            return false;
        }

        var tail = word[^form.Length..];
        for (var i = 0; i < form.Length; i++)
        {
            if (tail[i] != form[i] && !(umlauts && WithoutUmlaut(tail[i]) == WithoutUmlaut(form[i])))
            {
                return false;
            }
        }

        return true;
    }

    private static char WithoutUmlaut(char letter) => letter switch { 'ä' => 'a', 'ö' => 'o', 'ü' => 'u', _ => letter };

    /// <summary>
    /// Endings that make a paste, spread, purée or concentrate of the food itself
    /// ("Sonnenblumenkernmus", "Mandelbutter", "Tomatenmark", the Swiss "Tomatenpüree",
    /// "Tomatenkonzentrat"). Compared with umlauts folded. Small on purpose: "öl" stays out
    /// (refined oils are often tolerated), and so do "saft", its concentrate and "pulver" (juices
    /// and powders can be processed far from the food).
    /// </summary>
    private static readonly string[] PasteEndings =
        ["mus", "butter", "mark", "puree", "pueree", "konzentrat", "doppelkonzentrat", "markkonzentrat"];

    /// <summary>"Nussbutter" is brown butter (beurre noisette), not a nut paste.</summary>
    private const string BrownButter = "nussbutter";

    /// <summary>
    /// <see cref="Matches"/> for what a person does not tolerate: also reaches a paste or butter
    /// made of that food, so "Sonnenblumenkerne" covers "Sonnenblumenkernmus", "Mandeln"
    /// "Mandelbutter", "Erdnüsse" "Erdnussbutter", "Pflaume" "Pflaumenmus" and "Tomate"
    /// "Tomatenmark", also written apart ("Tomaten-Mark"). Taste stays with
    /// <see cref="Matches"/>: disliking almonds says little about almond butter, not tolerating
    /// them says everything.
    /// </summary>
    public static bool MatchesFood(string? word, string? canonicalName)
    {
        if (Matches(word, canonicalName))
        {
            return true;
        }

        var (partKey, nameKey) = CompoundKeys(word, canonicalName);
        var stems = Forms(partKey)
            .Select(FoldUmlauts)
            .Where(form => form.Length >= MinCompoundTail)
            .SelectMany<string, string>(form => [form, form + "n"])
            .Distinct(StringComparer.Ordinal)
            .ToList();
        return stems.Count > 0 && WordsWithPastesJoined(FoldUmlauts(nameKey))
            .Any(name => stems.Any(stem => PasteEndings.Any(ending =>
                name.EndsWith(stem + ending, StringComparison.Ordinal) && name != BrownButter)));
    }

    /// <summary>
    /// The words of a name, a paste written apart as one: "tomaten-mark" gives "tomatenmark". A
    /// slash separates two foods, so nothing is joined across it.
    /// </summary>
    private static IEnumerable<string> WordsWithPastesJoined(string name)
    {
        foreach (var food in name.Split('/'))
        {
            var before = "";
            foreach (var word in food.Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries))
            {
                yield return PasteEndings.Contains(word) ? before + word : word;
                before = word;
            }
        }
    }

    /// <summary>"Erdnüsse" and "erdnussmus" compare as "erdnusse" and "erdnussmus".</summary>
    private static string FoldUmlauts(string text) =>
        text.Replace('ä', 'a').Replace('ö', 'o').Replace('ü', 'u');

    /// <summary>
    /// Strict match for lifting a load (own tolerance): the whole canonical name is the word or
    /// its singular. No single words of the name, no compound tails: tolerating "Käse" does not
    /// lift "Hartkäse", tolerating "Tomate" does not lift "getrocknete Tomate".
    /// </summary>
    public static bool MatchesWhole(string? word, string? canonicalName)
    {
        var name = Normalize(canonicalName);
        return name.Length > 0 && Forms(Normalize(word)).Contains(name);
    }

    /// <summary>
    /// Strict match against an ingredient name translated at import ("olives", "aceitunas"): the
    /// whole name and the dislike are the same word once both are in the singular. Single words
    /// of a translated name do not count, because the head of a phrase sits at the end in English
    /// and at the start in Spanish ("olive oil", "aceite de oliva" are not olives). The spellings
    /// are German, so the word as written counts too: folding hides the plural of "cocos".
    /// </summary>
    public static bool MatchesTranslated(string? dislike, string? translatedName)
    {
        return Meet(Normalize(dislike), Normalize(translatedName)) || Meet(LowerCase(dislike), LowerCase(translatedName));

        static bool Meet(string word, string name)
        {
            var forms = Forms(word, otherLanguages: true);
            return forms.Count > 0 && Forms(name, otherLanguages: true).Any(forms.Contains);
        }
    }

    /// <summary>
    /// One note per person and dislike that occurs in the recipe, in the order of the people
    /// and their dislikes; the first matching recipe line is named. Canonical (German) names
    /// are matched broadly (<see cref="Matches"/>), names translated at import strictly
    /// (<see cref="MatchesTranslated"/>), so a dislike typed in English or Spanish is found too.
    /// </summary>
    public static IReadOnlyList<TasteNote> Find(
        IEnumerable<PersonProfile> people,
        IEnumerable<string?> canonicalNames,
        IEnumerable<string?>? translatedNames = null)
    {
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(canonicalNames);
        var names = NonEmpty(canonicalNames);
        var translated = NonEmpty(translatedNames ?? []);
        List<TasteNote> notes = [];
        foreach (var person in people)
        {
            foreach (var dislike in person.Dislikes ?? [])
            {
                var hit = names.FirstOrDefault(n => Matches(dislike, n))
                    ?? translated.FirstOrDefault(n => MatchesTranslated(dislike, n));
                if (hit is not null)
                {
                    notes.Add(new TasteNote(person.Name, dislike, hit));
                }
            }
        }

        return notes;
    }

    /// <summary>
    /// One note per person who likes it mild (<see cref="PersonProfile.LikesMild"/>) and per line the
    /// ingest stamped hot, in the order of the people and the lines. Only reads the stamps.
    /// </summary>
    public static IReadOnlyList<TasteNote> FindHot(IEnumerable<PersonProfile> people, IEnumerable<string?> hotNames)
    {
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(hotNames);
        var names = NonEmpty(hotNames).Distinct(StringComparer.Ordinal).ToList();
        return [.. people.Where(p => p.LikesMild()).SelectMany(p => names.Select(n => new TasteNote(p.Name, "", n, Hot: true)))];
    }

    private static List<string> NonEmpty(IEnumerable<string?> names) =>
        [.. names.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n?.Trim() ?? "")];

#pragma warning disable CA1308 // comparison key only, never shown
    private static string LowerCase(string? text) => (text ?? "").Trim().ToLower(CultureInfo.InvariantCulture);
#pragma warning restore CA1308

    /// <summary>The comparison key of a word or name: lower case, spellings folded.</summary>
    public static string Normalize(string? text) => FoodSpelling.Fold(LowerCase(text));

    /// <summary>
    /// The comparison keys for finding a word as a part of a longer one. A word that ends in an
    /// accent keeps its accents on both sides: "Maté" is no part of "tomate", "Rosé" none of "saccharose".
    /// </summary>
    public static (string Word, string Name) CompoundKeys(string? word, string? name) =>
        FoodSpelling.EndsInAccent(LowerCase(word)) ? (LowerCase(word), LowerCase(name)) : (Normalize(word), Normalize(name));

    /// <summary>
    /// Whether two words are the same word in any spelling ("Clementine", "klementine"). Plurals
    /// and longer names are other words.
    /// </summary>
    public static bool SameWord(string? one, string? other) => Normalize(one) == Normalize(other);

    private static string[] Words(string name) => name.Split([' ', '-', '/'], StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// The word and its likely singulars (German plural endings), each long enough. With
    /// <paramref name="otherLanguages"/> also English and Spanish ones, which stay out of the
    /// German matching (and of <see cref="MatchesWhole"/>, which lifts a load).
    /// </summary>
    private static List<string> Forms(string word, bool otherLanguages = false)
    {
        if (word.Length < MinLength)
        {
            return [];
        }

        List<string> forms = [word];
        // German "en", "n", "e", "s"; English and Spanish also "es" ("tomatoes", "limones").
        foreach (var ending in otherLanguages ? (string[])["en", "es", "n", "e", "s"] : ["en", "n", "e", "s"])
        {
            if (word.EndsWith(ending, StringComparison.Ordinal) && word.Length - ending.Length >= 3)
            {
                forms.Add(word[..^ending.Length]);
            }
        }

        // English "ies" ("berries" → "berry").
        if (otherLanguages && word.EndsWith("ies", StringComparison.Ordinal) && word.Length >= 6)
        {
            forms.Add(word[..^3] + "y");
        }

        return forms;
    }
}
