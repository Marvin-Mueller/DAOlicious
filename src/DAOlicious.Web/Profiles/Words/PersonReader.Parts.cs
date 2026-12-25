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
            // "Milk, but nuts not" and "nuts, but does not eat them": a "no" to nothing means what came before.
            while (part.Said is { NamedAt: null, NegativeAt: not null } && parts is [.., { Said.SpeaksFor: true } last])
            {
                parts.RemoveAt(parts.Count - 1);
                part = PartOf(sentence, last.Start, end) with { Not = SharedNot.Maybe };
            }

            parts.Add(part);
        }

        ShareNegatives(sentence, parts);
        return parts;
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
                for (var j = i - 1; j >= 0 && parts[j].Said.SpeaksFor; j--)
                {
                    var oneList = j == i - 1 && IsPlainAnd(part.Text) && part.Said.Unknown == 0
                        && !part.Said.Talk.Contains(Talk.Dislike) && !parts[j].Said.SpeaksBehindName;
                    parts[j] = parts[j] with { Not = oneList ? SharedNot.Yes : SharedNot.Maybe, Around = Trimmed(sentence, parts[j].Start, part.End) };
                    if (parts[j].Said.OwnVerb)
                    {
                        break;
                    }
                }
            }
            // "May not drink milk and eat nuts".
            else if (part.Said is { SpeaksFor: true, OwnVerb: false } && (before.Said.Talk.Contains(Talk.Negative) || before.Not != SharedNot.None))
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
        _words.TalkOf(w) is Talk.Verb or Talk.Negative or Talk.Tolerate or Talk.Positive or Talk.Dislike or Talk.Allergy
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

    private readonly record struct Token(int Start, int Length, string Key);

    /// <summary>What a statement said so far.</summary>
    private sealed class Said
    {
        private int _speaksAt = -1;

        public List<(PersonTerm Term, string Quote)> Named { get; } = [];

        public List<(TraitLead Lead, string Quote)> Leads { get; } = [];

        public HashSet<Talk> Talk { get; } = [];

        public bool Free { get; set; }

        public string? Name { get; set; }

        public int Unknown { get; set; }

        /// <summary>How many foods, allergies and unknown words were heard.</summary>
        public int Count => Named.Count + Leads.Count + Unknown;

        /// <summary>The first word that names something, known or not.</summary>
        public int? NamedAt { get; private set; }

        /// <summary>The first "not".</summary>
        public int? NegativeAt { get; private set; }

        /// <summary>Whether it has a verb of its own, so it needs no neighbour's.</summary>
        public bool OwnVerb { get; private set; }

        /// <summary>Whether, taken alone, it says that something is eaten and tolerated.</summary>
        public bool SpeaksFor => Unknown == 0 && !Free && _speaksAt >= 0 && !Talk.Contains(Words.Talk.Negative) && !Talk.Contains(Words.Talk.Allergy);

        /// <summary>"Can drink milk": the word that speaks for it stands behind it, so the list ends there.</summary>
        public bool SpeaksBehindName => _speaksAt > NamedAt;

        /// <summary>"And eggs not": the "not" follows the food, with no verb that would keep it there.</summary>
        public bool TrailingNegative => NamedAt < NegativeAt && !OwnVerb;

        /// <summary>"But not raw", "eats them only cooked": no food, so its unknown words may limit the one before.</summary>
        public bool OnlyUnknown => Unknown > 0 && Named.Count + Leads.Count == 0;

        /// <summary>Notes what the word at <paramref name="i"/> was.</summary>
        public void Place(int i, bool names, Talk? talk, bool leans)
        {
            if (names)
            {
                NamedAt ??= i;
                return;
            }

            if (talk is Words.Talk.Negative)
            {
                NegativeAt ??= i;
            }

            if (talk is Words.Talk.Tolerate or Words.Talk.Positive or Words.Talk.Dislike)
            {
                _speaksAt = i;
            }

            OwnVerb |= !leans && talk is Words.Talk.Verb or Words.Talk.Tolerate or Words.Talk.Positive or Words.Talk.Dislike or Words.Talk.Allergy;
        }
    }
}
