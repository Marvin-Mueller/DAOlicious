using System.Text;
using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Finished bakes and dishes named as the purpose of a line, not as its ingredient (<see cref="TraitEntry.Bake"/>).</summary>
public sealed partial class TraitMatcher
{
    /// <summary>
    /// "Butter für den Kuchen" is butter, also where the parser kept the purpose in the name
    /// ("butter für einen kuchen"), and a "Kuchen-Glasur" is a glaze. Only the bake itself is
    /// dropped, not the filling it names, so nothing known before is lost.
    /// </summary>
    private static bool IsPurposeBake(
        (TraitEntry Entry, int End) match, List<(TraitEntry Entry, int End)> found, string text, LineTexts texts)
    {
        return SplitBakeAround(match, found, text) is { } filled
            ? IsInPurpose(filled, text, texts)
            : match.Entry.Bake
                && (!FondueNames.IsDish(match.Entry.Key) || HasFoodBeforePurpose(match, found, texts))
                && (IsSausageCoil(match, text)
                    || IsInPurpose(match, text, texts)
                    || NamesTopping(match, text, Fold(JoinHyphens(texts.At(match.End - match.Entry.Key.Length).Text))));
    }

    /// <summary>"Butter für die Gemüsequiche", "Mürbeteig für die Gemüsequiche": the vegetables go with the bake they fill.</summary>
    private static bool IsMixtureOfPurposeBake(
        (TraitEntry Entry, int End) match, List<(TraitEntry Entry, int End)> found, string text, LineTexts texts) =>
        match.Entry.Mixture
        && BakeOfMixture(match, found, text) is { } bake
        && (IsPurposeBake(bake, found, text, texts) || IsInPurpose(bake, text, texts, ofDough: true));

    /// <summary>The bake a mixture is the filling of ("<b>Gemüse</b>quiche"): the mixture is in the line only when that bake is.</summary>
    private static (TraitEntry Entry, int End)? BakeOfMixture(
        (TraitEntry Entry, int End) mixture, List<(TraitEntry Entry, int End)> found, string text)
    {
        foreach (var bake in found.Where(f => f.Entry.Bake))
        {
            var start = bake.End - bake.Entry.Key.Length;
            if (start == mixture.End || (start == mixture.End + 1 && text[mixture.End] == ' '))
            {
                return bake;
            }
        }

        return null;
    }

    private static bool IsInPurpose((TraitEntry Entry, int End) bake, string text, LineTexts texts, bool ofDough = false)
    {
        var start = bake.End - bake.Entry.Key.Length;
        var (_, offset, purposes) = texts.At(start);
        return purposes.Value.Any(span => span.OfDough == ofDough && span.Start <= start - offset && start - offset < span.End
            && !(start - offset >= span.NounEnd && IsUninflectedBreaded(bake, text)));
    }

    /// <summary>
    /// A known food stands before the "für" the dish belongs to. Without one ("Mischung für Fleischfondue",
    /// "200 g pro Person für Fleischfondue") only the dish says what the line holds. The dish word of a pot or a set
    /// ("Fondue-Set für …") and a coating ("Paniertes für …") are no such food, and neither is one that only stands
    /// next to what is bought for the dish ("Brot und Zutaten für …").
    /// </summary>
    private static bool HasFoodBeforePurpose(
        (TraitEntry Entry, int End) dish, List<(TraitEntry Entry, int End)> found, LineTexts texts)
    {
        var start = dish.End - dish.Entry.Key.Length;
        var (part, offset, purposes) = texts.At(start);
        return purposes.Value.Any(span => span.Start <= start - offset && start - offset < span.End
            && Fold(part[..FondueNames.StartOfBought(part[..span.At])]).Length is var bought
            && found.Exists(f => f.End - offset > bought && f.End - offset <= span.Start && !f.Entry.Coating));
    }

    /// <summary>
    /// "4 Schnitzel für 4 Personen paniert und gebraten": without an ending and after the noun of the
    /// purpose the word belongs to the food of the line ("für das panierte Schnitzel" does not).
    /// </summary>
    private static bool IsUninflectedBreaded((TraitEntry Entry, int End) match, string text) =>
        match.Entry.Key == "paniert" && (match.End == text.Length || text[match.End] == ' ');

