using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// "Caviar" names spreads and pearls of anything ("caviar de légumes", "balsamic caviar", "seaweed caviar"), so it is
/// roe only when it stands alone, with words that add nothing, next to a fish or a word for roe, or in front of what
/// it is served on or stirred into ("caviar butter"). Any other caviar
/// gets a spelling no list knows and stays open. departments.json and ingredient_icons.json read it through the twin
/// of this rule, <c>fold_other_caviar</c> in spellings.py. Ingest only.
/// </summary>
internal static partial class OtherCaviars
{
    /// <summary>The spelling of a caviar that is no roe.</summary>
    private const string Other = "kawiar";

    /// <summary>Between two foods ("blinis with caviar"): what stands beyond it does not say which caviar it is.</summary>
    private const string Joining = "and|with|or|on|for|in|to|from|plus|et|avec|ou|sur|pour|en|a|au|aux|und|mit|oder|auf|fuer|zu|zum|zur|aus|dazu|without|sans|ohne";

    /// <summary>"Tartine de caviar", "a jar of caviar": in front of the caviar these join too, behind it they say what it is made of.</summary>
    private const string Of = "of|de|du|d|des|von|vom";

    /// <param name="text">A name or a recipe line.</param>
    /// <param name="keepListed">true = leaves the vegetable caviars alone that traits.json lists with traits of their own.</param>
    public static string Respell(string text, bool keepListed)
    {
        if (!text.Contains("caviar", StringComparison.OrdinalIgnoreCase))
        {
            return text;
        }

        var words = WordRegex().Matches(text);
        return CaviarRegex().Replace(text, m =>
            (keepListed && ListedRegex().Matches(text).Any(l => l.Index <= m.Index && m.Index < l.Index + l.Length)) || IsRoe(text, words, m.Index)
                ? m.Value
                : Other);
    }

    /// <summary>True when the text names a caviar nobody knows: no other food of the line answers for what is in it.</summary>
    public static bool NamesUnknown(string text) => Respell(text, keepListed: true) != text;

    private static bool IsRoe(string text, MatchCollection words, int caviar)
    {
        var at = Enumerable.Range(0, words.Count).First(i => words[i].Index + words[i].Length > caviar);
        var rest = CaviarRegex().Replace(words[at].Value, " ");
        if (!TraitMatcher.Fold(rest).Split(' ', StringSplitOptions.RemoveEmptyEntries).All(w => w == "s" || Fits(w)))
        {
            return false;
        }

        for (var i = at - 1; i >= 0 && IsTied(text, words[i], words[i + 1]) && !BeforeRegex().IsMatch(TraitMatcher.Fold(words[i].Value)); i--)
        {
            if (!Fits(TraitMatcher.Fold(words[i].Value)))
            {
                return false;
            }
        }

        for (var i = at + 1; i < words.Count && IsTied(text, words[i - 1], words[i]) && !BehindRegex().IsMatch(TraitMatcher.Fold(words[i].Value)); i++)
        {
            var word = TraitMatcher.Fold(words[i].Value);
            if (!Fits(word) && !CarrierRegex().IsMatch(word))
            {
                return false;
            }
        }

        return true;
    }

    private static bool Fits(string word) => word.Length == 0 || RoeRegex().IsMatch(word) || AllergenFreeFoods.Embedded.AddsNothingForeign(word);

    /// <summary>Only white space, a hyphen or an apostrophe stands between the words of one name.</summary>
    private static bool IsTied(string text, Match left, Match right) =>
        TieRegex().IsMatch(text[(left.Index + left.Length)..right.Index]);

    [GeneratedRegex("caviar", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CaviarRegex();

    [GeneratedRegex(@"[\p{L}\p{M}]+", RegexOptions.CultureInvariant)]
    private static partial Regex WordRegex();

    [GeneratedRegex(@"\A(?:\s+|['’\-\u2010\u2011])\z", RegexOptions.CultureInvariant)]
    private static partial Regex TieRegex();

    [GeneratedRegex(@"\b(?:(?:aubergines?|eggplant)[\s-]+caviar|caviar[\s-]+d['’\s]\s*aubergine|caviar[\s-]+de[\s-]+(?:poivron|tomate|champignon))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ListedRegex();

    [GeneratedRegex($@"\A(?:{Joining}|{Of})\z", RegexOptions.CultureInvariant)]
    private static partial Regex BeforeRegex();

    [GeneratedRegex($@"\A(?:{Joining})\z", RegexOptions.CultureInvariant)]
    private static partial Regex BehindRegex();

    /// <summary>What real caviar gives its name to; in front of it any other word still says what the caviar is made of.</summary>
    [GeneratedRegex(
        @"\A(?:butter|sauces?|cream|creme|dip|spread|dressing|mayo|mayonnaise|pasta|spaghetti|linguine|tagliatelle|tagliolini|noodles?|risotto"
        + @"|toasts?|canapes?|blinis?|sandwich(?:es)?|eggs?|omelettes?|potato(?:es)?|pizza|tartlets?|tartelettes?)\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex CarrierRegex();

    /// <summary>A fish whose roe is sold as caviar, a sort, a colour or an origin of it.</summary>
    [GeneratedRegex(
        @"\A(?:fish|fisch|poissons?|salmon|saumon|lachs|trout|truites?|forellen?|sturgeon|esturgeon|stoer|lump|lumpfish|lompe|capelin|herring|hareng|herings?|cod|cabillaud|carp|carpe|pike|brochet|whitefish"
        + "|roe|rogen|oeufs?|ufs?|keta|ikura|tobiko|masago"
        + "|beluga|os+[ei]tra|oscietra|oscietre|sevruga|baeri|baerii|kaluga|amur|malossol|imperial|royal"
        + "|black|red|golden|noirs?|rouges?|schwarze?r?|roter?|deutscher?|echter?|german|danish|russian|iranian|french|italian|aquitaine"
        + @"|cans?|tins?|jars?|canned|tinned|pickled)\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex RoeRegex();
}
