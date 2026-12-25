using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Profiles.Words;

/// <summary>One statement of a text and what it names.</summary>
/// <param name="Text">The statement as written, with the part whose verb it shares and without the person's name.</param>
/// <param name="Clear">Whether every word of it is understood and they fit together.</param>
/// <param name="Proposals">What it names.</param>
/// <param name="Unknown">The words nobody knows and those that limit what is said, as compared.</param>
/// <param name="Name">The first name it starts with, if any.</param>
internal sealed record PersonStatement(
    string Text, bool Clear, IReadOnlyList<PersonProposal> Proposals, IReadOnlyList<string> Unknown, string? Name = null)
{
    /// <summary>The texts of the unclear ones, each once: parts that share a verb share their text.</summary>
    internal static IReadOnlyList<string> Unclear(IEnumerable<PersonStatement> statements) =>
        [.. statements.Where(s => !s.Clear && s.Text.Length > 0).Select(s => s.Text).DistinctBy(PersonVocabulary.Key)];
}

/// <summary>
/// Reads what someone wrote about a person, on this server alone (docs/features/person-in-own-words.md).
/// It only trusts a statement whose every word it knows: "only cooked", "a little is fine" or a
/// misspelt allergy leave it unclear, so nothing is overheard. It never reads that a food is
/// tolerated: whatever a statement names is proposed. Pure: words in, proposals out.
/// </summary>
internal sealed partial class PersonReader
{
    /// <summary>A name the app knows for an ingredient of up to this many words.</summary>
    private const int MaxFoodWords = 3;

