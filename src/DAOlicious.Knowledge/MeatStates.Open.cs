using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>What the line says about how a meat is kept in words <see cref="In"/> does not read.</summary>
internal static partial class MeatStates
{
    /// <summary>What a word of the line names.</summary>
    internal enum Named
    {
        /// <summary>No food: "irisch", "küchenfertig".</summary>
        Nothing = 0,

        /// <summary>The meat the line is about, or a cut of it.</summary>
        ThisMeat = 1,

        /// <summary>Another meat.</summary>
        OtherMeat = 2,

        /// <summary>A food without meat.</summary>
        OtherFood = 3,
    }

    /// <summary>
    /// Whether a word for aging, smoking, marinating or a can is left over that may be said of the meat
    /// ("Rindersteak, irisch, dry aged", "Rinderragout (400-g-Dose)"). There are too many wordings to list, so it
    /// counts unless it is negated or stands with another food ("gereifter Käse", "Lachs, geräuchert", "1 Dose Tomaten").
    /// </summary>
    /// <param name="line">The recipe line.</param>
    /// <param name="meat">The canonical name of the meat.</param>
    /// <param name="read">The ranges of the line that are understood.</param>
    /// <param name="named">Whether a single word is a meat, another food or nothing to eat.</param>
    public static bool LeavesOpen(string line, string meat, IReadOnlyList<Range> read, Func<string, Named> named)
    {
        var name = OrganicWord().Replace(LastWord(meat).TrimStart('-'), string.Empty);
        // "T-Bone" of a "T-Bone Steak".
        var isBeefCut = SighiProfileRepository.IsBeefCut(meat);
        var ownWords = isBeefCut ? meat.Split(' ') : [];
        var bracket = BracketBehind(line, name);
        var parts = PartsOf(line, 0)
            .Select(p => new Part(p.At, p.Text, [.. Word().Matches(p.Text).Select(w => new Token(p.At + w.Index, w.Value, NamedIn(p.At, p.Text, w.Value)))]))
            .ToList();
        return parts.Index().Any(part => part.Item.Words.Index().Any(word =>
            (KeptStem().IsMatch(word.Item.Text) || (word.Index > 0 && KeptInTwoWords().IsMatch($"{part.Item.Words[word.Index - 1].Text} {word.Item.Text}"))
                || LiesInJellyOrBrine(line, part.Item, word.Item))
            && !read.Any(r => r.Start.Value <= word.Item.At && word.Item.At < r.End.Value)
            && !IsNegated(line[part.Item.At..word.Item.At], word.Item.Text)
            && !LeftoversOfThisDish().IsMatch(line[word.Item.At..])
            && !IsWipedDry(line, word.Item.At, word.Item.Text, part.Item.Text)
            && !IsSaidOfAnother(line, parts, part.Index, word.Index)));

        // "Flank Steak, Rind": the cut means beef without saying so.
        bool IsOfThisAnimal(string word)
        {
            return SameAnimal(word, name) || (isBeefCut && SameAnimal(word, "rind"));
        }

        // A meat in the bracket right behind the name says again what the name says, unless it is added to it
        // ("Rindersteak (mit Hähnchen)") or a food of its own ("Rindersteak (Räucherspeck)"). In doubt the line stays open.
        Named NamedIn(int at, string part, string word)
        {
            var names = NamedBy(word);
            return names == Named.OtherMeat && at >= bracket.Start.Value && at < bracket.End.Value && !Adds().IsMatch(part) && !OwnFood().IsMatch(word)
                ? Named.ThisMeat
                : names;
        }

        // A cut is no second food ("Rindersteak (Entrecôte, dry aged)"), nor is the same animal once more.
        Named NamedBy(string word)
        {
            var one = OrganicWord().Replace(word, string.Empty);
            var plain = StateInFront().Replace(one, string.Empty);
            if (one.Equals(name, StringComparison.OrdinalIgnoreCase) || plain.Equals(name, StringComparison.OrdinalIgnoreCase) || Cut().IsMatch(plain)
                || ownWords.Contains(one, StringComparer.OrdinalIgnoreCase))
            {
                return Named.ThisMeat;
            }

            if (NoFood().IsMatch(one))
            {
                return Named.Nothing;
            }

            // "Konservendose", "Schraubglas" and "Fleischkonserve" are only a pack, "Tomatendose" and "Gurkenglas" one of another food.
            if (PackEnd().Match(one) is { Success: true } pack)
            {
                var inside = one[..pack.Index];
                return inside.Length == 0 || Cut().IsMatch(inside) || IsOfThisAnimal(inside) ? Named.Nothing : named(inside);
            }

            // The lists rate "Räucherrind" but do not call it a meat.
            if (plain.Length < one.Length && IsOfThisAnimal(plain))
            {
                return Named.ThisMeat;
            }

            var food = PackPart().Replace(one, string.Empty);
            var names = food.Length == 0 ? Named.Nothing : named(food);
            return names == Named.OtherMeat && IsOfThisAnimal(plain) ? Named.ThisMeat : names;
        }
    }

