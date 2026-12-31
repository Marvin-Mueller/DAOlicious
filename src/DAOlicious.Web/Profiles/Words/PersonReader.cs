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
/// <param name="TracesLeft">Whether it names traces of something the app has no such setting for.</param>
internal sealed record PersonStatement(
    string Text, bool Clear, IReadOnlyList<PersonProposal> Proposals, IReadOnlyList<string> Unknown, string? Name = null, bool TracesLeft = false)
{
    /// <summary>The texts of the unclear ones, each once: parts that share a verb share their text.</summary>
    internal static IReadOnlyList<string> Unclear(IEnumerable<PersonStatement> statements) =>
        [.. statements.Where(s => !s.Clear && s.Text.Length > 0).Select(s => s.Text).DistinctBy(PersonVocabulary.Key)];

    /// <summary>The texts whose traces no setting can hold.</summary>
    internal static IEnumerable<string> WithoutTraces(IEnumerable<PersonStatement> statements) => statements.Where(s => s.TracesLeft).Select(s => s.Text);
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

    private readonly PersonVocabulary _words;
    private readonly Dictionary<string, string> _foods;
    private readonly List<(string[] Words, bool WithAllergy, TraitLead Lead)> _leads;

    /// <summary>A reader for texts in any language of the app.</summary>
    /// <param name="texts">The app's texts: the words that lead to a cross-reaction.</param>
    /// <param name="ingredients">Ingredient names the household's recipes use.</param>
    public PersonReader(Texts texts, IEnumerable<string> ingredients)
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(ingredients);
        _words = new PersonVocabulary();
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
        return PersonReading.Of(
            statements.SelectMany(s => s.Proposals), PersonStatement.Unclear(statements), PersonStatement.WithoutTraces(statements));
    }

    /// <summary>The statements of a text, in order.</summary>
    public IReadOnlyList<PersonStatement> Statements(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return [.. Parts(text).Select(Understand)];
    }

    private Said Listen(string text)
    {
        var tokens = _words.Tokens(text);
        var said = new Said();
        for (var i = 0; i < tokens.Count;)
        {
            var before = said.Count;
            var named = said.Named.Count;
            var taken = Take(text, tokens, i, said);
            said.Heard.Add(Hear(text, tokens, i, taken, said.Named.Count > named ? named : null));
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
        // "No nut allergy", "not gluten-free" and "no problem with nuts" may mean either.
        var clear = said.NamesSomething && said.Unknown.Count == 0 && !part.Open && !eatsMeat && !(negative && (allergy || said.Illness || said.Free)) && !DeniesReaction(part);
        var unsure = !clear || part.Doubt;
        var doubt = unsure || spoken || (negative && said.Talk.Contains(Talk.Dislike) && !taste);

        var traces = said.Talk.Contains(Talk.Traces) || part.Traces;
        var surely = said.Talk.Contains(Talk.Traces) || part.TracesNear;
        var tracesLeft = surely && said.Leads.Count > 0;
        var excepted = Excepted(said.Heard);
        var proposals = new List<PersonProposal>();
        foreach (var (at, (term, quote)) in said.Named.Index().Where(n => !(eatsMeat && IsOnlyADietWithout(n.Item.Term))))
        {
            var keys = Keys(term, allergy, taste, quote);
            var sureTerm = taste || (allergy ? term.ClearAsAllergy : term.Clear);
            proposals.AddRange(keys.Select(key => new PersonProposal(key, quote, Check: !sureTerm
                // "Eats vegan" says it, "not vegan" does not.
                || (key.StartsWith("diet:", StringComparison.Ordinal) ? unsure || said.Negative == term.Clear : doubt || excepted.Contains(at)))));
            if (traces)
            {
                var kept = keys.Where(MayBeInTraces).Select(k => new PersonProposal(PersonChoice.Traces + k[PersonChoice.Trait.Length..], quote, doubt || part.Traces)).ToList();
                proposals.AddRange(kept);
                // "Vegan, no nuts, not even traces": nobody has traces of a diet.
                tracesLeft |= kept.Count == 0 && surely && !keys.All(k => k.StartsWith("diet:", StringComparison.Ordinal));
            }
        }

        proposals.AddRange(said.Leads.SelectMany(l => l.Lead.Traits.Select(t => new PersonProposal(PersonChoice.Trait + t, l.Quote, Check: true, l.Lead.Why))));
        return new PersonStatement(part.Text, clear, proposals.ConvertAll(p => p with { Statement = part.Text }), said.Unknown, part.Name, tracesLeft);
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

        said.Name = (tokens[i].Start, tokens[i + length - 1].End);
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

    private static string Join(List<Token> tokens, int from, int count) => string.Join(' ', tokens.Skip(from).Take(count).Select(t => t.Key));

    private static string Quote(string text, List<Token> tokens, int from, int count) =>
        text[tokens[from].Start..(tokens[from + count - 1].Start + tokens[from + count - 1].Length)];
}
