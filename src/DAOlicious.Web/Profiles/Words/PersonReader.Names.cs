namespace DAOlicious.Web.Profiles.Words;

/// <summary>
/// Whether a statement starts with the person's name. A name is taken out of what is listed and sent, so a
/// food nobody knows must never pass for one: a word is a name only when what follows cannot be said
/// of a food. In doubt it stays an unknown word, which is listed.
/// </summary>
internal sealed partial class PersonReader
{
    /// <summary>A first name of up to this many words ("Anne-Marie", "Anna Lena").</summary>
    private const int MaxNameWords = 3;

    /// <summary>How many words a first name takes here, 0 for none: the first words, unknown and written large.</summary>
    private int NameLength(string text, List<Token> tokens, int i)
    {
        if (!tokens.Take(i).All(t => _words.TalkOf(t.Key) is Talk.Filler) || (i > 0 && Hints(tokens, i - 1, NameHint.NotSubject)))
        {
            return 0;
        }

        // "My son Luca" is one whatever follows.
        var introduced = i > 0 && Hints(tokens, i - 1, NameHint.Person) && text[tokens[i - 1].End..tokens[i].Start] is " ";
        for (var n = 1; n <= MaxNameWords && i + n < tokens.Count; n++)
        {
            var last = tokens[i + n - 1];
            var joined = n == 1 || text[tokens[i + n - 2].End..last.Start] is " " or "-";
            if (!joined || !char.IsUpper(text[last.Start]) || _words.TalkOf(last.Key) is not null || Named(last.Key) is not null)
            {
                return 0;
            }

            // "Luca: nuts" and "Hirse: nuts" look the same.
            if (IsBeforeColon(text, last) && !introduced)
            {
                return 0;
            }

            if (VerbAt(tokens, i + n) is { } verb)
            {
                var clause = ClauseFrom(text, tokens, i + n + 1);
                return !clause.OfFood && (introduced || IsSaidOfAPerson(tokens[i + n].Key, verb, clause)) ? n : 0;
            }

            if (IsBeforeColon(text, last))
            {
                return ClauseFrom(text, tokens, i + n).OfFood ? 0 : n;
            }
        }

        return 0;
    }

    private NameHint? VerbAt(List<Token> tokens, int at)
    {
        var next = at + 1 < tokens.Count ? tokens[at + 1].Key : "";
        // "No come nueces".
        var denied = _words.Denies(tokens[at].Key) && _words.Hints(NameHint.Acts, next);
        NameHint[] found = [.. new[] { NameHint.Acts, NameHint.May, NameHint.Has, NameHint.Is }.Where(h => (h == NameHint.Acts && denied) || Hints(tokens, at, h))];
        return found is [var first, ..] ? first : null;
    }

    private bool IsSaidOfAPerson(string verb, NameHint kind, Clause clause) =>
        kind == NameHint.Acts || (kind == NameHint.May && clause.Acts) ? IsActing(verb, clause) : IsHaving(kind, clause);

    /// <summary>Eats, tolerates or reacts to something, and nobody else is named who could. "Hafer verträgt sich nicht mit Milch" is about the food.</summary>
    private bool IsActing(string verb, Clause clause) =>
        !clause.OtherSubject && !(clause.Reflexive && _words.TalkOf(verb) is Talk.Tolerate)
        // "Hafer verträgt bei Zöliakie nicht ...": an illness that is only the reason is not what is eaten.
        && (_words.TalkOf(verb) is Talk.Reacts || (clause.Reason ? clause.Direct : clause.Named || clause.Object));

    private static bool IsHaving(NameHint kind, Clause clause)
    {
        var understood = clause is { OtherSubject: false, Stray: false, Named: true };
        var ill = IsIllness(clause) && !clause.Cause && (kind != NameHint.Is || !clause.LateSeverity);
        return ill
            // "Luca may no nuts" and "Luca has trouble with nuts".
            || (kind == NameHint.May && understood && clause.Refuses && (clause.Direct || !clause.Reason) && !clause.Talk.Contains(Talk.Verb))
            || (kind == NameHint.Has && understood && clause.Talk.Overlaps([Talk.Severe, Talk.Dislike]));
    }

    /// <summary>
    /// Whether a clause says what someone has or is ("coeliac disease", "allergic to nuts", "vegetarian"), every
    /// word of it understood.
    /// </summary>
    private static bool IsIllness(Clause clause) =>
        clause is { OtherSubject: false, Stray: false } && !clause.Talk.Contains(Talk.Avoid) && !clause.Talk.Contains(Talk.Modal)
        && (clause.Illness || (clause.Allergy && (clause.Named || clause.Object)));

