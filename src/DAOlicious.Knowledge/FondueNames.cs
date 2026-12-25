using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// One spelling for names that hold the word of a cheese dish or a biscuit, but neither cheese nor biscuit [FON]:
/// a fondue chinoise or bourguignonne is meat cooked in broth or oil, fondue meat and broth are what goes with it,
/// and a spice mix is named after the dish it seasons. Every other name keeps the strict reading of "fondue",
/// "raclette" and "spekulatius": a sauce for fondue chinoise often holds milk.
/// </summary>
internal static partial class FondueNames
{
    /// <summary>What the dishes read as, entries of their own in traits.json; no page writes these words.</summary>
    private const string InBroth = "bruehfonduegericht";
    private const string InOil = "fettfonduegericht";
    private const string OfMeat = "fleischfonduegericht";

    private const string CheeseSpice = "raclettegewuerz";
    private const string BiscuitSpice = "spekulatiusgewuerz";

    private const string FoodEnds = @"(?![\p{L}-])";

    private const string Chinoise = @"(?:fondue[-\s]?(?:(?:à|a)[-\s]la[-\s])?chinoi(?:se|s)|(?:chinesische|asiatische)[sn]?\s(?:fleisch)?fondue)";
    private const string Bourguignonne = @"fondue[-\s]?(?:(?:à|a)[-\s]la[-\s])?(?:bourguignon(?:ne)?|bourgignon(?:ne)?|bourguignone|bourgignone)";

    private const string NamedDish = $"{Chinoise}|{Bourguignonne}|(?:br(?:ü|ue)h|fleisch|fett|(?:ö|oe)l)-?fondue";

    private const string Broth = "(?:br(?:ü|ue)he|bouillon)(?:-?(?:w(?:ü|ue)rfel|pulver|konzentrat|paste))?";

    private const string Animals =
        "rind(?:er|s|fleisch)?|kalb(?:s|fleisch|sfleisch)?|schwein(?:e|efleisch|s)?|lamm(?:fleisch)?|wild(?:fleisch)?|h(?:ä|ae)hnchen(?:fleisch)?|h(?:ü|ue)hner(?:fleisch)?|poulet(?:fleisch)?|puten(?:fleisch)?|truten(?:fleisch)?|gefl(?:ü|ue)gel(?:fleisch)?";

