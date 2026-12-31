using System.Text.RegularExpressions;
using DAOlicious.Web.Components.UI;

namespace DAOlicious.Web.Profiles.Words;

/// <summary>
/// Where one statement ends and the next begins, and what a neighbour adds to it: "tolerates nuts, milk and
/// eggs badly" says no to all three, and "but not raw" is about the food before it.
/// </summary>
internal sealed partial class PersonReader
{
    /// <summary>A full stop behind an abbreviation ends no sentence ("z.B.", "bzw.", "e.g.", "p. ej.").</summary>
    [GeneratedRegex(@"(?:[^.;!?\n\r\u2022]|(?<=\b(?:z|z\.\s?B|bzw|ca|evtl|inkl|e|e\.g|p|p\.\s?ej))\.)+", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex SentenceRegex();

    /// <summary>
    /// "Has a lactose intolerance, does not eat nuts and is vegetarian" as three statements: a part
    /// after a comma or "and" stands alone when it says something of its own, else it goes on
    /// with the one before ("no nuts, milk and eggs").
    /// </summary>
    private List<Part> Parts(string text)
    {
        var sentences = new List<List<Part>>();
        // "Is allergic, does not like nuts": a reaction in front that names nothing may be about what follows.
        var unplaced = false;
        var ill = false;
        foreach (Match sentence in SentenceRegex().Matches(text))
        {
            var parts = new List<Part>();
            var open = false;
            foreach (var (start, end) in Cuts(sentence.Value))
            {
                var part = PartOf(text, sentence.Index + start, sentence.Index + end);
                part = part with { Objected = unplaced && part.Said.Talk.Contains(Talk.Dislike) };
                unplaced |= part.Said is { Objects: true, Ill: true } && !sentences.Append(parts).SelectMany(s => s).Any(p => p.Said.NamesSomething);
                if (part.Said.Objects || part.Said.ObjectsBehindName)
                {
                    // "Does not like nuts and fish, is allergic": to any of them, and a dislike would hide it.
                    foreach (var earlier in sentences.Append(parts))
                    {
                        for (var i = 0; i < earlier.Count; i++)
                        {
                            earlier[i] = earlier[i] with { Objected = earlier[i].Objected || earlier[i].Said.Talk.Contains(Talk.Dislike) };
                        }
                    }
                }

                open |= part.Said.Unknown.Count > 0;
                // "Allergic to nuts, but not to almonds" takes the almonds out.
                part = part with { Doubt = ill && TakesOut(part.Said) };
                ill |= part.Said.Talk.Overlaps([Talk.Allergy, Talk.Reacts]);

                if (parts is [{ Said.OnlyVerb: true } verb])
                {
                    parts[0] = PartOf(text, verb.Start, part.End);
                }
                else if (part.Said.OnlyTraces && (parts.Count > 0 ? parts : sentences.LastOrDefault()) is [.., { Said.NamesSomething: true } named] listed)
                {
                    // "Nut allergy and egg allergy. Reacts to traces, too": of any of them, so each asks to be checked.
                    listed[^1] = named.With(part);
                    foreach (var earlier in sentences.Append(parts).Distinct())
                    {
                        for (var i = 0; i < earlier.Count; i++)
                        {
                            earlier[i] = earlier[i] with { Traces = true, TracesNear = earlier[i].TracesNear || earlier == listed };
                        }
                    }
                }
                else if (!part.Said.NamesSomething && parts is [.., { Said.NamesSomething: true } before])
                {
                    if (part.Said.HasNewCause)
                    {
                        parts.Add(part);
                        continue;
                    }

                    parts[^1] = before.With(part);
                }
                // "Does not like nuts. Gets a rash": the next sentence may say it, too.
                else if (part.Said is { Objects: true, Unknown.Count: 0 } && parts.Count == 0 && sentences is [.., [.., { Said.NamesSomething: true } last] previous])
                {
                    previous[^1] = last.With(part);
                }
                else
                {
                    parts.Add(part);
                }
            }

            if (open)
            {
                DoubtDislikes(sentences, parts);
            }

            ShareNot(text, parts);
            if (parts.Count > 0)
            {
                sentences.Add(parts);
            }
        }

        // Only now every part has all its words, so no name can come back into a text.
        return [.. sentences.SelectMany(s => ShareText(text, s)).Select(p => p with { Text = WithoutJoin(p.Text) })];
    }

    private IEnumerable<(int Start, int End)> Cuts(string sentence)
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
        return cuts.Zip(cuts.Skip(1)).Where(c => PersonVocabulary.WordRegex().IsMatch(sentence[c.First..c.Second]));
    }

    [GeneratedRegex(@"\s+(?=:)|(?<=\s)\s+", RegexOptions.CultureInvariant)]
    private static partial Regex GapRegex();

    private Part PartOf(string text, int start, int end)
    {
        var words = Trimmed(text, start, end);
        var said = Listen(words);
        var at = text.IndexOf(words, start, StringComparison.Ordinal);
        return new(start, end, "", said) { Names = said.Name is var (from, to) ? [(at + from, at + to)] : [] };
    }

    private static string Trimmed(string text, int start, int? end = null) => text[start..(end ?? text.Length)].Trim(' ', ',', '-', ':', '\n', '\r');

    /// <summary>"Tolerates nuts, milk and eggs badly" is one list with its "not" at the end; the last part alone holds the word.</summary>
    private void ShareNot(string text, List<Part> parts)
    {
        for (var i = 1; i < parts.Count; i++)
        {
            var said = parts[i].Said;
            if (said.TrailingNegative && said.Unknown.Count == 0 && !said.Talk.Contains(Talk.Dislike) && !parts[i - 1].Said.SpeaksBehindName
                && IsPlainAnd(text[parts[i].Start..parts[i].End]))
            {
                parts[i - 1] = parts[i - 1] with { Denied = true };
                // "Reacts to nuts and fish not" takes both out.
                parts[i] = parts[i] with { Doubt = parts[i].Doubt || parts[i - 1].Said.Talk.Overlaps([Talk.Allergy, Talk.Reacts]) };
            }
        }
    }

    /// <summary>
    /// A part without a verb of its own is shown and sent with the one whose verb it shares, and a dislike with
    /// the words that may be its reaction; alone nobody could place them.
    /// </summary>
    private static IEnumerable<Part> ShareText(string text, List<Part> parts)
    {
        for (var from = 0; from < parts.Count;)
        {
            var to = from + 1;
            while (to < parts.Count && (parts[to - 1].Tied || (parts[from].Said.OwnVerb && !parts[to].Said.OwnVerb)))
            {
                to++;
            }

            var start = parts[from].Start;
            var words = text[start..parts[to - 1].End];
            foreach (var (first, end) in parts[from..to].SelectMany(p => p.Names).OrderDescending())
            {
                words = words.Remove(first - start, end - first);
            }

            words = Trimmed(GapRegex().Replace(words, ""), 0);
            for (; from < to; from++)
            {
                yield return parts[from] with
                {
                    Text = words,
                    Name = parts[from].Names is [var (first, end), ..] ? text[first..end] : null,
                };
            }
        }
    }

    /// <summary>
    /// "And lactose intolerance since 2019" without its "and". The "E" of "E 120", "E-Nummern" and "E numbers"
    /// is none: Spanish says "e" for "y" only in front of an i sound.
    /// </summary>
    private string WithoutJoin(string text) =>
        PersonVocabulary.WordRegex().Match(text) is { Success: true, Index: 0 } first && IsPlainAnd(text)
        && text[first.Length..] is [var gap, ..] behind && char.IsWhiteSpace(gap)
        && behind.TrimStart() is { Length: > 0 } rest
        && (PersonVocabulary.Fold(first.Value) != "e" || PersonVocabulary.Fold(rest) is ['i', ..] or ['h', 'i', ..])
            ? rest
            : text;

    private bool IsPlainAnd(string part) =>
        PersonVocabulary.WordRegex().Match(part) is var first && PersonVocabulary.Fold(first.Value) is var key && _words.Joins(key) && !_words.Contrasts(key);

    /// <summary>Where a new statement could start: behind a comma, or at a word like "and".</summary>
    private IEnumerable<int> Seams(string sentence) =>
        sentence.Index().Where(c => c.Item == ',').Select(c => c.Index + 1)
            .Concat(PersonVocabulary.WordRegex().Matches(sentence).Where(m => m.Index > 0 && _words.Joins(PersonVocabulary.Fold(m.Value))).Select(m => m.Index))
            .Order();

    private bool SaysSomething(string part) => _words.Tokens(part).Select(t => t.Key).Any(w =>
        _words.TalkOf(w) is Talk.Verb or Talk.Negative or Talk.Tolerate or Talk.Positive or Talk.Modal or Talk.Dislike or Talk.Allergy or Talk.Avoid or Talk.Reacts
        || _words.IsIllness(w)
        || _words.AllergyStems(w).Any(s => Named(s) is not null)
        || _words.FreeStems(w).Any(s => Named(s) is not null));

    /// <summary>One statement in the text.</summary>
    /// <param name="Start">Where it starts.</param>
    /// <param name="End">Where it ends.</param>
    /// <param name="Text">Its words without a name, once all parts are known.</param>
    /// <param name="Said">What they say.</param>
    private sealed record Part(int Start, int End, string Text, Said Said)
    {
        /// <summary>Where names of the person stand in it.</summary>
        public IReadOnlyList<(int Start, int End)> Names { get; init; } = [];

        /// <summary>The name it starts with, if any.</summary>
        public string? Name { get; init; }

        /// <summary>Whether words behind it add its traces.</summary>
        public bool Traces { get; init; }

        /// <summary>Whether they stand in the same or the next sentence, so they are surely about it.</summary>
        public bool TracesNear { get; init; }

        /// <summary>Whether the "not" at the end of its list counts for it.</summary>
        public bool Denied { get; init; }

        /// <summary>Whether words behind it say no, name a reaction or are not known: it is more than a matter of taste.</summary>
        public bool Objected { get; init; }

        /// <summary>Whether those words leave it open what holds.</summary>
        public bool Doubt { get; init; }

        /// <summary>Whether it is shown and sent together with the part behind it.</summary>
        public bool Tied { get; init; }

        /// <summary>Whether nobody knows all of those words.</summary>
        public bool Open { get; init; }

        /// <summary>This part with one behind it that names nothing: "but not raw", "is allergic", "reacts badly".</summary>
        public Part With(Part tail)
        {
            var unknown = tail.Said.Unknown.Count > 0;
            var objects = unknown || tail.Said.Objects;
            return this with
            {
                End = tail.End,
                Names = [.. Names, .. tail.Names],
                Objected = Objected || objects,
                Doubt = Doubt || unknown || tail.Said.Negative,
                Open = Open || unknown,
            };
        }
    }

    /// <summary>What a statement said so far.</summary>
    private sealed class Said
    {
        private int _speaksAt = -1;
        private int? _voiceAt;
        private int? _namedAt;
        private int? _negativeAt;
        private bool _illBehindName;

        public List<(PersonTerm Term, string Quote)> Named { get; } = [];

        public List<(TraitLead Lead, string Quote)> Leads { get; } = [];

        /// <summary>What was heard, in order.</summary>
        public List<Word> Heard { get; } = [];

        public HashSet<Talk> Talk { get; } = [];

        public bool Free { get; set; }

        /// <summary>Where the name of the person stands.</summary>
        public (int Start, int End)? Name { get; set; }

        /// <summary>Whether it names an illness.</summary>
        public bool Illness { get; set; }

        /// <summary>The words nobody knows, and the known ones that limit what is said.</summary>
        public List<string> Unknown { get; } = [];

        /// <summary>How many foods, allergies and unknown words were heard.</summary>
        public int Count => Named.Count + Leads.Count + Unknown.Count;

        /// <summary>Whether it names a food or an allergy.</summary>
        public bool NamesSomething => Named.Count + Leads.Count > 0;

        /// <summary>Whether it has a verb of its own, so it needs no neighbour's.</summary>
        public bool OwnVerb { get; private set; }

        /// <summary>Whether something in it says no.</summary>
        public bool Negative => Has(Words.Talk.Negative) || Has(Words.Talk.Avoid);

        /// <summary>Whether it holds a word that can speak for a food ("eats", "may", "likes").</summary>
        public bool HasVoice => _voiceAt is not null;

        /// <summary>
        /// Whether a "not" in it is about taste alone. With "eats" or "avoids" the "like" can mean "such as"
        /// ("can't eat nuts like almonds"), and a dislike never counts for a verdict. What stands in front of
        /// the verb may be a list of its own ("nuts, does not like fish").
        /// </summary>
        public bool OnlyTaste => Has(Words.Talk.Dislike) && Unknown.Count == 0 && !Illness && (_voiceAt < _namedAt || Named.Count + Leads.Count == 1)
            && !Talk.Overlaps([Words.Talk.Tolerate, Words.Talk.Positive, Words.Talk.Modal, Words.Talk.Avoid, Words.Talk.Allergy, Words.Talk.Reacts, Words.Talk.Severe]);

        /// <summary>A verb and nothing it could be about ("eats", "has"): the words behind it belong to it.</summary>
        public bool OnlyVerb => Count == 0 && !Objects && (OwnVerb || HasVoice) && !Has(Words.Talk.Dislike) && !Has(Words.Talk.Traces);

        /// <summary>It names nothing but says no, or that someone is ill: it is about what stands before it.</summary>
        public bool Objects => !NamesSomething && (Negative || Ill);

        /// <summary>It speaks of an allergy, a reaction or how bad it is.</summary>
        public bool Ill => Talk.Overlaps([Words.Talk.Allergy, Words.Talk.Reacts, Words.Talk.Severe]);

        /// <summary>It names a food and an illness behind it ("no fish because of an allergy"), which may be about the foods before, too.</summary>
        public bool ObjectsBehindName => _illBehindName && Negative;

        /// <summary>"Traces, too": of what stands before it.</summary>
        public bool OnlyTraces => !NamesSomething && Has(Words.Talk.Traces);

        /// <summary>"Reacts to filberts": a word nobody knows with a reaction of its own is a food of its own.</summary>
        public bool HasNewCause => Unknown.Count > 0 && (Has(Words.Talk.Reacts) || Has(Words.Talk.Allergy));

        /// <summary>"Can drink milk", as German puts it: the last verb stands behind the food, so its list ends there.</summary>
        public bool SpeaksBehindName => _speaksAt > _namedAt;

        /// <summary>"And eggs not": the "not" follows the food, with no verb that would keep it there.</summary>
        public bool TrailingNegative => _namedAt < _negativeAt && !OwnVerb;

        private bool Has(Talk talk) => Talk.Contains(talk);

        /// <summary>Notes what the word at <paramref name="i"/> was.</summary>
        public void Place(int i, bool names, Talk? talk, bool leans)
        {
            if (names)
            {
                _namedAt ??= i;
                return;
            }

            if (talk is Words.Talk.Negative or Words.Talk.Avoid)
            {
                _negativeAt ??= i;
            }

            if (talk is Words.Talk.Tolerate or Words.Talk.Positive or Words.Talk.Modal or Words.Talk.Dislike)
            {
                _voiceAt ??= i;
                _speaksAt = i;
            }

            _illBehindName |= _namedAt is not null && talk is Words.Talk.Allergy or Words.Talk.Reacts or Words.Talk.Severe;
            OwnVerb |= !leans && talk is Words.Talk.Verb or Words.Talk.Tolerate or Words.Talk.Positive or Words.Talk.Modal or Words.Talk.Dislike or Words.Talk.Allergy or Words.Talk.Reacts;
        }
    }
}
