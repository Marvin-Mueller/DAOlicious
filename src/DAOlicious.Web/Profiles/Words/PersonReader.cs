using System.Text.RegularExpressions;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Profiles.Words;

/// <summary>One statement of a text and what it names.</summary>
/// <param name="Text">The statement as written, without the person's name.</param>
/// <param name="Clear">Whether every word of it is understood and they fit together.</param>
/// <param name="Proposals">What it names.</param>
/// <param name="Name">The first name it starts with, if any.</param>
internal sealed record PersonStatement(string Text, bool Clear, IReadOnlyList<PersonProposal> Proposals, string? Name = null);

/// <summary>
/// Reads what someone wrote about a person, on this server alone (docs/features/person-in-own-words.md).
/// It only trusts a statement whose every word it knows: "only cooked", "a little is fine" or a
/// misspelt allergy leave it unclear, so nothing is overheard. An unclear statement still
/// proposes the settings it names, to be looked at. Pure: words in, proposals out.
/// </summary>
internal sealed partial class PersonReader
{
    /// <summary>A name the app knows for an ingredient of up to this many words.</summary>
    private const int MaxFoodWords = 3;

    private readonly PersonVocabulary _words;
    private readonly Dictionary<string, string> _foods;
    private readonly List<(string[] Words, bool WithAllergy, TraitLead Lead)> _leads;