    /// <summary>What a food is bought for is not in it: "Rindfleisch für ein Fondue Chinoise".</summary>
    [GeneratedRegex(
        $@"(?<for>(?<!\p{{L}})f(?:ü|ue)rs?\s(?:[^,():;]*?[^\p{{L}},():;-])?)(?<dish>{NamedDish}){FoodEnds}",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Purpose();

    [GeneratedRegex(
        $@"(?<!\p{{L}})(?:(?:(?:{NamedDish}|fondue|raclette)-?(?<what>fleisch|{Broth})|(?:{NamedDish})\s(?<what>{Broth})){FoodEnds}"
        + $@"|(?:(?<broth>{Chinoise}|br(?:ü|ue)h-?fondue)|(?<oil>{Bourguignonne}|(?:fett|(?:ö|oe)l)-?fondue)|(?<animal>{Animals})-?fondue|(?<meat>fleisch-?fondue)){FoodEnds})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Meal();

    /// <summary>
    /// "Raclette Gewürz" may be two foods, so only a hyphen or one word joins them; "Fondue Chinoise Gewürz" is one.
    /// With more behind it ("Raclettegewürzbutter", "Spekulatius-Gewürzkekse") the dish stays too.
    /// </summary>
    [GeneratedRegex(Spice, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SpiceMix();

    private const string Spice =
        $@"(?<!\p{{L}})(?:(?:(?:k(?:ä|ae)se-?)?(?:fondue|raclette)|(?<biscuit>spekulatius))-?|(?:{NamedDish})[-\s]?)"
        + $@"gew(?:ü|ue)rz(?:e|salz|[-\s]?(?:mischung(?:en)?|zubereitung(?:en)?|pulver))?{FoodEnds}";

    /// <summary>
    /// A sauce in any wording, also as a part of a word: "Saucenpulver", "Knoblauchdip", "Knoblauchcreme". Small
    /// forms ("Sösschen", "Säuceli"), other languages ("Sour Cream", "Salsa") and misspellings ("Créme") count too: a
    /// word that is missing here loses the milk.
    /// </summary>
    private const string SauceWord =
        @"\p{L}*?(?:s(?:au|äu|aeu)[csz]|s(?:oo?|ö|oe)(?:ss?|ß|z)|salsa|tunke|dressing|cream|(?<!\p{L})dip|dip(?:p?s?|p?(?:li|chen))(?!\p{L})"
        + @"|[ck]r[eèéê]m(?:[eèéêa]?(?:s|n|li|chen|lein)?)(?!\p{L}|\s(?:fra(?:i|î)che|double)))\p{L}*";

    [GeneratedRegex($@"(?<!\p{{L}}|(?<!\p{{L}})ohne\s){SauceWord}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Sauce();

    private const string ForTheSauce =
        $@"(?<!\p{{L}})f(?:ü|ue)r(?:s|\s(?:die|den|das|(?:eine?|unsere?|meine?|deine?)n?))?\s(?:\p{{L}}+e[nrs]?\s)?{SauceWord}(?!\p{{L}})";

    /// <summary>
    /// The sauce a spice mix is for: "1 TL Spekulatiusgewürz <b>für die Creme</b>", "<b>Für die Creme</b>: 1 TL
    /// Spekulatiusgewürz". The mix stays a mix there.
    /// </summary>
    [GeneratedRegex(
        $@"(?<=(?:{Spice})[\s,(]{{1,3}}){ForTheSauce}|{ForTheSauce}(?=\s?:)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SeasonedSauce();

    /// <summary>The place to part a mix from its dish: only the parted name keeps the dish.</summary>
    [GeneratedRegex(@"(?<=(?<!\p{L})(?:fondue|raclette|spekulatius))-?(?=gew(?:ü|ue)rz)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DishOfSpice();

    /// <summary>Between a dish and a sauce: the sauce comes with the dish and is not one for it.</summary>
    [GeneratedRegex(@"[,+&/]|(?<!\p{L})(?:mit|und|oder|sowie|samt|plus|inkl(?:usive)?)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Joiner();

    [GeneratedRegex(@"(?<!\p{L})(?:f(?:ü|ue)r|zum?|zur)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MeantFor();

    /// <summary>The first half of a shortened pair with cheese: "Käse- und Fleischfondue".</summary>
    [GeneratedRegex(@"(?<!\p{L})k(?:ä|ae)se\s?(?:[-/&]|und\s|oder\s)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CheeseHalf();

    /// <summary>Words before "für" that name no food: "Zutaten für Fondue Chinoise", "1 kg für …".</summary>
    [GeneratedRegex(
        @"(?<!\p{L})(?!(?:zutat(?:en)?|alles|etwas|bedarf|einkauf|beilagen?|set|gramm|kilo(?:gramm)?|liter|pfund|st(?:ü|ue)ck|pck|p(?:a|ä|ae)ck(?:chen|ung(?:en)?)?|port(?:ion(?:en)?)?|platten?|schalen?|dosen?|b(?:ü|ue)chsen?|personen|ca|circa|etwa|f(?:ü|ue)r|das|die|eine?|und|oder|mit|fondue|chinoise?|bourguignon(?:ne)?)(?!\p{L}))\p{L}{3,}",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FoodWord();

    /// <summary>
    /// Behind it stands what is bought for a dish: "Brot <b>und</b> Zutaten für …", "Tomaten, <b>alles</b> für …". A comma
    /// alone does not part them: "Pouletbrust, dünn geschnitten, für …". A dish word says nothing about what is bought
    /// ("Käsefondue-<b>Topf</b> für …"), the word behind it does ("Fondue<b>käse</b> für …").
    /// </summary>
    [GeneratedRegex(
        @"[+&/]|(?:fondue|raclette)-?|(?<!\p{L})(?:und|oder|sowie|samt|nebst|plus|bzw|u|zutat(?:en)?|alles|allem|etwas|bedarf|einkauf|beilagen?|sets?|platten?|teller|mischung(?:en)?)(?!\p{L})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PartsBought();

    [GeneratedRegex("fondue|raclette|spekulatius", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DishWord();

    /// <summary>
    /// The entry is such a dish. Behind a "für" it only goes when a food stands in front of it (<see cref="TraitMatcher"/>):
    /// "Rindfleisch für Fondue Chinoise" is beef, "Alles fürs Fondue Chinoise" is the dish.
    /// </summary>
    public static bool IsDish(string key) => key is InBroth or InOil or OfMeat;

    /// <summary>Where the last thing named in the text before a "für" starts, the only one bought for the dish.</summary>
    public static int StartOfBought(string beforePurpose) =>
        PartsBought().Matches(beforePurpose) is [.., var last] ? last.Index + last.Length : 0;

    public static string Respell(string text) =>
        Read(text, m => m switch
        {
            _ when m.Groups["what"].Success => m.Groups["what"].Value,
            _ when m.Groups["broth"].Success => InBroth,
            _ when m.Groups["oil"].Success => InOil,
            _ when m.Groups["animal"].Success => $"{MeatOf(m.Groups["animal"].Value)} {OfMeat}",
            _ => OfMeat,
        }, (dish, meat) => $"{dish.Value} {meat}");

    /// <summary>
    /// The name as the histamine list knows it: rated as the meat or the broth, not as cheese. Next to a cheese
    /// fondue or a sauce the cheese stays, it is the stricter one.
    /// </summary>
    public static string AsListed(string name) =>
        Read(DishWord().IsMatch(name) ? WithoutPurpose(name.Normalize()) : name, m => m switch
        {
            _ when m.Groups["what"].Success => m.Groups["what"].Value,
            _ when m.Groups["animal"].Success => MeatOf(m.Groups["animal"].Value),
            _ when m.Value.StartsWith("br", StringComparison.OrdinalIgnoreCase) => "brühe",
            _ => "fleisch",
        }, (dish, _) => dish.Value);

    /// <summary>
    /// Any sauce in the text keeps the strict reading of the dish, however it is worded: such sauces often hold milk.
    /// That goes for the meat, the broth and the spice mix named after a dish as well.
    /// </summary>
    private static string Read(string text, Func<Match, string> meat, Func<Match, string, string> withCheese)
    {
        if (!DishWord().IsMatch(text))
        {
            return text;
        }

        // Some pages write "è" as two characters, a letter and its accent.
        text = text.Normalize();
        var sauce = Sauce().Match(text);
        if (sauce.Success && !OnlySeasonsSauce(text))
        {
            var parted = DishOfSpice().Replace(text, " ");
            sauce = Sauce().Match(parted);
            return Meal().Replace(parted, m => ComesWith(parted, m, sauce) ? withCheese(m, meat(m)) : m.Value);
        }

        var named = SpiceMix().Replace(text, m => m.Groups["biscuit"].Success ? BiscuitSpice : CheeseSpice);
        var cheese = CheeseHalf().Match(named);
        return Meal().Replace(named, m => cheese.Success && cheese.Index < m.Index && !m.Groups["what"].Success
            ? withCheese(m, meat(m))
            : meat(m));
    }

    /// <summary>The line holds a spice mix for a sauce, and neither a dish nor a sauce of its own.</summary>
    private static bool OnlySeasonsSauce(string text) =>
        SpiceMix().IsMatch(text)
        && SeasonedSauce().Replace(text, string.Empty) is var rest
        && !Sauce().IsMatch(rest)
        && !DishWord().IsMatch(SpiceMix().Replace(rest, string.Empty));

    private static bool ComesWith(string text, Match dish, Match sauce)
    {
        var isDishFirst = dish.Index < sauce.Index;
        var (first, second) = isDishFirst ? (dish, sauce) : (sauce, dish);
        var start = first.Index + first.Length;
        var between = text[start..Math.Max(start, second.Index)];
        return Joiner().IsMatch(between) && (isDishFirst || !MeantFor().IsMatch(between));
    }

    /// <summary>
    /// The dish goes when a food in front is bought for it. It stays with a sauce, and "Zutaten für Fondue Chinoise"
    /// are the dish itself.
    /// </summary>
    private static string WithoutPurpose(string text)
    {
        var food = FoodWord().Match(text);
        var hasSauce = Sauce().IsMatch(text);
        return Purpose().Replace(text, m => m switch
        {
            _ when !food.Success || food.Index >= m.Index => m.Groups["dish"].Value,
            _ when hasSauce => m.Value,
            _ => m.Groups["for"].Value,
        });
    }

    /// <summary>"käse- oder fleischfondue" with both names whole, before the line is split into its alternatives.</summary>
    public static string WithWholePair(string name) => HalfOfChoice().Replace(name, "käsefondue");

    [GeneratedRegex(@"(?<!\p{L})k(?:ä|ae)se-(?=\soder\s[\p{L}-]*fondue(?!\p{L}))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HalfOfChoice();

    private static string MeatOf(string animal) =>
        animal.EndsWith("fleisch", StringComparison.OrdinalIgnoreCase) ? animal : animal + "fleisch";
}