    /// <summary>
    /// A dough says what it is made for ("Mürbeteig für Linzertorte"), but it need not hold the
    /// filling of that bake: what the bake contains only depends on the product there. The recipe
    /// needs a dough, so a swap for the finished bake is no swap for the line.
    /// </summary>
    private static (TraitEntry Entry, int End) AsPurposeOfDough(
        (TraitEntry Entry, int End) match, List<(TraitEntry Entry, int End)> found, string text, LineTexts texts)
    {
        var (bake, bakeEnd) = SplitBakeAround(match, found, text) ?? match;
        if (!bake.Bake)
        {
            return match;
        }

        var start = bakeEnd - bake.Key.Length;
        var (_, offset, purposes) = texts.At(start);
        return purposes.Value.Any(span => span.OfDough && span.Start <= start - offset && start - offset < span.End)
            ? (match.Entry with { Contains = FoodTraits.None, MayContain = match.Entry.Contains | match.Entry.MayContain, Alternatives = [], Grain = GrainRole.Purpose }, match.End)
            : match;
    }

    /// <summary>
    /// "Kuchenteig für <b>Quiche oder Wähe</b>": the choice is between the bakes, the food is the dough or the
    /// flour either way. Not for "Spätzle", whose egg the line would keep with no way out. More words behind the
    /// "oder" than the bake name a food to take instead ("oder fertige Linzertorte"), and so does a grain product
    /// nobody makes from that dough ("oder Couscous"). Only describing words may stand before the dough: a second
    /// food there ("glutenfreies Mehl oder Weizenmehl für …") is rated on its own.
    /// </summary>
    public bool IsDoughForEither(string canonicalName)
    {
        return PurposeOfDoughRegex().Match(canonicalName) is { Success: true } purpose
            && Match(purpose.Groups["dough"].Value, string.Empty).HeadEntries.Any(e => e.Grain is GrainRole.Flour or GrainRole.Dough)
            && purpose.Groups["bake"].Captures.All(bake => IsMadeFromDough(bake.Value));
    }

    /// <summary>
    /// The word is itself the bake ("Apfelkuchen", "Vollkornbrot"), not what is left or cut of it ("Brotwürfel").
    /// The words in front of bread are listed, because many of them make it a food to buy ("Knäckebrot",
    /// "Eiswaffel"). In front of a cake stands a listed word or a food known to hold no gluten ("Apfelkuchen").
    /// Any other word keeps its gluten, which is the safe side ("Oreotorte"). So does a word that names the
    /// gluten itself ("Dinkelbrot", "Haferflockenkuchen"): nobody makes that from gluten-free flour.
    /// </summary>
    private bool IsMadeFromDough(string word)
    {
        return !GlutenGrainRegex().IsMatch(Fold(word))
            && Match(word, string.Empty).HeadEntries is { Count: > 0 } heads
            && heads.All(e => e.Contains.HasFlag(FoodTraits.Gluten) && !e.Contains.HasFlag(FoodTraits.Rye)
                && e is { Grain: GrainRole.None, Coating: false }
                && FrontOf(e.Key) is { } front
                && (BakesFromDough.Contains(e.Key)
                    ? !BoughtBakeRegex().IsMatch(front) && (front.Length == 0 || FrontsOfCake.Contains(front) || IsFreeOfGluten(front))
                    : BreadsFromDough.Contains(e.Key) && (front.Length == 0 || FrontsOfBread.Contains(front))));

        // Every food of the front counts, not only its head: "Haferflocken" names the oats in front. A dough
        // ("Biskuittorte") is what the flour becomes.
        bool IsFreeOfGluten(string front)
        {
            return Match(front, string.Empty).Entries is { Count: > 0 } foods
                && foods.All(e => !(e.Contains | e.MayContain).HasFlag(FoodTraits.Gluten) || e.Grain == GrainRole.Dough);
        }

        string? FrontOf(string key)
        {
            var folded = Fold(word);
            var at = folded.LastIndexOf(key, StringComparison.Ordinal);
            return at >= 0 && FoodEndings.Contains(folded[(at + key.Length)..].TrimEnd(), StringComparer.Ordinal)
                ? folded[..at].TrimEnd()
                : null;
        }
    }

