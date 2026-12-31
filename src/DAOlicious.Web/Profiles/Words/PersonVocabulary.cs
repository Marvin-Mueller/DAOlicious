using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Web.Profiles.Words;

/// <summary>A word of the vocabulary that names a setting.</summary>
/// <param name="Keys">The settings it means.</param>
/// <param name="AsAllergy">The settings it means next to "allergy" or "intolerance"; null = the same.</param>
/// <param name="Clear">Whether it leaves no doubt without such a word.</param>
/// <param name="ClearAsAllergy">Whether it leaves no doubt next to one.</param>
/// <param name="Food">For a plain food: its German name, which is what recipes are matched with; null = no food.</param>
internal sealed record PersonTerm(
    IReadOnlyList<string> Keys, IReadOnlyList<string>? AsAllergy = null, bool Clear = true, bool ClearAsAllergy = true, string? Food = null);

/// <summary>A word of a text.</summary>
/// <param name="Start">Where it starts.</param>
/// <param name="Length">How long it is there.</param>
/// <param name="Key">The word as compared.</param>
internal readonly record struct Token(int Start, int Length, string Key)
{
    /// <summary>Where it ends.</summary>
    public int End => Start + Length;
}

/// <summary>What an ordinary word does in a sentence about what someone eats.</summary>
internal enum Talk
{
    /// <summary>Changes nothing ("my son", "and", "severe").</summary>
    Filler = 0,

    /// <summary>A plain verb ("has", "is").</summary>
    Verb = 1,

    /// <summary>Says no ("not", "without").</summary>
    Negative = 2,

    /// <summary>"tolerates".</summary>
    Tolerate = 3,

    /// <summary>Speaks for a food unless the sentence says no ("eats").</summary>
    Positive = 4,

    /// <summary>About taste ("likes").</summary>
    Dislike = 5,

    /// <summary>"allergy", "intolerance".</summary>
    Allergy = 6,

    /// <summary>"traces".</summary>
    Traces = 7,

    /// <summary>"May", "can", "well": goes with "eats", but proves nothing alone ("may have an allergy").</summary>
    Modal = 8,

    /// <summary>A verb that says no by itself ("avoids").</summary>
    Avoid = 9,

    /// <summary>A verb of being ill ("reacts to"): never speaks for a food.</summary>
    Reacts = 10,

    /// <summary>How bad it is ("severe", "anaphylaxis"): never speaks for a food.</summary>
    Severe = 11,

    /// <summary>Takes something away from what is said ("hardly", "only", "nobody"): how much is for the person to say.</summary>
    Limit = 12,
}

/// <summary>What a word says about whether the one in front of it is a person's name.</summary>
internal enum NameHint
{
    /// <summary>A verb only a person goes with ("eats", "reacts").</summary>
    Acts = 0,

    /// <summary>A verb that needs another one ("can", "doesn't").</summary>
    May = 1,

    /// <summary>"Has": an illness, but a food "has" something, too.</summary>
    Has = 2,

    /// <summary>"Is": a food "is" something, too.</summary>
    Is = 3,

    /// <summary>Someone a name can follow ("my son Luca").</summary>
    Person = 4,

    /// <summary>Whoever eats: next to such a word the one in front is the food ("Hafer verträgt sie nicht").</summary>
    Subject = 5,

    /// <summary>Said of a food only ("forbidden", "tastes").</summary>
    OfFood = 6,

    /// <summary>What stands behind it is eaten or reacted to ("reacts to", "eats no").</summary>
    Object = 7,

    /// <summary>What stands behind it does nothing itself ("auf", "with").</summary>
    NotSubject = 8,

    /// <summary>"Because of", "with": the illness behind it is a reason, not what someone is.</summary>
    Cause = 9,
}

/// <summary>
/// The words the app understands about a person without asking anyone, from <c>person-words.json</c>:
/// German, English and Spanish together, because an allergy card comes in any language. Words are
/// compared without case, accents and umlauts.
/// </summary>
internal sealed partial class PersonVocabulary
{
    /// <summary>Longest entry in words ("cow's milk protein").</summary>
    public const int MaxWords = 4;

    private static readonly Lazy<Dto> Source = new(Read);
    private static readonly string[] LinkingEnds = ["s", "n", "en", "es"];
    private static readonly string[] CutEnds = ["e", "en", "n"];