    /// <summary>
    /// "Rinder-", "Rinds-" and "Rindfleisch" share their first letters, no two animals do. "Huhn" and "Geflügel" say
    /// the same as "Hähnchen" in other letters.
    /// </summary>
    private static bool SameAnimal(string word, string meat) =>
        (meat.Length >= AnimalLetters && word.StartsWith(meat[..AnimalLetters], StringComparison.OrdinalIgnoreCase))
        || AnimalNames.Any(names => names.Any(n => word.Contains(n, StringComparison.OrdinalIgnoreCase))
            && names.Any(n => meat.Contains(n, StringComparison.OrdinalIgnoreCase)));

    private const int AnimalLetters = 4;

    /// <summary>The names of one animal, with the general words that may mean it.</summary>
    private static readonly string[][] AnimalNames =
    [
        ["rind", "beef", "ochse", "färse"],
        ["kalb", "veal"],
        ["schwein", "pork"],
        ["lamm", "lamb", "schaf", "hammel"],
        ["huhn", "hühn", "hähn", "poulet", "poularde", "chicken", "geflügel"],
        ["pute", "truthahn", "truthähn", "truten", "turkey", "geflügel"],
        ["ente", "duck", "geflügel"],
        ["gans", "gäns", "geflügel"],
        ["taube", "geflügel"],
        ["wachtel", "geflügel"],
        ["fasan", "geflügel", "wild"],
        ["reh", "wild"],
        ["hirsch", "wild"],
        ["hase", "wild"],
    ];

    private static Range BracketBehind(string line, string name)
    {
        var start = line.LastIndexOf(name, StringComparison.OrdinalIgnoreCase);
        return start >= 0 && Bracket().Match(line[(start + name.Length)..]) is { Success: true } bracket
            ? (start + name.Length)..(start + name.Length + bracket.Length)
            : default;
    }

