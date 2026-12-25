using System.Text.RegularExpressions;
using DAOlicious.Web.Components.UI;

namespace DAOlicious.Web.Profiles.Words;

/// <summary>
/// Where one statement ends and the next begins, and whether a "not" reaches back over that border:
/// "tolerates nuts, milk and eggs badly" says no to all three, although only the last part holds the word.
/// </summary>
internal sealed partial class PersonReader
{
    /// <summary>How far the "not" of a neighbour counts for a part that has none itself.</summary>
    private enum SharedNot
    {
        None = 0,

        /// <summary>It counts for both: one list with the "not" at its end.</summary>
        Yes = 1,

        /// <summary>It may count for both: nothing is switched off, and everything asks to be checked.</summary>
        Maybe = 2,
    }

    [GeneratedRegex(@"[^.;!?\n\r\u2022]+", RegexOptions.CultureInvariant)]
    private static partial Regex SentenceRegex();

    /// <summary>
    /// "Has a lactose intolerance, does not eat nuts and is vegetarian" as three statements: a part
    /// after a comma or "and" stands alone when it says something of its own, else it goes on
    /// with the one before ("no nuts, milk and eggs").
    /// </summary>
    private List<Part> Parts(string sentence)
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
        var parts = new List<Part>();
        foreach (var (start, end) in cuts.Zip(cuts.Skip(1)))
        {
            if (!PersonVocabulary.WordRegex().IsMatch(sentence[start..end]))
            {
                continue;
            }

            var part = PartOf(sentence, start, end);
            if (parts is [.., { Said.OnlyVerb: true } verb])
            {
                part = WithVerb(sentence, parts, verb, part);
            }

            // "Can nuts and fish eat", as German puts it: one sentence with its verb at the end.
            if (parts is [.., { Said.LacksVerb: true } open] && part.Said.IsVerbOfModal)
            {
                parts.RemoveAt(parts.Count - 1);
                part = PartOf(sentence, open.Start, end);
            }

            // "Milk, but nuts not", "nuts, but does not eat them", "nuts, but reacts badly": what names nothing means what came before.
            while (part.Said.Objects && parts is [.., { Said.Affirms: true } last])
            {
                parts.RemoveAt(parts.Count - 1);
                part = PartOf(sentence, last.Start, end) with { Not = SharedNot.Maybe };
            }

            parts.Add(part);
        }