    /// <summary>A reader for texts in the language of the app.</summary>
    /// <param name="texts">The app's texts: the language, and the words that lead to a cross-reaction.</param>
    /// <param name="ingredients">Ingredient names the household's recipes use.</param>
    public PersonReader(Texts texts, IEnumerable<string> ingredients)
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(ingredients);
        _words = new PersonVocabulary(texts.Language.BaseLanguage);
        _foods = ingredients.GroupBy(PersonVocabulary.Key, StringComparer.Ordinal).Where(g => g.Key.Length > 1)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        _leads =
        [
            .. from lead in TraitLeads.All
               from entry in texts.Text(lead.Words).Split(',')
               let all = PersonVocabulary.Key(entry).Split(' ')
               let words = Array.FindAll(all, w => _words.TalkOf(w) != Talk.Allergy)
               where words.Length > 0
               select (words, words.Length < all.Length, lead),
        ];
    }

    /// <summary>The proposals of a text and the statements that stayed unclear.</summary>
    public PersonReading Read(string text)
    {
        var statements = Statements(text);
        return new PersonReading(
            PersonReading.Once(statements.SelectMany(s => s.Proposals)),
            [.. statements.Where(s => !s.Clear).Select(s => s.Text)]);
    }

    /// <summary>The statements of a text, in order.</summary>
    public IReadOnlyList<PersonStatement> Statements(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return [.. SentenceRegex().Matches(text).SelectMany(m => Split(m.Value)).Select(Understand)];
    }

    [GeneratedRegex(@"[^.;!?\n\r\u2022]+", RegexOptions.CultureInvariant)]
    private static partial Regex SentenceRegex();

    /// <summary>
    /// "Has a lactose intolerance, does not eat nuts and is vegetarian" as three statements: a part
    /// after a comma or "and" stands alone when it says something of its own, else it goes on
    /// with the one before ("no nuts, milk and eggs").
    /// </summary>
    private IEnumerable<string> Split(string sentence)
    {
        var cuts = new List<int> { 0 };
        var hasCue = false;
        var from = 0;
        foreach (var at in Seams(sentence).Append(sentence.Length))
        {
            var cue = SaysSomething(sentence[from..at]);
            if (from > 0 && cue && hasCue)
            {
                cuts.Add(from);
            }

            hasCue = hasCue || cue;
            from = at;
        }

        cuts.Add(sentence.Length);
        return cuts.Zip(cuts.Skip(1), (a, b) => sentence[a..b].Trim(' ', ',', '-', ':')).Where(s => PersonVocabulary.WordRegex().IsMatch(s));
    }

    /// <summary>Where a new statement could start: behind a comma, or at a word like "and".</summary>
    private IEnumerable<int> Seams(string sentence) =>
        sentence.Index().Where(c => c.Item == ',').Select(c => c.Index + 1)
            .Concat(PersonVocabulary.WordRegex().Matches(sentence).Where(m => m.Index > 0 && _words.Joins(PersonVocabulary.Fold(m.Value))).Select(m => m.Index))
            .Order();

    private bool SaysSomething(string part) => PersonVocabulary.Key(part).Split(' ').Any(w =>
        _words.TalkOf(w) is Talk.Verb or Talk.Negative or Talk.Tolerate or Talk.Positive or Talk.Dislike or Talk.Allergy
        || _words.AllergyStems(w).Any(s => Named(s) is not null)
        || _words.FreeStems(w).Any(s => Named(s) is not null));

    private PersonStatement Understand(string text)
    {
        var tokens = PersonVocabulary.WordRegex().Matches(text).Select(m => new Token(m.Index, m.Length, PersonVocabulary.Fold(m.Value))).ToList();
        var said = new Said();
        for (var i = 0; i < tokens.Count;)
        {
            i += Take(text, tokens, i, said);
        }

        var allergy = said.Talk.Contains(Talk.Allergy);
        var negative = said.Talk.Contains(Talk.Negative);
        // A word nobody knows may be the "not": such a statement never switches anything off.
        var speaksFor = said.Unknown == 0 && !negative && !allergy && !said.Free && (said.Talk.Contains(Talk.Tolerate) || said.Talk.Contains(Talk.Positive) || said.Talk.Contains(Talk.Dislike));
        var taste = said.Talk.Contains(Talk.Dislike) && negative && !allergy && !said.Talk.Contains(Talk.Tolerate);
        var found = said.Named.Count + said.Leads.Count > 0;
        // "No nut allergy" may mean either; what speaks for a food names no setting to switch on.
        var clear = found && said.Unknown == 0 && !(negative && allergy);

        var proposals = new List<PersonProposal>();
        foreach (var (term, quote) in said.Named)
        {
            var keys = Keys(term, allergy, taste, quote);
            var sure = clear && (taste || (allergy ? term.ClearAsAllergy : term.Clear));
            proposals.AddRange(keys.Select(key => key.StartsWith("diet:", StringComparison.Ordinal)
                ? new PersonProposal(key, quote, Check: !sure || negative == term.Clear)
                : new PersonProposal(key, quote, Check: !sure || speaksFor, Ticked: !speaksFor)));
            if (said.Talk.Contains(Talk.Traces) && !taste)
            {
                proposals.AddRange(keys.Where(MayBeInTraces).Select(k => new PersonProposal(PersonChoice.Traces + k[PersonChoice.Trait.Length..], quote, Check: !clear)));
            }
        }

        proposals.AddRange(said.Leads.SelectMany(l => l.Lead.Traits.Select(t => new PersonProposal(PersonChoice.Trait + t, l.Quote, Check: true, Ticked: false, l.Lead.Why))));
        return said.Name is not { } name
            ? new PersonStatement(text, clear, proposals)
            : new PersonStatement(text.Remove(text.IndexOf(name, StringComparison.Ordinal), name.Length).Trim(' ', ':'), clear, proposals, name);
    }

    private static bool MayBeInTraces(string key) =>
        key.StartsWith(PersonChoice.Trait, StringComparison.Ordinal) && PersonChoice.TraitOf(key) is { } trait && TraitText.Traceable.Contains(trait);

    /// <summary>The settings a name means here: a dislike is a matter of taste whatever it names, a food by itself is "does not tolerate".</summary>
    private static IReadOnlyList<string> Keys(PersonTerm term, bool allergy, bool taste, string quote) =>
        (taste, term.Food) switch
        {
            (true, _) => [PersonChoice.Taste + (term.Food ?? quote)],
            (_, { } food) => [PersonChoice.Own + food],
            _ => (allergy ? term.AsAllergy : null) ?? term.Keys,
        };

    /// <summary>Reads the words from <paramref name="i"/> on and returns how many it took.</summary>
    private int Take(string text, List<Token> tokens, int i, Said said)
    {
        for (var n = Math.Min(PersonVocabulary.MaxWords, tokens.Count - i); n > 0; n--)
        {
            if (_words.Term(Join(tokens, i, n)) is { } term)
            {
                said.Named.Add((term, Quote(text, tokens, i, n)));
                return n;
            }
        }

        var key = tokens[i].Key;
        var quote = Quote(text, tokens, i, 1);
        if (_words.TalkOf(key) is { } talk)
        {
            _ = said.Talk.Add(talk);
            return 1;
        }

        if (_words.AllergyStems(key) is { Count: > 0 } stems)
        {
            _ = said.Talk.Add(Talk.Allergy);
            if (stems.Select(Named).FirstOrDefault(t => t is not null) is { } about)
            {
                said.Named.Add((about, quote));
                return 1;
            }

            return TakeLead([.. stems], 1, quote, said) ? 1 : Unknown(said);
        }

        if (_words.FreeStems(key).Select(Named).FirstOrDefault(t => t is not null) is { } free)
        {
            said.Free = true;
            said.Named.Add((free, quote));
            return 1;
        }

        for (var n = Math.Min(MaxFoodWords, tokens.Count - i); n > 0; n--)
        {
            if (_foods.TryGetValue(Join(tokens, i, n), out var food))
            {
                said.Named.Add((new PersonTerm([], Food: food), Quote(text, tokens, i, n)));
                return n;
            }
        }

        foreach (var words in _leads.Select(l => l.Words.Length).Distinct().OrderDescending().Where(n => n <= tokens.Count - i))
        {
            if (TakeLead([Join(tokens, i, words)], words, Quote(text, tokens, i, words), said))
            {
                return words;
            }
        }

        if (!IsName(text, tokens, i))
        {
            return Unknown(said);
        }

        said.Name = quote;
        return 1;
    }

    private bool TakeLead(string[] keys, int length, string quote, Said said)
    {
        var lead = _leads.Find(l => l.Words.Length == length && keys.Contains(string.Join(' ', l.Words)));
        if (lead.Lead is null)
        {
            return false;
        }

        said.Leads.Add((lead.Lead, quote));
        // An entry that needs the word "allergy" ("dust") says nothing without it.
        said.Unknown += lead.WithAllergy && !said.Talk.Contains(Talk.Allergy) ? 1 : 0;
        return true;
    }

    private static int Unknown(Said said)
    {
        said.Unknown++;
        return 1;
    }

    private PersonTerm? Named(string key) => _words.Term(key) ?? (_foods.TryGetValue(key, out var food) ? new PersonTerm([], Food: food) : null);

    /// <summary>A first name: the first word, written large, with what the person does, has or is right behind it.</summary>
    private bool IsName(string text, List<Token> tokens, int i) =>
        i + 1 < tokens.Count
        && char.IsUpper(text[tokens[i].Start])
        && tokens.Take(i).All(t => _words.TalkOf(t.Key) is Talk.Filler)
        && (text[tokens[i].Start + tokens[i].Length] == ':'
            || _words.TalkOf(tokens[i + 1].Key) is Talk.Verb or Talk.Tolerate or Talk.Positive or Talk.Dislike);

    private static string Join(List<Token> tokens, int from, int count) => string.Join(' ', tokens.Skip(from).Take(count).Select(t => t.Key));

    private static string Quote(string text, List<Token> tokens, int from, int count) =>
        text[tokens[from].Start..(tokens[from + count - 1].Start + tokens[from + count - 1].Length)];

    private readonly record struct Token(int Start, int Length, string Key);

    /// <summary>What a statement said so far.</summary>
    private sealed class Said
    {
        public List<(PersonTerm Term, string Quote)> Named { get; } = [];

        public List<(TraitLead Lead, string Quote)> Leads { get; } = [];

        public HashSet<Talk> Talk { get; } = [];

        public bool Free { get; set; }

        public string? Name { get; set; }

        public int Unknown { get; set; }
    }
}