    /// <summary>A first name of up to this many words ("Anne-Marie", "Anna Lena").</summary>
    private const int MaxNameWords = 3;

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
            PersonStatement.Unclear(statements));
    }

    /// <summary>The statements of a text, in order.</summary>
    public IReadOnlyList<PersonStatement> Statements(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return [.. Parts(text).Select(Understand)];
    }

    private Said Listen(string text)
    {
        var tokens = PersonVocabulary.WordRegex().Matches(text).Select(m => new Token(m.Index, m.Length, PersonVocabulary.Fold(m.Value))).ToList();
        var said = new Said();
        for (var i = 0; i < tokens.Count;)
        {
            var before = said.Count;
            var taken = Take(text, tokens, i, said);
            said.Place(i, names: said.Count > before, _words.TalkOf(tokens[i].Key), _words.Leans(tokens[i].Key));
            i += taken;
        }

        return said;
    }

    /// <summary>
    /// Every setting a statement names is proposed, whatever the words around it say: reading "tolerates" out
    /// of a sentence would sooner or later lose an allergy. Those words only decide what asks to be checked.
    /// </summary>
    private PersonStatement Understand(Part part)
    {
        var said = part.Said;
        var allergy = said.Talk.Contains(Talk.Allergy);
        var negative = said.Negative || part.Denied;
        var taste = negative && said.OnlyTaste && !part.Objected;
        // "Tolerates", "can eat" or "likes", and no "not" with it.
        var spoken = said.HasVoice && !negative && !said.Free;
        // Whoever eats meat is no vegetarian: the word names no setting, so it is listed instead.
        var eatsMeat = spoken && !allergy && !part.Objected && said.Named.Exists(n => IsOnlyADietWithout(n.Term));
        // "No nut allergy" and "not gluten-free" may mean either.
        var clear = said.NamesSomething && said.Unknown.Count == 0 && !part.Open && !eatsMeat && !(negative && (allergy || said.Illness || said.Free));
        var unsure = !clear || part.Doubt;
        var doubt = unsure || spoken || (negative && said.Talk.Contains(Talk.Dislike) && !taste);

        var proposals = new List<PersonProposal>();
        foreach (var (term, quote) in said.Named.Where(n => !(eatsMeat && IsOnlyADietWithout(n.Term))))
        {
            var keys = Keys(term, allergy, taste, quote);
            var sureTerm = taste || (allergy ? term.ClearAsAllergy : term.Clear);
            proposals.AddRange(keys.Select(key => new PersonProposal(key, quote, Check: !sureTerm
                // "Eats vegan" says it, "not vegan" does not.
                || (key.StartsWith("diet:", StringComparison.Ordinal) ? unsure || said.Negative == term.Clear : doubt))));
            if (said.Talk.Contains(Talk.Traces) && !taste)
            {
                proposals.AddRange(keys.Where(MayBeInTraces).Select(k => new PersonProposal(PersonChoice.Traces + k[PersonChoice.Trait.Length..], quote, doubt)));
            }
        }

        proposals.AddRange(said.Leads.SelectMany(l => l.Lead.Traits.Select(t => new PersonProposal(PersonChoice.Trait + t, l.Quote, Check: true, l.Lead.Why))));
        return new PersonStatement(part.Text, clear, proposals.ConvertAll(p => p with { Statement = part.Text }), said.Unknown, said.Name);
    }

    private static bool IsOnlyADietWithout(PersonTerm term) => !term.Clear && term.Keys.Any(k => k.StartsWith("diet:", StringComparison.Ordinal));

    private static bool MayBeInTraces(string key) =>
        key.StartsWith(PersonChoice.Trait, StringComparison.Ordinal) && PersonChoice.TraitOf(key) is { } trait && TraitText.Traceable.Contains(trait);

    /// <summary>The settings a name means here: a dislike is a matter of taste whatever it names, a food by itself is "does not tolerate".</summary>
    private IReadOnlyList<string> Keys(PersonTerm term, bool allergy, bool taste, string quote) =>
        (taste, term.Food) switch
        {
            (true, _) => [PersonChoice.Taste + (term.Food ?? _words.German(PersonVocabulary.Key(quote)) ?? quote)],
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
                said.Illness |= tokens.Skip(i).Take(n).Any(t => _words.IsIllness(t.Key));
                said.Named.Add((term, Quote(text, tokens, i, n)));
                return n;
            }
        }

        var key = tokens[i].Key;
        var quote = Quote(text, tokens, i, 1);
        if (_words.TalkOf(key) is { } talk)
        {
            if (talk is Talk.Limit)
            {
                said.Unknown.Add(key);
            }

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

            return TakeLead([.. stems], 1, quote, said) ? 1 : Unknown(key, said);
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

        if (NameLength(text, tokens, i) is not (> 0 and var length))
        {
            return Unknown(key, said);
        }

        said.Name = Quote(text, tokens, i, length);
        return length;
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
        if (lead.WithAllergy && !said.Talk.Contains(Talk.Allergy))
        {
            said.Unknown.Add(PersonVocabulary.Key(quote));
        }

        return true;
    }

    private static int Unknown(string key, Said said)
    {
        said.Unknown.Add(key);
        return 1;
    }

    private PersonTerm? Named(string key) => _words.Term(key) ?? (_foods.TryGetValue(key, out var food) ? new PersonTerm([], Food: food) : null);

    /// <summary>
    /// How many words a first name takes here, 0 for none: the first words, unknown and written large, with
    /// what the person does, has or is right behind them.
    /// </summary>
    private int NameLength(string text, List<Token> tokens, int i)
    {
        if (!tokens.Take(i).All(t => _words.TalkOf(t.Key) is Talk.Filler))
        {
            return 0;
        }

        for (var n = 1; n <= MaxNameWords && i + n < tokens.Count; n++)
        {
            var last = tokens[i + n - 1];
            var joined = n == 1 || text[tokens[i + n - 2].End..last.Start] is " " or "-";
            if (!joined || !char.IsUpper(text[last.Start]) || _words.TalkOf(last.Key) is not null || Named(last.Key) is not null)
            {
                return 0;
            }

            if (IsBeforeColon(text, last) || IsVerb(i + n) || (_words.Denies(tokens[i + n].Key) && IsVerb(i + n + 1)))
            {
                return n;
            }
        }

        return 0;

        bool IsVerb(int at)
        {
            return at < tokens.Count
                && _words.TalkOf(tokens[at].Key) is Talk.Verb or Talk.Tolerate or Talk.Positive or Talk.Modal or Talk.Dislike or Talk.Avoid or Talk.Reacts;
        }
    }

    private static bool IsBeforeColon(string text, Token token) => token.End < text.Length && text[token.End] == ':';

    private static string Join(List<Token> tokens, int from, int count) => string.Join(' ', tokens.Skip(from).Take(count).Select(t => t.Key));

    private static string Quote(string text, List<Token> tokens, int from, int count) =>
        text[tokens[from].Start..(tokens[from + count - 1].Start + tokens[from + count - 1].Length)];
}