    /// <summary>
    /// Bakes made at home from a dough or a batter. Meatballs, coated meat, sauces and pastry sheets carry
    /// <see cref="TraitEntry.Bake"/> too, but are foods of their own.
    /// </summary>
    private static readonly HashSet<string> BakesFromDough =
    [
        "plaetzchen", "kipferl", "vanillekipferl", "schnecke", "schnecken", "zimtschnecke", "hefeschnecke", "nussschnecke",
        "haselnussschnecke", "mandelschnecke", "rosinenschnecke", "mohnschnecke", "quarkschnecke", "apfelschnecke",
        "kuchen", "torte", "torten", "linzertorte", "strudel", "gipfel", "waehe", "waehen", "hoernchen", "cookie",
        "milchreiskuchen", "rehrueckenkuchen", "eierkuchen", "palatschinke", "pancake", "kaiserschmarr",
        "quiche", "quiches", "tarte", "tartes", "tartelette", "tarteboden", "pizzaboden", "pizzaboeden", "plunder",
        "berliner", "krapfen", "donut", "doughnut", "brownie", "stollen", "windbeutel", "eclair", "brioche", "scone",
        "bagel", "mailaenderli", "spitzbub",
    ];

    /// <summary>Bread and biscuits baked at home. What is mostly bought ("Zwieback", pasta) may be a food of its own.</summary>
    private static readonly HashSet<string> BreadsFromDough =
    [
        "brot", "klosterbrot", "weihnachtsbrot", "christbrot", "osterbrot", "fladenbrot", "magenbrot",
        "weihnachts brot", "weihnachts brote", "christ brot", "christ brote", "oster brot", "oster brote",
        "broetchen", "broetli", "buerli", "semmel", "schrippe", "weggen", "gipfeli", "croissant", "zopf", "brezel", "baguette", "parisette", "ciabatta", "focaccia", "grissini",
        "tortilla", "pita", "naan", "flammkuchen", "gebaeck", "backwaren", "muffin", "waffel", "keks", "guetzli",
        "lebkuchen", "pfefferkuchen",
    ];

    /// <summary>Bread, biscuits and batter bakes nobody calls a bake made from a dough, but whose gluten-free ware may hold wheat starch too.</summary>
    private static readonly HashSet<string> BoughtBreads =
    [
        "toast", "cracker", "crouton", "wrap", "wraps", "weggli", "butterzopf", "buttergipfeli", "loeffelbiskuit", "zwieback",
        "butterkeks", "butterguetzli", "ingwerkeks", "sable", "pfeffernuss", "pfeffernuesse", "printen", "honigkuchen", "spekulatius",
        "stangenbrot", "stangenweissbrot", "mischbrot", "semmelknoedel", "ingwerguetzli", "cantucci", "oblate", "pfannkuchen",
        "crepe", "flaedli", "flaedle", "blini", "schenkeli",
    ];

    /// <summary>Dumplings and filled pasta: the gluten-free ones are bought ware like bread, not plain maize or rice.</summary>
    private static readonly HashSet<string> BoughtPasta =
    [
        "gnocchi", "schupfnudel", "spaetzle", "spaetzli", "knoepfle", "knoepfli", "tortellini", "tortelloni", "ravioli", "maultasche",
    ];

    private static bool IsBreadOrBiscuit(TraitEntry entry) => BreadsFromDough.Contains(entry.Key) || BoughtBreads.Contains(entry.Key);

    /// <summary>What a cake is for or looks like, no food. A missing word only keeps the gluten.</summary>
    private static readonly HashSet<string> FrontsOfCake =
    [
        "blech", "ruehr", "marmor", "geburtstags", "hochzeits", "weihnachts", "oster", "sonntags", "napf", "kasten",
        "tassen", "mini", "obst", "frucht", "beeren", "streusel", "hefe", "vollkorn", "gewuerz", "zimt", "vanille",
        "gemuese", "zwiebel", "kraeuter", "spinat", "lauch", "kaese", "sahne", "tee", "sand", "guglhupf",
    ];

