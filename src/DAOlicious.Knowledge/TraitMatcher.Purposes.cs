using System.Text.Json;
using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Where a purpose ends: "Pouletbrust zum Anbraten mit Speck" is for frying, and the bacon behind it is a food
/// of the line. The parser does the same for the name (<c>ingest/daolicious_ingest/purposes.py</c>); both read
/// their words from its <c>purposes.json</c>.
/// </summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// The rules are interpreted, not generated: a generated method for word lists this long takes tens of MB of
    /// the server's memory when it is compiled (ADR 0009).
    /// </summary>
    private static class Purposes
    {
        private const string End = @"(?![\w-])";
        private const string Article = "(?:der|des|die|den|dem|das)";

        private static readonly Dictionary<string, JsonElement> Words =
            JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(EmbeddedData.Read("purposes.json"))!;

        private static readonly string Purpose =
            $@"(?!voressen)(?:(?:{Any("verb_adverbs")}\s+)*{Any("verb_prefixes")}?{Any("verbs")}{End}|{Any("nouns")}{End})";

        private static readonly string Place = Any("vessels", "places") + End;

        private static readonly Regex Joiner =
            Rule($@"\s(?:(?<mit>mit)|(?<or>{Any("or")})|{Any("and")})\s+(?=\S)");

        private static readonly Regex Amount = AtStart(@"(?:ca\.?\s*)?[\d½¼¾⅓⅔⅛]");

        /// <summary>"zum Braten und Backen", "zum Einfetten und für die Form".</summary>
        private static readonly Regex NewPurpose = AtStart($"{Purpose}|{Any("more")}{End}");

        /// <summary>"und das Blech", "und des Blechs". A bare "Teig" is a food, only "den Teig" is a place.</summary>
        private static readonly Regex NextPlace =
            AtStart($@"{Article}\s+{Place}|{Any("vessels")}{End}|(?:der|des)\s+[\w-]+");

        private static readonly Regex NextDish = AtStart($@"(?:\w+en\s+)?{Any("dishes")}{End}");

        private static readonly Regex NotADish = AtStart($@"{Purpose}|\w+(?:en|ern|eln|ung){End}");

        /// <summary>
        /// "zum Bestreichen mit dem Pinsel", "zum Schlagen mit 35 % Fett". Never by the unit alone: "mit 5 cm
        /// Ingwer" and "mit 40 % Rum" are foods.
        /// </summary>
        private static readonly Regex ToolOrMeasure = AtStart(
            $@"(?:{Any("tool_adjectives")}\s+)*{Any("tools")}{End}"
            + @"|(?:(?:ca|mind|min|max)\.?\s*|(?:mindestens|h(?:ö|oe)chstens|etwa|rund)\s+)?\d[\d.,/-]*\s*"
            + Any("measures"));

        private static readonly Regex Describing = AtStart(Any("describing") + End);

        private static readonly Regex Replaced = Rule($@"(?<!\w){Any("replaced")}{End}");

        /// <summary>
        /// "zum Beträufeln von Avocado und Lachs", "zum Bestreichen der Brötchen und Croissants". What follows a
        /// place or stands in it is no such list: "der Form und Mehl", "in der Pfanne und Speck".
        /// </summary>
        private static readonly Regex Listed = Rule(
            $@"(?<!\w){Any("listed")}(?!\w)|(?<!\b(?:in|auf|aus|an|bei|über|vor|nach|unter))\s{Article}\s+(?!(?:\w+en\s+)?{Place})");

        /// <summary>"zum Beispiel", "zum Teil" and "zur Hälfte" say nothing of what the food is for.</summary>
        private static readonly Regex Start = AtStart(@"zu[mr]\s+(?!(?:beispiel|teil|h(?:ä|ae)lfte)\b)(?=\w)");

        /// <summary>
        /// Where the aside at <paramref name="start"/> ends: at <paramref name="end"/>, or at the word in front of
        /// that joins another food to a purpose.
        /// </summary>
        public static int EndOf(string text, int start, int end)
        {
            if (Start.Match(text, start) is not { Success: true } purpose)
            {
                return end;
            }

            var position = purpose.Index + purpose.Length;
            var context = position;
            var forADish = !NotADish.IsMatch(text, position);
            while (Joiner.Match(text, position) is { Success: true } joiner && joiner.Index < end)
            {
                var rest = joiner.Index + joiner.Length;
                var said = text[context..joiner.Index];
                var goesOn = GoesOn(text, joiner, said, forADish);
                if (goesOn is null)
                {
                    return joiner.Index;
                }

                if (!joiner.Groups["mit"].Success && NewPurpose.IsMatch(text, rest))
                {
                    (context, forADish) = (rest, false);
                }

                position = goesOn.Value;
            }

            return end;
        }

        /// <summary>Where the words behind a joiner end that belong to the purpose; null = they are a food of the line.</summary>
        private static int? GoesOn(string text, Match joiner, string said, bool forADish)
        {
            var rest = joiner.Index + joiner.Length;
            var replaced = Replaced.IsMatch(said);
            var listed = replaced || Listed.IsMatch(said);
            if (joiner.Groups["mit"].Success)
            {
                return EndOfMatch(ToolOrMeasure, text, rest) ?? (listed ? EndOfMatch(Describing, text, rest) : null);
            }

            if (replaced && joiner.Groups["or"].Success)
            {
                return rest;
            }

            if (Amount.IsMatch(text, rest))
            {
                return null;
            }

            return EndOfMatch(NewPurpose, text, rest)
                ?? EndOfMatch(NextPlace, text, rest)
                ?? (forADish ? EndOfMatch(NextDish, text, rest) : null)
                ?? (listed ? rest : null);
        }

        private static int? EndOfMatch(Regex rule, string text, int start) =>
            rule.Match(text, start) is { Success: true } match ? match.Index + match.Length : null;

        private static string Any(params string[] lists)
        {
            var words = string.Join('|', lists.SelectMany(name => Words[name].EnumerateArray()).Select(word => word.GetString()));
            return $"(?:{SpellingRegex().Replace(words, m => m.Value switch
            {
                "ä" => "(?:ä|ae)",
                "ö" => "(?:ö|oe)",
                "ü" => "(?:ü|ue)",
                "ø" => "[øØ]",
                "ß" => "(?:ß|ss)",
                " ?" => @"\s*",
                _ => @"\s+",
            })})";
        }

        private static Regex AtStart(string pattern) => Rule($@"\G(?:{pattern})");

        private static Regex Rule(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    [GeneratedRegex(" [?]|[äöüøß ]", RegexOptions.CultureInvariant)]
    private static partial Regex SpellingRegex();

    /// <summary>
    /// An aside to the next comma or parenthesis ("statt 1,5 dl Milch" goes on behind its comma), or an exclusion.
    /// </summary>
    [GeneratedRegex(AsideWord + @"(?:[^,()]|(?<=\d),(?=\d))*|" + ExclusionPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AsideRegex();
}