    private static bool IsSaidOfAnother(string line, List<Part> parts, int at, int position)
    {
        var words = parts[at].Words;
        var state = words[position];
        var isPack = PackStem().IsMatch(state.Text);

        // "Dosentomaten", "Räucherspeck", but not "Dosen-Rinderragout" and "Räucherfleisch"
        if (state.Names != Named.Nothing && !LiesInJellyOrBrine(line, parts[at], state))
        {
            return state.Names != Named.ThisMeat;
        }

        // "gereifter Käse", "1 Dose Tomaten", but not "mariniert mit Kräutern". An ending waits for its food over a comma
        // ("gereifter, würziger Käse"), a pack over its size ("1 Dose (400 g) Tomaten").
        var behind = words.Skip(position + 1).TakeWhile(w => !Joiner().IsMatch(w.Text)).ToList();
        if (behind.Count == words.Count - position - 1 && !behind.Exists(w => w.Names != Named.Nothing))
        {
            if (Inflected().IsMatch(state.Text))
            {
                behind = [.. parts.Skip(at + 1).SelectMany(p => p.Words)];
            }
            else if (isPack && PackSize().Match(line[(state.At + state.Text.Length)..]) is { Success: true } size)
            {
                var next = state.At + state.Text.Length + size.Length;
                behind = [.. parts.Where(p => p.At == next).SelectMany(p => p.Words)];
            }
        }

        if (behind.Find(w => w.Names != Named.Nothing) is { } food)
        {
            return food.Names != Named.ThisMeat;
        }

        // Else the food in front. What is only added ("mit Kräutern mariniert", "ohne Fett, dry aged") is none, but
        // may be what lies in the can. What is left out is neither in the can nor kept ("ohne Tomaten aus der Dose",
        // "ohne Butter mariniert"). No vegetable hangs or is dry aged.
        var inFront = words.Take(position).Where((_, i) => !IsLeftOut(words, i)).ToList();
        var owner = isPack || !IsAside(inFront) ? NearestFood(inFront) : null;
        if (owner is null)
        {
            var part = parts.Take(at).LastOrDefault(p => !IsAside(p.Words) && NearestFood(p.Words) is not null);
            if (part is not null && IsSaidOfBoth(line, part))
            {
                return false;
            }

            owner = part is null ? null : NearestFood(part.Words);
        }

        return owner is not null && (owner.Names == Named.OtherMeat || (owner.Names == Named.OtherFood && !OnlyMeatStem().IsMatch(state.Text)));
    }

    /// <summary>"in Sülze", "in klarem Aspik": the lists know the jelly as a food, but here it says how the meat was kept.</summary>
    private static bool LiesInJellyOrBrine(string line, Part part, Token word) =>
        JellyOrBrine().IsMatch(word.Text) && LiesIn().IsMatch(line[part.At..word.At]);

    /// <summary>"ungeräuchert", "ungepökelt".</summary>
    internal static bool IsNotKept(string word) =>
        word.StartsWith("un", StringComparison.OrdinalIgnoreCase) && KeptStem().IsMatch(word[2..]);

    /// <summary>
    /// "Ragout mit Nudeln, vom Vortag", "Ragout mit Nudeln (Dose)": what follows may be said of the meat as well as of the
    /// food it stands with. Only a bracket right behind a second food that is not part of the dish is said of that one
    /// ("Rindersteak und Paprika (Glas)").
    /// </summary>
    private static bool IsSaidOfBoth(string line, Part part) =>
        part.Words.Any(w => w.Names == Named.ThisMeat)
        && !(line[(part.At + part.Text.Length)..].TrimStart() is ['(', ..]
            && part.Words.LastOrDefault(w => FoodJoiner().IsMatch(w.Text)) is { } joiner
            && !joiner.Text.Equals("mit", StringComparison.OrdinalIgnoreCase));

    /// <summary>"ohne Haut und Tomaten": up to the next preposition everything is left out.</summary>
    private static bool IsLeftOut(IReadOnlyList<Token> words, int at) =>
        words.Take(at).LastOrDefault(w => Preposition().IsMatch(w.Text)) is { } before && before.Text.Equals("ohne", StringComparison.OrdinalIgnoreCase);

    private static Token? NearestFood(IReadOnlyList<Token> words) => words.LastOrDefault(w => w.Names != Named.Nothing);

    /// <summary>"mit Kräutern", "ohne Fett", "gewürzt mit Pfeffer", but not "Ragout mit Tomaten".</summary>
    private static bool IsAside(IReadOnlyList<Token> words) =>
        words.FirstOrDefault(w => w.Names != Named.Nothing || Preposition().IsMatch(w.Text)) is { } first && Preposition().IsMatch(first.Text);

    private sealed record Token(int At, string Text, Named Names);

    private sealed record Part(int At, string Text, IReadOnlyList<Token> Words);