    private static readonly HashSet<string> FrontsOfBread =
    [
        "weiss", "toast", "vollkorn", "bauern", "haus", "land", "hefe", "sauerteig",
        "nuss", "walnuss", "koerner", "kartoffel", "kasten", "butter", "milch", "laugen", "sandwich", "burger", "hamburger",
        "party", "fruehstuecks", "sonntags", "weihnachts", "zwiebel", "oliven", "kraeuter", "knoblauch", "kuerbis",
        "bananen", "zucchini", "blaubeer", "rosinen", "mohn", "sesam", "mini",
    ];

    /// <summary>
    /// The folded text is the canonical name followed by the written line; each is read on its own. The purposes
    /// of each are found once: many matches of a line ask for them.
    /// </summary>
    private sealed class LineTexts(string canonical, string raw)
    {
        private readonly int _nameLength = Fold(canonical).Length;
        private readonly Lazy<PurposeSpan[]> _ofName = new(() => [.. PurposeSpans(canonical, raw)]);
        private readonly Lazy<PurposeSpan[]> _ofLine = new(() => [.. PurposeSpans(raw, raw)]);

        public string Canonical => canonical;

        public string Raw => raw;

        public (string Text, int Offset, Lazy<PurposeSpan[]> Purposes) At(int start) =>
            start < _nameLength ? (canonical, 0, _ofName) : (raw, _nameLength == 0 ? 0 : _nameLength + 1, _ofLine);
    }

    /// <summary>A purpose in the folded text; "At" is the place of its "für" in the line itself.</summary>
    private readonly record struct PurposeSpan(int Start, int End, int NounEnd, bool OfDough, int At);

    /// <summary>A "Bratwurstschnecke" or "Grillschnecke" is a coiled sausage, not a bun.</summary>
    private static bool IsSausageCoil((TraitEntry Entry, int End) match, string text) =>
        IsSnailWord(match.Entry)
        && SausageParts.Any(part => text.AsSpan(0, match.End - match.Entry.Key.Length).TrimEnd(' ').EndsWith(part, StringComparison.Ordinal));

    private static readonly string[] SausageParts = ["wurst", "grill"];

    private static bool IsSnailWord(TraitEntry entry) =>
        entry.Mode == TraitMatchMode.Suffix && entry.Key.StartsWith("schnecke", StringComparison.Ordinal);

    /// <summary>
    /// Where the folded line says what the food is for: from "für" to the next comma, colon or
    /// bracket, whatever stands in between ("für den Teig und zwei vegane Kuchen"). For a mix
    /// the purpose says what the product is ("Backmischung für Schokokuchen"), so there it counts;
    /// a dough is marked (<see cref="AsPurposeOfDough"/>). A line that starts with the purpose
    /// names its food after it, so only the first noun is the purpose ("Für die Gäste Kuchen",
    /// "Für den Kuchen Butter"), unless a colon ends it.
    /// </summary>
    private static IEnumerable<PurposeSpan> PurposeSpans(string line, string raw)
    {
        var named = new StringBuilder();
        var last = 0;
        foreach (Match purpose in PurposeRegex().Matches(line))
        {
            _ = named.Append(line, last, purpose.Index - last);
            last = purpose.Index + purpose.Length;
            var food = named.ToString();
            var end = last;
            var nounEnd = purpose.Index + FirstNounEnd(purpose.Value, raw);
            if (Fold(food).Length == 0 && !(last < line.Length && line[last] == ':'))
            {
                end = nounEnd;
                if (Fold(line[end..]).Length == 0)
                {
                    continue; // names nothing but the bake
                }
            }

            var product = ProductBefore(food);
            if (!MixRegex().IsMatch(product))
            {
                yield return new PurposeSpan(Fold(line[..purpose.Index]).Length, Fold(line[..end]).Length, Fold(line[..nounEnd]).Length,
                    DoughRegex().IsMatch(product), purpose.Index);
            }
        }
    }

