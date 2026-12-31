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
        private const string Article = "(?:der|des|die|den|dem|das|ein(?:e[mnrs]?)?)";

        /// <summary>An adjective, but no verb: "zum gegrillten Fleisch", not "zum Confieren Fleisch".</summary>
        private const string Adjective = @"(?!\w+ieren)\w+en\s+";

        /// <summary>
        /// An adjective no word list has to know: "zum geräucherten Saibling", "zum frischen Lachs". Only these forms,
        /// because "zum Schwenken Butter" names a purpose and a food.
        /// </summary>
        private const string SureAdjective =
            @"(?:(?:\w*ge\w{2,}(?:ten|enen)|\w+ierten|(?:frisch|jung|klein|gro(?:ß|ss)|ganz|roh|kalt|warm|lauwarm|hei(?:ß|ss)|fein|zart|wei(?:ß|ss)|rot|grün)en)\s+)";

        /// <summary>One food with its adjectives: "der kleinen Brötchen".</summary>
        private const string ListedWords = @"\s*(?:(?-i:[a-zäöü])\w*e[nrs]\s+)*[\w-]+";

        private static readonly Dictionary<string, JsonElement> Words =
            JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(EmbeddedData.Read("purposes.json"))!;

        private static readonly string Purpose =
            $@"(?!voressen)(?:(?:{Any("verb_adverbs")}\s+)*{Any("verb_prefixes")}?{Any("verbs")}{End}|{Any("nouns")}{End})";

        private static readonly string Place = Any("vessels", "surfaces", "parts_of_a_dish", "dishes_as_place") + End;

        /// <summary>Behind a bare article only these are places: "zum Servieren die Rahmsauce" names a food.</summary>
        private static readonly string BarePlace = Any("vessels", "surfaces", "parts_of_a_dish") + End;

        private static readonly string Dish = $"(?:{Adjective})?{Any("dishes")}{End}";

        private static readonly string Tool = $@"(?:{Any("tool_adjectives")}\s+)*{Any("tools")}{End}";

        /// <summary>"Streifen", "Scheiben von 2 cm". Behind "Scheiben vom Speck" the bacon is a food.</summary>
        private static readonly string Shape =
            $@"{Any("shapes")}{End}(?:\s+{Any("sizes")})?(?!\s+vo[nm]\s+(?!hand\b))";

        /// <summary>"in der Pfanne", "bei starker Hitze", "in Streifen von 2 cm". Never "in der Sauce": that is a food.</summary>
        private static readonly string InAPlace =
            $@"(?:in|im|ins|auf|aus|an|am|bei|über|vor|unter)\s+(?:{Tool}"
            + $@"|(?:{Article}\s+)?(?:\w+en\s+)?(?:{Any("vessels", "surfaces", "served_in")}{End}|{Shape}))";

        /// <summary>"für 4 Personen", "je 100 g", "als Beilage".</summary>
        private static readonly string Served =
            $@"(?:{Any("servings")}|als\s+(?:{Article}\s+)?(?:\w+en?r?\s+)?{Any("roles")}{End})";

        private static readonly string State =
            $@"(?:{Any("verb_adverbs")}\s+)*{Any("states")}{End}";

        private static readonly string ReplacedWord = Any("replaced") + End;

        /// <summary>
        /// "von Avocado und Lachs", "der Brötchen und Croissants", "für Fleisch und Fisch". What follows a place or
        /// stands in it is no such list ("der Form und Mehl", "in der Pfanne und Speck"), nor what follows a size
        /// ("in Streifen von 2 cm und Butter").
        /// </summary>
        private static readonly string List =
            $@"(?:(?!{Any("sizes")}){Any("listed")}{End}|(?:(?:der(?!\s+reihe\s+nach{End})|des|eine[rs])|(?!{Any("servings")})f(?:ü|ue)r(?!\s+\d)(?:\s+{Article})?)\s+(?!(?:{Article}\s+)?(?:\w+en\s+)?{Place}))";

        private static readonly string Describing = $@"(?:{Any("or", "and")}\s+ohne\s+)?{Any("describing")}{End}";

        /// <summary>
        /// The words of a purpose in front of a joiner. Anything else may be a food and stays in the line: "zum
        /// Marinieren in Sojasauce und 2 EL Honig", "zum Braten z.B. Erdnussöl und 20 g Butter".
        /// </summary>
        private static readonly string MoreOfIt =
            $@"(?:\s+(?:{ReplacedWord}.*|der\s+reihe\s+nach{End}|{List}{ListedWords}|{InAPlace}|{State}"
            + $@"|(?:f(?:ü|ue)r\s+{Article}|der|des|eine[rs])\s+(?:\w+en\s+)?{Place}|{Article}\s+(?:\w+en\s+)?{BarePlace}"
            + $"|{Any("times")}|{Served}"
            + $@"|(?:je\s+)?(?:nach|vor)\s+(?:dem\s+)?{Purpose}|f(?:ü|ue)rs\s+[\w-]+|(?:je\s+)?nach\s+(?!{Any("with", "or", "and")}\s)(?:[\w-]+\s+art{End}|[\w-]+)"
            + $@"|wie\s+(?:gewohnt|(?:ü|ue)blich|immer){End})"
            + $@"|\s*/\s*{Purpose})*";

        private static readonly Regex RestOfPurpose = AtStart(MoreOfIt);

        private static readonly Regex WhatFor = AtStart(
            $@"\s*(?:{Article}\s+(?:\w+en\s+)?{Place}|(?:{Article}\s+)?(?:{Purpose}|{Dish}|{SureAdjective}*[\w-]+)){MoreOfIt}");

        private static readonly Regex RestOfList = AtStart(ListedWords + MoreOfIt);

        private static readonly Regex Everything = AtStart(".*");

        /// <summary>
        /// A slash, a dash, a colon and a full stop end the purpose like a comma, not in "zum Braten/Backen" and
        /// "und/oder".
        /// </summary>
        private static readonly Regex Segment = AtStart(
            $@"(?:[^,;:/.()\s]|(?<=\d)[,/](?=\d)|/(?=\s*{Purpose})|(?<=\sund\s?)/(?=\s?oder\s)"
            + @"|(?<!\w\w\w\w)\.|(?<=evtl|inkl|bspw|mind)\.|\.(?!\s)|\s(?!\s*[-\u2013\u2014]\s))*");

        /// <summary>"ohne Fett und mit Butter": the "mit" says what the butter is.</summary>
        private static readonly Regex Joiner =
            Rule($@"\s(?:(?<with>(?:{Any("or", "and")}\s+)?{Any("with")})|(?<or>{Any("or")})|(?<plus>{Any("plus")})|{Any("and")})\s+(?=\S)");

        private static readonly Regex Amount = AtStart(@"(?:ca\.?\s*)?[\d½¼¾⅓⅔⅛]");

        /// <summary>"zum Braten und Backen", "und etwas mehr".</summary>
        private static readonly Regex NewPurpose = AtStart($"{Purpose}|{Any("more")}{End}");

        /// <summary>"zum Einfetten und für die Form".</summary>
        private static readonly Regex PurposeWord = AtStart(Any("purpose_words") + End);

        private static readonly Regex PurposeBehind = AtStart($@"\s*{Any("purpose_words")}{End}");

        /// <summary>
        /// "und das Blech", "und in die Pfanne". A bare "Teig" and "die Sojasauce" are foods, "den Teig" and "die
        /// Sauce" are places.
        /// </summary>
        private static readonly Regex NextPlace = AtStart(
            $@"{Article}\s+{BarePlace}|{Any("vessels")}{End}|{Shape}|{InAPlace}");

        private static readonly Regex EndsInAPlace = Rule($@"\s{InAPlace}\s*\z");

        /// <summary>"im Glas oder Becher und Butter". "und ein Glas Oliven" goes on with a food.</summary>
        private static readonly Regex NextServedIn = AtStart(
            $@"{Any("served_in")}{End}(?=\s*(?:\z|[,;()])|\s{Any("or", "and", "plus", "with")}\s)");

        /// <summary>"zum Einfetten der Form und der Brötchen".</summary>
        private static readonly Regex Genitive = Rule(@"(?<!\w)(?:der|des|eine[rs])\s+[\w-]+");

        private static readonly Regex NextGenitive = AtStart(@"(?:der|des|eine[rs])\s+[\w-]+");

        private static readonly Regex NextState = AtStart($"{State}|{Any("free_words")}{End}");

        private static readonly Regex NextServed = AtStart(Served);

        private static readonly Regex EndsWithCount = Rule(@"(?<!\w)(?<for>f(?:ü|ue)r\s+)\d+\s*\z");

        /// <summary>
        /// "zum Braten und Backen gut geeignet", "und Garnieren grob gehackt": nothing but a state is left. Asked word
        /// by word: in one repeated group a word like "kräftig" fits twice, and each more of them doubles the time.
        /// </summary>
        private static readonly Regex WordOfAState = AtStart(
            $"(?:{Any("verb_adverbs", "states", "free_words", "minced_states", "left_at_the_end")}"
            + @"|(?-i:[a-zäöü])\w*(?:ge\w+t|iert|ig|lich)|und|oder)\z");

        private static readonly Regex NextDish = AtStart(Dish);

        /// <summary>"zum Hähnchen" is a dish, though it ends like a verb.</summary>
        private static readonly Regex NotADish = AtStart($@"{Purpose}|(?!{Dish})\w+(?:en|ern|eln|ung){End}");

        /// <summary>
        /// "zum Bestreichen mit dem Pinsel", "zum Schlagen mit 35 % Fett". Never by the unit alone: "mit 5 cm
        /// Ingwer" and "mit 40 % Rum" are foods.
        /// </summary>
        private static readonly Regex ToolOrMeasure = AtStart(
            Tool + @"|(?:(?:ca|mind|min|max)\.?\s*|(?:mindestens|h(?:ö|oe)chstens|etwa|rund)\s+)?\d[\d.,/-]*\s*"
            + Any("measures"));

        /// <summary>"mit Haut", "mit und ohne Haut".</summary>
        private static readonly Regex NextDescribing = AtStart(Describing);

        /// <summary>Fat or herbs may be a food, so they only describe within a list.</summary>
        private static readonly Regex NextDescribingInAList = AtStart(Any("describing", "describing_in_a_list") + End);

        private static readonly Regex Described = Rule($@"\smit\s+{Describing}(?:\s+(?:und|oder)\s+{Describing})*\s*$");

        private const string Without = $@"(?:(?:auch|ganz)\s+)?ohne{End}";

        /// <summary>"mit und ohne Nüsse", "und ohne Butter" name what may be missing, no food that joins.</summary>
        private static readonly Regex NextOrWithout = AtStart($@"{Any("or", "and")}\s+{Without}");

        private static readonly Regex NextWithout = AtStart(Without);

        private static readonly Regex Replaced = Rule($@"(?<!\w){ReplacedWord}");

        private static readonly Regex Listed = Rule(
            $@"(?<!\w){Any("examples")}(?!\w)|(?<!\b(?:in|auf|aus|an|bei|über|vor|nach|unter))(?:^|\s){List}");

        /// <summary>"zum Beispiel", "zum Teil" and "zur Hälfte" say nothing of what the food is for.</summary>
        private static readonly Regex Start = AtStart(@"zu[mr]\s+(?!(?:beispiel|teil|h(?:ä|ae)lfte)\b)(?=\w)");

        /// <summary>"zum Braten: keine Butter", "zum Grillen wie Fisch": the food named there is not in the line.</summary>
        private static readonly Regex NoFood = AtStart(
            @"\s*(?:(?:kein(?:e[mnrs]?)?|nicht|ohne|wie|typ|statt|anstatt)(?!\w)|" + FreeWord + @"(?:\s+" + FreeWord + @")*\s*(?:$|[,;:()]))");

        /// <summary>Alone it says something of the food in front, or of nothing: "Butter zum Braten: vegan".</summary>
        private const string FreeWord = @"(?:\w*frei|vegan|vegetarisch|pflanzlich)(?:e[mnrs]?)?";

        /// <summary>
        /// Where the aside at <paramref name="start"/> ends when another food joins a purpose: at the word that joins
        /// it, or at the first word that is not known to belong to the purpose. Otherwise at <paramref name="end"/>.
        /// "NewFood" when no word joins that food, so that the text needs one: a "vegan" of the food behind the purpose
        /// must not free the food in front ("Butter zum Braten vegane Margarine").
        /// A bare "und" behind "von Hand" or "vom Metzger" may name a food, too, and no word list tells them all. So
        /// when another food joins later, the purpose already ends there.
        /// </summary>
        public static (int At, bool NewFood) EndOf(string text, int start, int end)
        {
            if (Start.Match(text, start) is not { Success: true } purpose)
            {
                return (end, false);
            }

            var position = purpose.Index + purpose.Length;
            var context = position;
            var segmentEnd = Math.Min(end, EndOfMatch(Segment, text, position) ?? position);
            var forADish = !NotADish.IsMatch(text, position);
            var known = WhatFor;
            int? firstOtherWord = null;
            int? maybeAFood = null;
            while (Joiner.Match(text, position) is { Success: true } joiner && joiner.Index < segmentEnd)
            {
                firstOtherWord ??= FirstOtherWord(known, text, position, joiner.Index);
                var rest = joiner.Index + joiner.Length;
                if (GoesOn(text, joiner, text[context..joiner.Index], forADish) is not { } goesOn)
                {
                    var at = Math.Min(firstOtherWord ?? joiner.Index, maybeAFood ?? joiner.Index);
                    return (at, at == firstOtherWord);
                }

                if (!joiner.Groups["with"].Success && (NewPurpose.IsMatch(text, rest) || PurposeWord.IsMatch(text, rest)))
                {
                    (context, forADish) = (rest, false);
                }

                (position, known) = (goesOn.End, goesOn.Known);
                if (position > segmentEnd)
                {
                    // The dot of "für 4 Pers." ended the segment, but not the line.
                    segmentEnd = Math.Min(end, EndOfMatch(Segment, text, position) ?? position);
                }

                maybeAFood ??= goesOn.OnlyListed ? joiner.Index : null;
            }

            // "und Scheiben Speck" and "zum Servieren Butter" end the line with a food. Not in a list: "ohne Nüsse und
            // ohne Soja" adds no soy.
            if ((known == RestOfPurpose || known == WhatFor)
                && FirstOtherWord(known, text, position, segmentEnd) is { } food
                && !OnlyStates(text[food..segmentEnd]))
            {
                if (NoFood.IsMatch(text, food))
                {
                    return (end, false);
                }

                // Not in front of a new purpose: what follows it would be cut off as its aside.
                return maybeAFood > context && maybeAFood < food ? (maybeAFood.Value, false) : (food, true);
            }

            // "zum Servieren: Butter", but "zum Braten: für den Fisch"
            return segmentEnd < end && text[segmentEnd] is ':' or ';' && !NoFood.IsMatch(text, segmentEnd + 1)
                && !PurposeBehind.IsMatch(text, segmentEnd + 1)
                ? (segmentEnd + 1, true)
                : (end, false);
        }

        private static bool OnlyStates(string text) =>
            text.Replace('&', ' ')
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .All(WordOfAState.IsMatch);

        private static int? FirstOtherWord(Regex known, string text, int start, int end)
        {
            if (start >= end)
            {
                return null;
            }

            var words = text[start..end];
            var read = known.Match(words).Length;
            return string.IsNullOrWhiteSpace(words[read..]) ? null : start + read;
        }

        /// <summary>
        /// Where the words behind a joiner end that belong to the purpose, and what may follow them; null = they are
        /// a food of the line. "OnlyListed" when nothing but the list in front speaks for the purpose: "von Avocado
        /// und Lachs".
        /// </summary>
        private static (int End, Regex Known, bool OnlyListed)? GoesOn(string text, Match joiner, string said, bool forADish)
        {
            var rest = joiner.Index + joiner.Length;
            var replaced = Replaced.IsMatch(said);
            var listed = replaced || Listed.IsMatch(said);
            // Never goes on with a list: "zum Fleisch + Crevetten".
            var adds = joiner.Groups["plus"].Success;
            var behindMore = replaced ? Everything : RestOfPurpose;
            var moreOfList = replaced ? Everything : RestOfList;
            return joiner switch
            {
                _ when joiner.Groups["with"].Success =>
                    Next(behindMore, ToolOrMeasure, listed ? NextDescribingInAList : NextDescribing)
                    ?? Next(moreOfList, NextOrWithout),
                _ when replaced && joiner.Groups["or"].Success => (rest, Everything, false),
                _ when Amount.IsMatch(text, rest) => MoreServings(),
                _ => Next(RestOfPurpose, NextServed)
                    ?? Next(WhatFor, PurposeWord)
                    ?? Next(behindMore, NewPurpose, NextPlace, NextState)
                    ?? (!adds && EndsInAPlace.IsMatch(said) ? Next(behindMore, NextServedIn) : null)
                    ?? (!adds && Genitive.IsMatch(said) ? Next(behindMore, NextGenitive) : null)
                    ?? (!adds && forADish ? Next(behindMore, NextDish) : null)
                    ?? (Described.IsMatch(said) ? Next(behindMore, NextDescribing) : null)
                    ?? Next(moreOfList, NextWithout)
                    ?? (listed && !adds ? (rest, moreOfList, !replaced) : null),
            };

            // The second number of "für 4 oder 6 Personen".
            (int End, Regex Known, bool OnlyListed)? MoreServings()
            {
                return joiner.Groups["or"].Success && EndsWithCount.Match(said) is { Success: true } count
                    && EndOfMatch(NextServed, count.Groups["for"].Value + text[rest..], 0) is { } end
                        ? (rest + end - count.Groups["for"].Length, RestOfPurpose, false)
                        : null;
            }

            (int End, Regex Known, bool OnlyListed)? Next(Regex known, params ReadOnlySpan<Regex> rules)
            {
                foreach (var rule in rules)
                {
                    if (EndOfMatch(rule, text, rest) is { } end)
                    {
                        return (end, known, false);
                    }
                }

                return null;
            }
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
}