    /// <summary>What the words from <paramref name="from"/> on say, up to the next comma or "and".</summary>
    private Clause ClauseFrom(string text, List<Token> tokens, int from)
    {
        var clause = new Clause();
        for (var k = from; k < tokens.Count && !EndsBefore(text, tokens, k);)
        {
            var key = tokens[k].Key;
            clause.OfFood |= Hints(tokens, k, NameHint.OfFood);
            clause.Cause |= Hints(tokens, k, NameHint.Cause);
            clause.Reflexive |= key is "sich";
            clause.Allergy |= _words.TalkOf(key) is Talk.Allergy || _words.AllergyStems(key).Count > 0;
            clause.Reason |= clause.Cause || key is "mit";
            var length = NamedLength(tokens, k);
            if (length > 0)
            {
                clause.Direct |= !clause.OpenReason;
                clause.OpenReason = false;
                clause.Illness |= tokens.Skip(k).Take(length).Any(t => _words.IsIllness(t.Key)) || IsDiet(tokens, k, length);
                clause.Named = true;
                clause.LateSeverity |= clause.Severe && !clause.Allergy;
                clause.Severe = false;
            }
            else if (_words.TalkOf(key) is { } talk)
            {
                if (Hints(tokens, k, NameHint.Subject) || Hints(tokens, k, NameHint.Person))
                {
                    clause.OtherSubject |= !clause.Named;
                    clause.LateSubject |= clause.Named;
                }

                clause.OpenReason |= Hints(tokens, k, NameHint.Cause) || key is "mit";
                clause.LateSeverity |= talk is Talk.Severe && clause.Named && !_words.Hints(NameHint.Object, key);
                clause.Severe |= talk is Talk.Severe && !_words.Hints(NameHint.Object, key);
                clause.Acts |= talk is Talk.Tolerate or Talk.Positive or Talk.Dislike or Talk.Reacts;
                clause.Refuses |= talk is Talk.Negative;
                _ = clause.Talk.Add(talk);
            }
            else if (_words.AllergyStems(key).Count > 0 || (k > 0 && Hints(tokens, k - 1, NameHint.Object)))
            {
                clause.Object = true;
                clause.Direct |= !clause.OpenReason;
                clause.LateSubject |= clause.Named;
            }
            else
            {
                // "Lachs verträgt Luca nicht" may be about either of the two.
                clause.LateSubject |= clause.Named;
                clause.OtherSubject |= !clause.Named && !clause.Object && char.IsUpper(text[tokens[k].Start]);
                clause.Stray = true;
            }

            k += Math.Max(length, 1);
        }

        // "Quinoa isst wegen Zöliakie niemand": behind a reason the one who eats may come last.
        clause.OtherSubject |= clause.Reason && clause.LateSubject;
        return clause;
    }

    private bool EndsBefore(string text, List<Token> tokens, int k)
    {
        var gap = k > 0 ? text[tokens[k - 1].End..tokens[k].Start] : " ";
        return _words.Joins(tokens[k].Key) || gap.AsSpan().IndexOfAny(",()\u2013\u2014") >= 0 || (gap.Length > 1 && gap.Contains('-', StringComparison.Ordinal));
    }

    /// <summary>How many words from <paramref name="k"/> on name a setting or a food, 0 for none.</summary>
    private int NamedLength(List<Token> tokens, int k)
    {
        for (var n = Math.Min(PersonVocabulary.MaxWords, tokens.Count - k); n > 0; n--)
        {
            if (Named(Join(tokens, k, n)) is not null)
            {
                return n;
            }
        }

        return _words.AllergyStems(tokens[k].Key).Any(s => Named(s) is not null) ? 1 : 0;
    }

    private bool IsDiet(List<Token> tokens, int k, int length) =>
        _words.Term(Join(tokens, k, length)) is { Clear: true } term && term.Keys.Any(s => s.StartsWith("diet:", StringComparison.Ordinal));

    private bool Hints(List<Token> tokens, int at, NameHint hint) => _words.Hints(hint, tokens[at].Key);

    private static bool IsBeforeColon(string text, Token token) => token.End < text.Length && text[token.End] == ':';

    /// <summary>What the clause behind a possible name says.</summary>
    private sealed class Clause
    {
        /// <summary>What its known words do.</summary>
        public HashSet<Talk> Talk { get; } = [];

        /// <summary>It names a food or a setting the app knows.</summary>
        public bool Named { get; set; }

        /// <summary>It names an illness or a diet.</summary>
        public bool Illness { get; set; }

        /// <summary>It speaks of an allergy or intolerance.</summary>
        public bool Allergy { get; set; }

        /// <summary>It has an unknown word that can only be the food ("reacts to", "eats no").</summary>
        public bool Object { get; set; }

        /// <summary>It has an unknown word of any other kind.</summary>
        public bool Stray { get; set; }

        /// <summary>Someone else may be the one who eats.</summary>
        public bool OtherSubject { get; set; }

        /// <summary>It has a verb of eating, liking or reacting.</summary>
        public bool Acts { get; set; }

        /// <summary>It says no.</summary>
        public bool Refuses { get; set; }

        /// <summary>It says something only a food can be.</summary>
        public bool OfFood { get; set; }

        /// <summary>It gives a reason ("because of coeliac disease").</summary>
        public bool Cause { get; set; }

        /// <summary>It gives a reason or something that goes with it ("mit").</summary>
        public bool Reason { get; set; }

        /// <summary>The words just read start a reason, so what comes next belongs to it.</summary>
        public bool OpenReason { get; set; }

        /// <summary>It names something that is no reason: what is eaten.</summary>
        public bool Direct { get; set; }

        /// <summary>Behind what it names stands a word that may be the one who eats.</summary>
        public bool LateSubject { get; set; }

        /// <summary>"Sich".</summary>
        public bool Reflexive { get; set; }

        /// <summary>A word like "severe" that no allergy followed yet.</summary>
        public bool Severe { get; set; }

        /// <summary>"Dangerous" said of what comes first, not "severe" of an allergy.</summary>
        public bool LateSeverity { get; set; }
    }
}