    private readonly Dictionary<string, PersonTerm> _terms = [with(StringComparer.Ordinal)];
    private readonly Dictionary<string, Talk> _talk = [with(StringComparer.Ordinal)];
    private readonly Dictionary<string, (HashSet<string> Behind, HashSet<string> Before)> _verbs;
    private readonly HashSet<string> _joins;
    private readonly HashSet<string> _contrasts;
    private readonly HashSet<string> _affirms;
    private readonly HashSet<string> _excepts;
    private readonly HashSet<string> _rates;
    private readonly HashSet<string> _reasons;
    private readonly HashSet<string> _leans;
    private readonly HashSet<string> _denies;
    private readonly HashSet<string> _illnesses;
    private readonly Dictionary<string, HashSet<string>> _nameHints;
    private readonly Dictionary<string, string> _german;
    private readonly string[] _allergyEnds;
    private readonly string[] _freeEnds;

    /// <summary>The vocabulary of all three languages.</summary>
    public PersonVocabulary()
    {
        var dto = Source.Value;
        foreach (var word in dto.Choices.SelectMany(c => c.Value.Select(w => (Word: Key(w), Setting: c.Key))).GroupBy(w => w.Word, StringComparer.Ordinal))
        {
            _terms[word.Key] = new PersonTerm([.. word.Select(w => w.Setting).Distinct(StringComparer.Ordinal)]);
        }

        foreach (var entry in dto.Ambiguous.Values)
        {
            foreach (var word in entry.Words)
            {
                _terms[Key(word)] = new PersonTerm(entry.Otherwise, entry.Allergy, Clear: false, entry.ClearAsAllergy);
            }
        }

        foreach (var food in dto.Foods)
        {
            food.De.ForEach(w => _terms.TryAdd(Key(w), new PersonTerm([], Food: w)));
            food.Other.ForEach(w => _terms.TryAdd(Key(w), new PersonTerm([], Food: food.De[0])));
        }

        AddTalk(dto.Talk["negative"], Talk.Negative);
        AddTalk(dto.Talk["tolerate"], Talk.Tolerate);
        AddTalk(dto.Talk["dislike"], Talk.Dislike);
        AddTalk(dto.Talk["allergy"], Talk.Allergy);
        AddTalk(dto.Talk["traces"], Talk.Traces);
        AddTalk(dto.Talk["positive"], Talk.Positive);
        AddTalk(dto.Talk["modal"], Talk.Modal);
        AddTalk(dto.Talk["avoid"], Talk.Avoid);
        AddTalk(dto.Talk["reacts"], Talk.Reacts);
        AddTalk(dto.Talk["severe"], Talk.Severe);
        AddTalk(dto.Talk["limit"], Talk.Limit);
        AddTalk(dto.Talk["verb"], Talk.Verb);
        AddTalk(dto.Talk["filler"], Talk.Filler);
        AddTalk(dto.Talk["pronoun"], Talk.Filler);
        _verbs = dto.Verbs.ToDictionary(v => Key(v.Key), v => (v.Value.Behind.Select(Key).ToHashSet(StringComparer.Ordinal), v.Value.Before.Select(Key).ToHashSet(StringComparer.Ordinal)), StringComparer.Ordinal);
        foreach (var verb in _verbs.Keys)
        {
            _talk[AsVerb(verb)] = Talk.Verb;
        }

        _joins = [.. dto.Talk["joins"].Select(Key)];
        _contrasts = [.. dto.Talk["contrasts"].Select(Key)];
        _affirms = [.. dto.Talk["affirms"].Select(Key)];
        _excepts = [.. dto.Talk["excepts"].Select(Key)];
        _rates = [.. dto.Talk["rates"].Select(Key)];
        _reasons = [.. dto.Talk["reasons"].Select(Key)];
        _leans = [.. dto.Talk["leans"].Select(Key)];
        _denies = [.. dto.Talk["denies"].Select(Key)];
        _illnesses = [.. dto.Talk["illness"].Select(Key)];
        _nameHints = dto.Name.ToDictionary(n => n.Key, n => n.Value.Select(Key).ToHashSet(StringComparer.Ordinal), StringComparer.OrdinalIgnoreCase);
        _german = dto.German.SelectMany(g => g.Other.Select(o => (Word: Key(o), g.De))).ToDictionary(g => g.Word, g => g.De, StringComparer.Ordinal);
        _allergyEnds = [.. dto.Endings["allergy"].Select(Key).OrderByDescending(e => e.Length)];
        _freeEnds = [.. dto.Endings["free"].Select(Key).OrderByDescending(e => e.Length)];
    }