    /// <summary>
    /// Where the first noun after "für" ends. The canonical name is lower case, so the written line
    /// tells its nouns; without any capital the first word that is no article or number counts.
    /// </summary>
    private static int FirstNounEnd(string purpose, string raw)
    {
        var words = PurposeWordRegex().Matches(purpose).Skip(1).ToList();
        var noun = words.Find(w => char.IsUpper(w.Value[0])
                || raw.Contains(char.ToUpperInvariant(w.Value[0]) + w.Value[1..], StringComparison.Ordinal))
            ?? words.Find(w => !Determiners.Contains(w.Value, StringComparer.Ordinal));
        return noun is null ? purpose.Length : noun.Index + noun.Length;
    }

    private static readonly string[] Determiners =
        ["der", "die", "das", "den", "dem", "ein", "eine", "einen", "zwei", "drei", "vier", "mein", "meine", "meinen", "unser", "unsere", "unseren"];

    /// <summary>
    /// The food right before the purpose, which may be a mix or a dough. A label before a colon
    /// ("Teig: 3 Eier für den Kuchen") and a bracket ("3 Eier (Teig) für den Kuchen") only sort the line.
    /// </summary>
    private static string ProductBefore(string food)
    {
        var own = BracketRegex().Replace(food, " ");
        return own[(own.LastIndexOfAny([':', '(']) + 1)..];
    }

    /// <summary>What a hyphen makes of a bake ("Torten-<b>Guss</b>"): something put on it or used for it.</summary>
    private static readonly string[] Toppings = ["guss", "glasur", "deko", "ueberzug", "gewuerz", "aroma", "fett", "form", "creme"];

    /// <summary>"Nussecken-<b>Fettarm</b>" is still the pastry.</summary>
    private static readonly string[] NoToppings = ["fettarm", "fettfrei", "fettreduziert"];

    /// <summary>
    /// What a pastry holds without its filling. With an ending or in two words only such a pastry is dropped:
    /// "Haselnuss-Schnecken-Glasur" keeps the nut that its name may put into the glaze.
    /// </summary>
    private const FoodTraits PlainPastry =
        FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Rye | FoodTraits.Fructans;

    /// <summary>What a bake may end in before the hyphen ("Kokosecke<b>n</b>-Glasur").</summary>
    private static readonly string[] BakeEndings = ["", "n", "s", "e", "en", "er"];

    private static bool NamesTopping((TraitEntry Entry, int End) match, string text, string joined)
    {
        var wordEnd = WordEnd(text, match.End);
        var ending = text[match.End..wordEnd];
        var isPlain = match.Entry.Contains != FoodTraits.None && (match.Entry.Contains & ~PlainPastry) == FoodTraits.None;
        return wordEnd < text.Length
            && (isPlain || (ending.Length == 0 && !match.Entry.Key.Contains(' ', StringComparison.Ordinal)))
            && BakeEndings.Contains(ending, StringComparer.Ordinal)
            && !StartsWithAny(NoToppings, text[(wordEnd + 1)..])
            && Toppings.Any(t => text.AsSpan(wordEnd + 1).StartsWith(t, StringComparison.Ordinal)
                && ContainsKey(joined, string.Empty, match.Entry.Key, ending + t));
    }

    /// <summary>
    /// What a bake may hold beyond its entry. A gluten-free one may be made with gluten-free wheat
    /// starch, which a wheat allergy still reacts to, and keeps its dried fruit. A "…schnecke" is a bun only when its first part
    /// is a usual filling (<see cref="IsBun"/>); any other may be a snail nobody listed.
    /// </summary>
    private FoodTraits BakeMayOf((TraitEntry Entry, int End) match, string text, FoodTraits removed)
    {
        var (entry, end) = match;
        var kept = KeptWithoutGluten(entry, removed) | GlutenFreeMayOf(entry, text, removed);
        return entry.Bake && IsSnailWord(entry) && !IsBun(text[..(end - entry.Key.Length)].TrimEnd(' '))
            ? kept | FoodTraits.Molluscs
            : kept;
    }