        ShareNegatives(sentence, parts);
        ShareLimits(sentence, parts);
        return parts;
    }

    /// <summary>"Eats but no nuts": the verb alone goes with the words behind it, unless that made them milder.</summary>
    private Part WithVerb(string sentence, List<Part> parts, Part verb, Part part)
    {
        var both = PartOf(sentence, verb.Start, part.End);
        // "Tolerates nuts, reacts badly and eats no fish": the reaction is not about the fish.
        if ((both.Said.Affirms && !part.Said.Affirms) || (verb.Said.Talk.Contains(Talk.Reacts) && part.Said.OwnVerb))
        {
            return part;
        }

        parts.RemoveAt(parts.Count - 1);
        if (verb.Said.Talk.Contains(Talk.Reacts) && parts is [.., { Said.Affirms: true } before])
        {
            parts[^1] = before with { Not = SharedNot.Maybe, Around = Trimmed(sentence, before.Start, part.End) };
        }

        return both;
    }

    /// <summary>"Hardly tolerates nuts and eats fish": the word at its start may count for what follows, and so may a guessed name.</summary>
    private static void ShareLimits(string sentence, List<Part> parts)
    {
        var from = parts.FindIndex(p => p.Said.HasVoice && !p.Said.Negative && p.Not == SharedNot.None && (p.Said.NameGuessed || p.Said.Unknown.Count > 0));
        for (var i = from + 1; from >= 0 && i < parts.Count; i++)
        {
            if (parts[i].Said.Affirms && parts[i].Not == SharedNot.None)
            {
                parts[i] = parts[i] with { Not = SharedNot.Maybe, Around = Trimmed(sentence, parts[from].Start, parts[i].End) };
            }
        }
    }

    private Part PartOf(string sentence, int start, int end)
    {
        var text = Trimmed(sentence, start, end);
        return new Part(start, end, text, Listen(text), SharedNot.None, text);
    }

    private static string Trimmed(string sentence, int start, int end) => sentence[start..end].Trim(' ', ',', '-', ':');

    /// <summary>
    /// A part without a verb of its own hangs on its neighbour's, so a "not" in one of them may count for
    /// the other. Reading it only where it stands would switch an allergy off.
    /// </summary>
    private void ShareNegatives(string sentence, List<Part> parts)
    {
        for (var i = 1; i < parts.Count; i++)
        {
            var (before, part) = (parts[i - 1], parts[i]);
            if (part.Said.TrailingNegative || part.Said.OnlyUnknown)
            {
                for (var j = i - 1; j >= 0 && parts[j].Said.Affirms; j--)
                {
                    var oneList = j == i - 1 && IsPlainAnd(part.Text) && part.Said.Unknown.Count == 0
                        && !part.Said.Talk.Contains(Talk.Dislike) && !parts[j].Said.SpeaksBehindName;
                    parts[j] = parts[j] with { Not = oneList ? SharedNot.Yes : SharedNot.Maybe, Around = Trimmed(sentence, parts[j].Start, part.End) };
                    if (parts[j].Said.OwnVerb)
                    {
                        break;
                    }
                }
            }
            // "May not drink milk and eat nuts".
            else if (part.Said is { Affirms: true, OwnVerb: false } && (before.Said.Negative || before.Not != SharedNot.None))
            {
                parts[i] = part with { Not = SharedNot.Maybe, Around = Trimmed(sentence, before.Start, part.End) };
            }
        }
    }

    private bool IsPlainAnd(string part) =>
        PersonVocabulary.WordRegex().Match(part) is var first && PersonVocabulary.Fold(first.Value) is var key && _words.Joins(key) && !_words.Contrasts(key);

    /// <summary>Where a new statement could start: behind a comma, or at a word like "and".</summary>
    private IEnumerable<int> Seams(string sentence) =>
        sentence.Index().Where(c => c.Item == ',').Select(c => c.Index + 1)
            .Concat(PersonVocabulary.WordRegex().Matches(sentence).Where(m => m.Index > 0 && _words.Joins(PersonVocabulary.Fold(m.Value))).Select(m => m.Index))
            .Order();

    private bool SaysSomething(string part) => PersonVocabulary.Key(part).Split(' ').Any(w =>
        _words.TalkOf(w) is Talk.Verb or Talk.Negative or Talk.Tolerate or Talk.Positive or Talk.Modal or Talk.Dislike or Talk.Allergy or Talk.Avoid or Talk.Reacts
        || _words.IsIllness(w)
        || _words.AllergyStems(w).Any(s => Named(s) is not null)
        || _words.FreeStems(w).Any(s => Named(s) is not null));

    /// <summary>One statement in its sentence.</summary>
    /// <param name="Start">Where it starts.</param>
    /// <param name="End">Where it ends.</param>
    /// <param name="Text">Its words.</param>
    /// <param name="Said">What they say.</param>
    /// <param name="Not">Whether a neighbour's "not" counts here.</param>
    /// <param name="Around">Its words with those of that neighbour.</param>
    private sealed record Part(int Start, int End, string Text, Said Said, SharedNot Not, string Around);

    private readonly record struct Token(int Start, int Length, string Key)
    {
        public int End => Start + Length;
    }

    /// <summary>What a statement said so far.</summary>
    private sealed class Said
    {
        private int _speaksAt = -1;
        private int? _voiceAt;

        public List<(PersonTerm Term, string Quote)> Named { get; } = [];

        public List<(TraitLead Lead, string Quote)> Leads { get; } = [];

        public HashSet<Talk> Talk { get; } = [];

        public bool Free { get; set; }

        public string? Name { get; set; }

        /// <summary>Whether the name is only an unknown word at the start; it could be a "hardly" the app does not know.</summary>
        public bool NameGuessed { get; set; }

        /// <summary>Whether it names an illness.</summary>
        public bool Illness { get; set; }

        /// <summary>The words nobody knows, and the known ones that limit what is said.</summary>
        public List<string> Unknown { get; } = [];

        /// <summary>How many foods, allergies and unknown words were heard.</summary>
        public int Count => Named.Count + Leads.Count + Unknown.Count;

        /// <summary>The first word that names something, known or not.</summary>
        public int? NamedAt { get; private set; }

        /// <summary>The first "not".</summary>
        public int? NegativeAt { get; private set; }

        /// <summary>Whether it has a verb of its own, so it needs no neighbour's.</summary>
        public bool OwnVerb { get; private set; }

        /// <summary>Whether something in it says no.</summary>
        public bool Negative => Has(Words.Talk.Negative) || Has(Words.Talk.Avoid);

        /// <summary>Whether it holds a word that can speak for a food ("eats", "may", "likes").</summary>
        public bool HasVoice => _voiceAt is not null;

        /// <summary>
        /// Whether, taken alone, it says that something is eaten and tolerated. That needs a word that says so and
        /// stands with the food, and besides it only words known to be harmless there.
        /// </summary>
        public bool Affirms => (Has(Words.Talk.Tolerate) || Has(Words.Talk.Positive) || Has(Words.Talk.Dislike))
            && Governs && Unknown.Count == 0 && !Free && !Illness && !Negative
            && !Has(Words.Talk.Allergy) && !Has(Words.Talk.Reacts) && !Has(Words.Talk.Severe);

        /// <summary>
        /// Whether a "not" in it is about taste alone. With "eats" or "avoids" the "like" can mean "such as"
        /// ("can't eat nuts like almonds"), and a dislike never counts for a verdict.
        /// </summary>
        public bool OnlyTaste => Has(Words.Talk.Dislike) && Governs && Unknown.Count == 0 && !Illness
            && !Talk.Overlaps([Words.Talk.Tolerate, Words.Talk.Positive, Words.Talk.Modal, Words.Talk.Avoid, Words.Talk.Allergy, Words.Talk.Reacts, Words.Talk.Severe]);

        /// <summary>A verb and nothing it could be about ("eats", "has"): the words behind it belong to it.</summary>
        public bool OnlyVerb => Count == 0 && !Negative && (OwnVerb || HasVoice)
            && !Has(Words.Talk.Dislike) && !Has(Words.Talk.Allergy) && !Has(Words.Talk.Severe) && !Has(Words.Talk.Traces);

        /// <summary>"Can nuts": a word like "may" whose verb is still to come.</summary>
        public bool LacksVerb => Has(Words.Talk.Modal) && !Negative && !Free && !Illness
            && !Talk.Overlaps([Words.Talk.Tolerate, Words.Talk.Positive, Words.Talk.Dislike, Words.Talk.Verb, Words.Talk.Allergy, Words.Talk.Reacts, Words.Talk.Severe]);

        /// <summary>"And fish eat": the verb that may belong to a "can" before it.</summary>
        public bool IsVerbOfModal => !OwnVerb && (Has(Words.Talk.Tolerate) || Has(Words.Talk.Positive));

        /// <summary>It names nothing but says no, or that someone is ill: it is about the part before it.</summary>
        public bool Objects => NamedAt is null && (Negative || Has(Words.Talk.Allergy) || Has(Words.Talk.Reacts) || Has(Words.Talk.Severe));

        /// <summary>"Nuts, eats fish" and "nuts, fish he likes": what stands in front of the verb may be a list of its own.</summary>
        private bool Governs => _voiceAt < NamedAt || NamedAt is null || Named.Count + Leads.Count == 1;

        /// <summary>"Can drink milk": the word that speaks for it stands behind it, so the list ends there.</summary>
        public bool SpeaksBehindName => _speaksAt > NamedAt;

        /// <summary>"And eggs not": the "not" follows the food, with no verb that would keep it there.</summary>
        public bool TrailingNegative => NamedAt < NegativeAt && !OwnVerb;

        /// <summary>"But not raw", "eats them only cooked": no food, so its unknown words may limit the one before.</summary>
        public bool OnlyUnknown => Unknown.Count > 0 && Named.Count + Leads.Count == 0;

        private bool Has(Talk talk) => Talk.Contains(talk);

        /// <summary>Notes what the word at <paramref name="i"/> was.</summary>
        public void Place(int i, bool names, Talk? talk, bool leans)
        {
            if (names)
            {
                NamedAt ??= i;
                return;
            }

            if (talk is Words.Talk.Negative or Words.Talk.Avoid)
            {
                NegativeAt ??= i;
            }

            if (talk is Words.Talk.Tolerate or Words.Talk.Positive or Words.Talk.Modal or Words.Talk.Dislike)
            {
                _voiceAt ??= i;
                _speaksAt = i;
            }

            OwnVerb |= !leans && talk is Words.Talk.Verb or Words.Talk.Tolerate or Words.Talk.Positive or Words.Talk.Modal or Words.Talk.Dislike or Words.Talk.Allergy or Words.Talk.Reacts;
        }
    }
}
