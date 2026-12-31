using System.Text.RegularExpressions;

namespace DAOlicious.Web.Profiles.Words;

/// <summary>
/// What leaves open whether a food is meant: words nobody knows next to a dislike, a reaction that is denied,
/// and a food named as the exception. None of it takes a proposal away, it only asks to be checked.
/// </summary>
internal sealed partial class PersonReader
{
    /// <summary>
    /// "Does not like nuts and fish, gets breathless": nobody knows what it says, so it may be a reaction to any
    /// of them, and as a mere dislike none would count for a verdict. In the same sentence it may stand in front, too.
    /// </summary>
    private static void DoubtDislikes(List<List<Part>> sentences, List<Part> parts)
    {
        foreach (var said in sentences.Append(parts))
        {
            for (var i = 0; i < said.Count; i++)
            {
                if (IsDislike(said[i]))
                {
                    said[i] = said[i] with { Objected = true, Doubt = true };
                }
            }
        }

        // Shown and sent as one, else nobody could tell which foods the words are about.
        var from = parts.FindIndex(p => IsDislike(p) || IsOpen(p));
        var to = parts.FindLastIndex(p => IsDislike(p) || IsOpen(p));
        for (var i = from; parts.Exists(IsDislike) && i < to; i++)
        {
            parts[i] = parts[i] with { Tied = true };
        }
    }

    private static bool IsDislike(Part part) => part.Said.Talk.Contains(Talk.Dislike);

    private static bool IsOpen(Part part) => part.Open || part.Said.Unknown.Count > 0;

    /// <summary>
    /// "Does not react to nuts", "no problem with nuts". A "not" anywhere in the clause is about its verb; about
    /// "problem" only right in front of it, because "careful, no nuts" and "no nuts, severe" deny the food.
    /// </summary>
    private static bool DeniesReaction(Part part)
    {
        var heard = part.Said.Heard;
        if (part.Denied && heard.Exists(w => w.Talk is Talk.Reacts))
        {
            return true;
        }

        for (var i = 0; i < heard.Count; i++)
        {
            if (!heard[i].Denies)
            {
                continue;
            }

            var clause = heard.FindAll(w => w.Clause == heard[i].Clause);
            var next = heard.Skip(i + 1).TakeWhile(w => w.Clause == heard[i].Clause)
                .FirstOrDefault(w => w.Named is not null || w.Reason || w.Talk is not (Talk.Filler or Talk.Verb or Talk.Negative));
            if (clause.Exists(w => w.Talk is Talk.Reacts) || next is { Talk: Talk.Severe, Reason: false })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The places of the foods that may be the exception: "no meat, but fish", "vegetarian, but fish",
    /// "milk not, fish yes". Behind a "but" that says no itself ("but no nuts", "but reacts to nuts") nothing is excepted.
    /// </summary>
    private static HashSet<int> Excepted(List<Word> heard)
    {
        var excepted = new HashSet<int>();
        var but = heard.FindIndex(w => w.Contrast);
        if (but >= 0 && !heard.Where((w, i) => i > but || (w.Clause == heard[but].Clause && w.Talk is Talk.Reacts))
            .Any(w => w.Talk is Talk.Negative or Talk.Avoid or Talk.Allergy or Talk.Reacts or Talk.Severe))
        {
            excepted.UnionWith(heard.Skip(but).Select(w => w.Named).OfType<int>());
        }

        for (var i = 1; i < heard.Count; i++)
        {
            if (heard[i].Affirms && heard[i - 1].Named is { } food && (i + 1 == heard.Count || heard[i + 1].Clause != heard[i].Clause))
            {
                _ = excepted.Add(food);
            }
        }

        return excepted;
    }

    /// <summary>Whether a part behind an allergy may take foods out of it: "but not almonds", "not to almonds", "almonds not", with no verb of its own.</summary>
    private static bool TakesOut(Said said) =>
        said is { NamesSomething: true, Negative: true, OwnVerb: false }
        && (said.TrailingNegative || said.Heard.TakeWhile(w => w.Named is null).Any(w => w.Contrast || w.Excepts));

    private Word Hear(string text, List<Token> tokens, int i, int taken, int? named)
    {
        var key = tokens[i].Key;
        var talk = named is null ? _words.TalkOf(key) : TalkOfName(tokens, i, taken);
        return new Word(named, talk, tokens.Take(i + 1).Skip(1).Index().Count(t => BreakRegex().IsMatch(text[tokens[t.Index].End..t.Item.Start])))
        {
            Contrast = _words.Contrasts(key),
            Affirms = _words.Affirms(key),
            Excepts = _words.Excepts(key),
            Denies = named is null && talk is Talk.Negative && !_words.Rates(key),
            Reason = _words.Reasons(key),
        };
    }

    /// <summary>"Fish allergy" and "gluten-free" say no themselves, and so does an illness.</summary>
    private Talk? TalkOfName(List<Token> tokens, int i, int taken) =>
        (_words.AllergyStems(tokens[i].Key).Count > 0 || tokens.Skip(i).Take(taken).Any(t => _words.IsIllness(t.Key)), _words.FreeStems(tokens[i].Key).Count > 0) switch
        {
            (true, _) => Talk.Allergy,
            (_, true) => Talk.Negative,
            _ => null,
        };

    /// <summary>What ends a clause between two words. A hyphen inside a word ends none.</summary>
    [GeneratedRegex(@"[,:;()\[\]\u2013\u2014/\n]|\s-", RegexOptions.CultureInvariant)]
    private static partial Regex BreakRegex();

    /// <summary>A word or name in a statement.</summary>
    /// <param name="Named">Which of the named foods it is, if any.</param>
    /// <param name="Talk">What it says.</param>
    /// <param name="Clause">The clause it stands in.</param>
    private sealed record Word(int? Named, Talk? Talk, int Clause)
    {
        /// <summary>"But".</summary>
        public bool Contrast { get; init; }

        /// <summary>"Schon" behind a food.</summary>
        public bool Affirms { get; init; }

        /// <summary>"Not", which can take a food out of an allergy.</summary>
        public bool Excepts { get; init; }

        /// <summary>A "not" or "no" that can take a reaction back.</summary>
        public bool Denies { get; init; }

        /// <summary>"Because of".</summary>
        public bool Reason { get; init; }
    }
}