    [GeneratedRegex(@"[\p{L}\d]+(?:-[\p{L}\d]+)*|[+/&]", RegexOptions.CultureInvariant)]
    private static partial Regex Word();

    [GeneratedRegex("^bio-?(?=.)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OrganicWord();

    /// <summary>"abgetrocknet" and "ungeräuchert" say the opposite.</summary>
    [GeneratedRegex("""
        ^(?!un|abgetrocknet)(?:.*(?:gereift|reifung|reife(?:zeit|dauer|grad|beutel|schrank|kammer|keller)|abgeh(?:a|ä)ng|matured|gelagert|lagerung
        |ger(?:ä|ae)uchert|ger(?:ä|ae)ucht(?!\p{L})|(?<!b)rauch|r(?:ä|ae)ucher|smoked|selcht|gesurt|cured|corned|mariniert|marinade|gebeizt|fermentiert|(?:ver|ge)goren|ges(?:ä|ae)uert|ges(?:ü|ue)lzt|ein(?:ge|zu)?salzen|(?:trocken|stark)-?gesalzen|gealtert|geh(?:a|ä)ng(?:en|t)|abgelegen|[ck]onfiert|sterilisiert|edelschimmel|schimmelrinde|nitriert|umger(?:ö|oe)tet|getrocknet|gedörrt
        |p(?:ö|oe)c?kel|(?:ü|ue)brig(?:ge|(?!\p{L}))|(?:ü|ue)berbleib|dryag|aufgewärmt|vorgekocht|vorgegart|vortag|vorabend|gestern|gestrig|fertig-?(?:gericht|produkt)
        |eingelegt|einmach|eingemacht|eingekocht|einweck|eingeweckt|eingedost|weckgl|haltbar|büchse|konserv|(?<!\p{L})(?:(?:trocken|dörr|selch|sur)(?:fleisch|-\p{L})|dose|ag(?:e|ed|er|ing)(?!\p{L}))|dosen?$).*
        |reife?[mnrs]?|.*(?<!st|g)reife|.*beizen?|(?!wein|wasser|trink|schnaps|bier|sekt|saft|likör).*gl(?:as|äsern?)|gl(?:as|äser)-.+|(?:salz-?|pökel-?)?lake|(?:.*(?:-|fleisch|braten|über))?reste?n?)$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex KeptStem();

    /// <summary>How the meat is kept, joined to its name: "Dosen-Rinderragout", "Räucherfleisch", "Dry-Aged-Beef".</summary>
    [GeneratedRegex("""
        ^(?:(?:(?:konserven)?dosen?|büchsen?|konserven?|(?:weck|einmach|schraub)?gl(?:as|äser)|einmach|einweck|(?:kalt|warm|heiss|heiß)?-?r(?:ä|ae)ucher|rauch|smoked|corned
        |p(?:ö|oe)kel|trocken|luft|dörr|selch|sur|(?:dry|wet)-?aged?|reife|marinaden?|beiz|reste?|fertig)-?)+(?=\p{L})
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex StateInFront();

    [GeneratedRegex(@"^\s*[(\[][^()\[\]]*", RegexOptions.CultureInvariant)]
    private static partial Regex Bracket();

    /// <summary>"mit Hähnchen", "oder Huhn", but not "vom Truthahn".</summary>
    [GeneratedRegex(@"^(?:mit|und|oder|sowie|plus|bzw|ohne|für|zum?|zur|statt|[+/&])(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Adds();

    /// <summary>Meat that is bought and added as a food of its own.</summary>
    [GeneratedRegex("speck|schinken|w(?:u|ü)rst|salami|bacon", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OwnFood();

    [GeneratedRegex("^(?:.*s(?:ü|ue)lze|(?:fleisch)?aspik|gelee|(?:salz|p(?:ö|oe)kel)lauge|essigsud|(?:holz)?asche)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JellyOrBrine();

    [GeneratedRegex(@"(?<!\p{L})i[nm]\s+(?:\p{L}+e[mnrs]?\s+)*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LiesIn();

    /// <summary>"am Tag davor gekocht", "tags zuvor gekocht", "trocken gesalzen".</summary>
    [GeneratedRegex(@"^(?:tage?s? (?:davor|zuvor|vorher)|(?:trocken|stark) gesalzen(?:e[mnrs]?)?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KeptInTwoWords();

    /// <summary>Not "luftgetrocknet".</summary>
    [GeneratedRegex("^getrocknet", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PlainDried();

    [GeneratedRegex("gewaschen|gespült|gebraust|tupf|papier|krepp|küchenrolle|tuch", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WipedDry();

    [GeneratedRegex(@"geh(?:a|ä)ng|gealtert|abgelegen|(?<!\p{L})(?:dry)?ag(?:e|ed|er|ing)(?!\p{L})|matured", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OnlyMeatStem();

    [GeneratedRegex("dose|büchse|konserv|gl(?:as|äser)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PackStem();

    /// <summary>"Dose", "400-g-Dose", "Dosenware", and the front of "Dosentomaten".</summary>
    [GeneratedRegex(@"^(?:.*-)?(?:dosen?|büchsen?|konserven?|gl(?:as|äsern?))-?(?:ware|$)?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PackPart();

    /// <summary>All the pack words at the end: "konservendose", "glaskonserve".</summary>
    [GeneratedRegex("(?:-?(?:dosen?|büchsen?|konserven?|gl(?:as|äsern?)))+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PackEnd();

    [GeneratedRegex(@"^\s*\([^()]*\)\s*(?=[\p{L}\d])", RegexOptions.CultureInvariant)]
    private static partial Regex PackSize();

    /// <summary>
    /// Bone and fat of the meat itself, and what only says how it was kept although the lists know something in it
    /// ("BBQ-Marinade").
    /// </summary>
    [GeneratedRegex($@"^(?:{PartsOfTheAnimal}|(?:.*-?)?marinaden?|(?:salz-?|pökel-?)?lake|räucherware|(?:.*-?)?beizen?|p(?:ö|oe)kel(?:salz|ware)|.*reife(?:dauer|grad)?|(?:ü|ue)ber(?:bleibsel?n?)|eingemachtes|reste?n?|fertig-?(?:gericht|produkt))$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NoFood();

    /// <summary>"Rest einfrieren" is about what this dish leaves over.</summary>
    [GeneratedRegex(@"^reste?\s+(?:\p{L}+\s+)*(?:einfrieren|aufheben|aufbewahren|verwenden|verwerten|servieren)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeftoversOfThisDish();

    [GeneratedRegex("^(?:mit|und|oder|sowie|plus|bzw|[+/&])$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FoodJoiner();

    [GeneratedRegex("(?:t|hangen|legen|goren|salzen|reif)e[mnrs]?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Inflected();

    [GeneratedRegex("""
        ^(?:(?:filet|(?:rump|hüft|flank|rib-?eye-?)?steak|medaillon|schnitzel|kotelett|roastbeef|rib-?eye|entrec(?:ô|o)te)[es]?|(?:suppen|sied|schmor|brat|muskel)?fleisch(?:es)?
        |(?:schulter|keule|haxe|lende|hüfte|beinscheibe|hochrippe)n?|huft|brust|rücken|hals|nacken|tafelspitz|ragout|gulasch|geschnetzeltes|braten|stücke?n?)$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    internal static partial Regex Cut();

    [GeneratedRegex("^(?:mit|in|im|aus|vom|von|am|zum|zur|für|nach|auf|beim?|ohne|über|als|wie|statt)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Preposition();

    [GeneratedRegex("^(?:mit|in|im|aus|vom|von|am|zum|zur|für|nach|auf|beim?|ohne|über|als|wie|statt|und|oder|sowie|plus|bzw|[+/&])$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Joiner();
}