    /// <summary>
    /// "…schnecke" may be a snail and "…hörnchen" pasta. Only a first part that says pastry
    /// ("Zimtschnecken", "Nusshörnchen") makes the gluten-free pastry a swap for it.
    /// </summary>
    private static (TraitEntry Entry, int End) WithSwapOnlyForPastry(
        (TraitEntry Entry, int End) match, string text, string joined)
    {
        var (entry, end) = match;
        var before = text[..(end - entry.Key.Length)].TrimEnd(' ');
        var isPastry = entry.Key != Crescents.Key ? !IsSnailWord(entry) || IsBun(before)
            : Crescents.PastryParts.Any(part => before.EndsWith(part, StringComparison.Ordinal)
                && joined.Contains(part + Crescents.Key, StringComparison.Ordinal));
        return isPastry ? match : (entry with { Alternatives = [] }, end);
    }

    /// <summary>
    /// True when the text before "…schnecke" ends in the filling of a bun. Butter and leek only as the
    /// whole first part: snails are cooked in "Kräuterbutter" and "Knoblauch".
    /// </summary>
    private static bool IsBun(string before) =>
        BunParts.Any(part => before.EndsWith(part, StringComparison.Ordinal))
        || before[(before.LastIndexOf(' ', StringComparison.Ordinal) + 1)..] is "butter" or "lauch";

    private static readonly string[] BunParts =
    [
        "zimt", "kardamom", "vanille", "mohn", "nuss", "mandel", "marzipan", "pistazien", "kokos", "rosinen", "apfel",
        "kirsch", "beer", "zitronen", "schoko", "schokoladen", "schoggi", "nougat", "karamell", "zucker",
        "pudding", "quark", "topfen", "hefe", "teig", "plunder", "pizza", "kaese", "schinken", "speck", "spinat",
        "pesto", "tomaten", "zwiebel", "kuerbis",
    ];

    [GeneratedRegex(@"(?<!\p{L})f(?:ü|ue)rs?(?!\p{L})[^,():;]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PurposeRegex();

    [GeneratedRegex(@"\p{L}[\p{L}-]*", RegexOptions.CultureInvariant)]
    private static partial Regex PurposeWordRegex();

    [GeneratedRegex(@"\([^()]*\)", RegexOptions.CultureInvariant)]
    private static partial Regex BracketRegex();

    /// <summary>A baking mix. "Gewürz-Mischung" and "Nuss-Mischung" are none, a bare "Mischung" may be.</summary>
    [GeneratedRegex(@"(?:(?<![\p{L}-])|(?:back|fertig|teig|kuchen)-?)mischung(?:en)?(?!\p{L})|(?:back|fertig)-?mix(?!\p{L})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MixRegex();

    /// <summary>"<b>Fertig</b>kuchen", "<b>Eis</b>torte", "<b>Waffel</b>hörnchen"</summary>
    [GeneratedRegex("^(?:fertig|tiefkuehl|tk|gefrier|instant|eis|reis|baum|alt|rest|waffel)", RegexOptions.CultureInvariant)]
    private static partial Regex BoughtBakeRegex();

    [GeneratedRegex("(?<!buch-?)weizen|(?:mehr|drei|vier|fuenf|sechs|sieben|ur)korn|dinkel|roggen|gerste|emmer|einkorn|kamut|khorasan|triticale|durum|graham|gruenkern|griess", RegexOptions.CultureInvariant)]
    private static partial Regex GlutenGrainRegex();

    [GeneratedRegex(@"teig(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DoughRegex();

    [GeneratedRegex("""
        ^(?:(?!(?:oder|sowie|ohne|butter|eier|zucker|\p{L}*weise)\s)(?:\p{L}[\p{L}-]*e[mnrs]?|bio|tk)\s+)*(?<dough>[\p{L}-]+teig|[\p{L}-]*mehl)
        \s+f(?:ü|ue)rs?\s+(?:(?:der|die|das|den|dem|eine?n?)\s+)?(?<bake>[\p{L}-]+)
        (?:\s+oder\s+(?:f(?:ü|ue)rs?\s+)?(?:(?:der|die|das|den|dem|eine?n?)\s+)?(?<bake>[\p{L}-]+))+$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex PurposeOfDoughRegex();
}