    /// <summary>Every setting the vocabulary has words for.</summary>
    public static IEnumerable<string> Settings => Source.Value.Choices.Keys;

    /// <summary>
    /// A single food with its other names ("Karotte", "Möhre", "Rüebli"): recipes use any of them, and next to
    /// a word in another language the app chose the first one itself. Names the ones before already reach are left out.
    /// </summary>
    public static IReadOnlyList<string> Names(string food)
    {
        List<string> names = [food];
        var entry = Source.Value.Foods.Find(f => f.De.Exists(n => Key(n) == Key(food)));
        foreach (var name in entry?.De ?? [])
        {
            if (!names.Exists(n => TasteRule.Matches(n, name)))
            {
                names.Add(name);
            }
        }

        return names;
    }

    /// <summary>
    /// Whether two words name one food: they share a name in singular or plural. Both ways, because
    /// "Nuss" also reaches "Haselnuss", which is not the same.
    /// </summary>
    public static bool IsSameFood(string food, string other)
    {
        var names = Names(other);
        return Names(food).Any(n => names.Any(o => TasteRule.Matches(n, o) && TasteRule.Matches(o, n)));
    }

    /// <summary>What <paramref name="key"/> names, or null.</summary>
    public PersonTerm? Term(string key) => _terms.GetValueOrDefault(key);

    /// <summary>What <paramref name="key"/> does in a sentence, or null for an unknown word.</summary>
    public Talk? TalkOf(string key) => _talk.TryGetValue(key, out var talk) ? talk : null;

    /// <summary>Whether the word can start a new statement ("and", "but").</summary>
    public bool Joins(string key) => _joins.Contains(key);

    /// <summary>Whether a joining word sets the two sides against each other ("but").</summary>
    public bool Contrasts(string key) => _contrasts.Contains(key);

    /// <summary>Whether the word behind a food says yes to it after a "no" ("milk not, Fisch schon", "pescado sí").</summary>
    public bool Affirms(string key) => _affirms.Contains(key);

    /// <summary>Whether the word in front of a food can take it out of an allergy ("allergic to nuts, not to almonds").</summary>
    public bool Excepts(string key) => _excepts.Contains(key);

    /// <summary>Whether a word that says no only says how ("reacts badly"), so it takes no reaction back.</summary>
    public bool Rates(string key) => _rates.Contains(key);

    /// <summary>Whether the word gives a reason ("not because of a reaction"): a "not" in front of it is about something else.</summary>
    public bool Reasons(string key) => _reasons.Contains(key);

    /// <summary>
    /// Whether the word may hang on another verb ("eat" on "can", "gut" on "verträgt"), or is a verb in one
    /// language and something else in another ("es"): it never proves that a part has a verb of its own.
    /// </summary>
    public bool Leans(string key) => _leans.Contains(key);

    /// <summary>Whether a "not" stands in front of its verb ("doesn't eat", "no come"), so a name can stand in front of it.</summary>
    public bool Denies(string key) => _denies.Contains(key);

    /// <summary>Whether the word is a hint of this kind about the one in front of it.</summary>
    public bool Hints(NameHint hint, string key) => _nameHints[hint.ToString()].Contains(key);

    /// <summary>Whether the word names an illness ("coeliac"), so whoever has it says so with any verb.</summary>
    public bool IsIllness(string key) => _illnesses.Contains(key);

    /// <summary>The German name of a food written in another language, which is what recipes are matched with; else null.</summary>
    public string? German(string key) => _german.GetValueOrDefault(key);

    /// <summary>The names a word like "Nussallergie" may be about, or none when it does not end like that.</summary>
    public IReadOnlyList<string> AllergyStems(string key) => Stems(key, _allergyEnds);

    /// <summary>The names a word like "glutenfrei" may be about, or none when it does not end like that.</summary>
    public IReadOnlyList<string> FreeStems(string key) => Stems(key, _freeEnds);

    private static IReadOnlyList<string> Stems(string key, string[] ends)
    {
        if (Array.Find(ends, e => key.Length > e.Length + 1 && key.EndsWith(e, StringComparison.Ordinal)) is not { } end)
        {
            return [];
        }

        var stem = key[..^end.Length];
        return
        [
            stem,
            .. LinkingEnds.Where(l => stem.Length > l.Length + 1 && stem.EndsWith(l, StringComparison.Ordinal)).Select(l => stem[..^l.Length]),
            .. CutEnds.Select(c => stem + c),
        ];
    }

    /// <summary>The words of a text with their places, each food that is a verb where it stands ("soy vegetariano") told apart.</summary>
    public List<Token> Tokens(string text)
    {
        var tokens = WordRegex().Matches(text).Select(m => new Token(m.Index, m.Length, Fold(m.Value))).ToList();
        for (var i = 0; i < tokens.Count; i++)
        {
            if (_verbs.TryGetValue(tokens[i].Key, out var verb) && StartsClause(text, tokens, i, verb.Behind) && LeadsTo(text, tokens, i, verb.Before))
            {
                tokens[i] = tokens[i] with { Key = AsVerb(tokens[i].Key) };
            }
        }

        return tokens;
    }

    /// <summary>A key no typed word can have.</summary>
    private static string AsVerb(string key) => key + " (verb)";

    private bool StartsClause(string text, List<Token> tokens, int i, HashSet<string> behind)
    {
        while (i > 0 && IsSpace(text, tokens, i) && !Joins(tokens[i - 1].Key))
        {
            i--;
            if (!behind.Contains(tokens[i].Key))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether one of <paramref name="before"/> follows, with nothing but "very" or "a" in between: any other word leaves it a food.</summary>
    private bool LeadsTo(string text, List<Token> tokens, int i, HashSet<string> before)
    {
        for (var k = i + 1; k < tokens.Count && IsSpace(text, tokens, k); k++)
        {
            var key = tokens[k].Key;
            if (before.Contains(key))
            {
                return true;
            }

            if (Joins(key) || TalkOf(key) is not (Talk.Filler or Talk.Severe))
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>Whether only space stands between a word and the one before it.</summary>
    private static bool IsSpace(string text, List<Token> tokens, int k) => string.IsNullOrWhiteSpace(text[tokens[k - 1].End..tokens[k].Start]);

    private void AddTalk(IEnumerable<string> words, Talk talk)
    {
        foreach (var word in words)
        {
            _ = _talk.TryAdd(Key(word), talk);
        }
    }

    /// <summary>The words of a text as they are compared, joined by one space.</summary>
    public static string Key(string text) => string.Join(' ', WordRegex().Matches(text).Select(m => Fold(m.Value)));

    /// <summary>One word without case, accents and umlauts, however they were typed ("Nüsse", "Nuesse").</summary>
    public static string Fold(string word)
    {
        var plain = new StringBuilder(word.Length);
        foreach (var c in word.Normalize(NormalizationForm.FormD))
        {
            _ = CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark
                ? plain
                : c switch
                {
                    '\u00DF' => plain.Append("ss"),
                    '\u2019' => plain.Append('\''),
                    _ => plain.Append(char.ToLowerInvariant(c)),
                };
        }

        return plain.ToString()
            .Replace("ae", "a", StringComparison.Ordinal)
            .Replace("oe", "o", StringComparison.Ordinal)
            .Replace("ue", "u", StringComparison.Ordinal);
    }

    /// <summary>A word or number; an apostrophe inside belongs to it.</summary>
    [GeneratedRegex(@"[\p{L}\p{M}\p{Nd}]+(?:['\u2019][\p{L}\p{M}]+)*", RegexOptions.CultureInvariant)]
    public static partial Regex WordRegex();

    private static Dto Read()
    {
        using var stream = typeof(PersonVocabulary).Assembly.GetManifestResourceStream("DAOlicious.Web.Profiles.person-words.json")
            ?? throw new InvalidOperationException("person-words.json is not embedded.");
        return JsonSerializer.Deserialize<Dto>(stream, JsonSerializerOptions.Web)
            ?? throw new InvalidOperationException("person-words.json could not be read.");
    }

    private sealed record Dto(
        Dictionary<string, List<string>> Choices,
        Dictionary<string, VerbDto> Verbs,
        Dictionary<string, AmbiguousDto> Ambiguous,
        List<GermanDto> German,
        List<FoodDto> Foods,
        Dictionary<string, List<string>> Talk,
        Dictionary<string, List<string>> Name,
        Dictionary<string, List<string>> Endings);

    /// <summary>A food that is a verb, too: only right after <paramref name="Behind"/> or at the start of a clause, and only with <paramref name="Before"/> following.</summary>
    private sealed record VerbDto(List<string> Behind, List<string> Before);

    private sealed record AmbiguousDto(List<string> Words, List<string> Allergy, List<string> Otherwise, bool ClearAsAllergy);

    private sealed record GermanDto(string De, List<string> Other);

    private sealed record FoodDto(List<string> De, List<string> Other);
}
