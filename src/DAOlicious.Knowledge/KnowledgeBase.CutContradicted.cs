using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Words behind a cut of meat that contradict its rating as the fresh cut of its animal: another animal
/// ("Hüftsteak (Schwein)") or what was made of the cut ("Schweinerücken (Kasseler)"). A food that only stands next to the
/// cut ("Rumpsteak oder Lamm", "Schweinefilet, Speck") is rated by itself and contradicts nothing.
/// </summary>
public sealed partial class KnowledgeBase
{
    /// <summary>"Hüftsteak (Schwein)", "Flank Steak, Lamm": the cut alone is rated as beef.</summary>
    private bool IsOfAnotherAnimal(string meat, HistamineProfile histamine, string line)
    {
        if (!SighiProfileRepository.IsBeefCut(OrganicApart(meat)))
        {
            return false;
        }

        var animals = WordsAround(line, meat).Where(w => !w.BehindAnotherFood && !IsNextToTheMeat(w) && NamesAnotherAnimal(w)).ToList();

        // "Roastbeef, Lamm, Huhn" is a list of meats, unless one of them is rated worse and got lost in the name.
        return animals.Count > 0
            && !(animals.TrueForAll(w => !w.InBracket) && animals.DistinctBy(w => w.PartAt).Count() > 1
                && animals.TrueForAll(w => Lookup(w.Text, w.Text).Histamine is { } own && own.Class >= histamine.Class));
    }

    private bool NamesAnotherAnimal(WordAround word)
    {
        return !OnlyWild().IsMatch(word.Text)
            && !IsBunch(word)
            && (RareOrForeignAnimal().IsMatch(word.Text)
                || (IsAnimal(word.Text, out var animal) && animal != "rind")
                || (word.InBracket && FishSteak().IsMatch(word.Text))
                || ((word.InBracket || ForExample().IsMatch(word.InFront))
                    && AnimalInFront().Match(word.Text) is { Success: true } cut && StemOf(cut.Groups["animal"].Value) != "rind"
                    && !MadeOfMeat().IsMatch(word.Text) && traits.Match(word.Text).Contains.HasFlag(FoodTraits.Meat)));
    }

    /// <summary>"Schwein", "Bio-Schwein", "Weiderind", but not the letters of "Flamme" or "al dente".</summary>
    private bool IsAnimal(string word, out string stem)
    {
        var animal = AnimalWord().Match(WithoutFleisch().Replace(word, string.Empty)) is { Success: true } match ? match.Groups["animal"] : null;
        stem = animal is null ? string.Empty : StemOf(animal.Value);
        return animal is not null && (animal.Index == 0 || traits.Match(word).Contains.HasFlag(FoodTraits.Meat));
    }

    /// <summary>"1 Strauß Petersilie", "Strauß Rosmarin": a bunch of herbs, no ostrich.</summary>
    private bool IsBunch(WordAround word) =>
        Ostrich().IsMatch(word.Text)
        && (Bunch().IsMatch(word.InFront) || (WordBehind().Match(word.Behind) is { Success: true } next && Named(next.Groups["word"].Value) == MeatStates.Named.OtherFood));

    /// <summary>
    /// "Schweinerücken (Kasseler)", "Rinderschulter, z.B. Sauerbraten": such a product is rated worse than the fresh meat, or
    /// the lists do not know its histamine. The bacon of "Rindersteak (Räucherspeck)" is no product of the beef, but
    /// "Hüftsteak (Lachsschinken)" does not say beef and is pork.
    /// </summary>
    private bool IsBoughtKept(string meat, HistamineProfile histamine, string line)
    {
        // "Kochschinken (Beinschinken)": the name is the product and has its own rating.
        if (IsKeptProduct(meat.Split(' ')[^1]))
        {
            return false;
        }

        var isPork = traits.Match(meat).Contains.HasFlag(FoodTraits.Pork);
        var isBeefCut = SighiProfileRepository.IsBeefCut(OrganicApart(meat));
        return WordsAround(line, meat).Any(w =>
            IsKeptProduct(w.Text)
            && (IsLeftOutOfTheName(w)
                ? !isPork || !IsFreshHam(w)
                : IsSaidOfTheCut(w) && (isPork ? !IsFreshHam(w) && !(w.InListOfAdditions && PlainBacon().IsMatch(w.Text)) : !IsPorkOfItsOwn(w.Text)))
            && (Lookup(w.Text, w.Text).Histamine is not { } own || own.Class < histamine.Class));

        bool IsPorkOfItsOwn(string word)
        {
            return HamOrBacon().IsMatch(word)
                && AnimalInWord().Matches(word).All(m => StemOf(m.Value) == "schw")
                && (!isBeefCut || Bacon().IsMatch(word));
        }
    }

    /// <summary>
    /// "Schweinelende (Teilsames)", "Hüftsteak (Heidschnucke)": there are more products and breeds than any list holds, so a
    /// cut whose name does not settle what it is stays open for every word that is not known to be harmless. "mit", "in" and
    /// "für" excuse a food the lists know ("mit Kräutern"), but no unknown word ("mit Teilsames", "in Asche").
    /// </summary>
    private bool IsLeftUnclear(string meat, string line) =>
        SighiProfileRepository.NeedsAClearLine(OrganicApart(meat))
        && WordsAround(line, meat).Any(w => w.PartAt > 0 && !w.InListOfAdditions && (IsSteeped(w) || !IsHarmless(w, meat))
            && (IsSteeped(w) || (Named(w.Text) == MeatStates.Named.Nothing ? !(w.InBracket && w.BehindAnotherFood) && !RuledOut().IsMatch(w.InFront) : IsSaidOfTheCut(w))));

    /// <summary>
    /// "Hüftsteak, im Speckmantel", "(in Speck gewickelt)", "auf Speck": the parser drops the phrase, so nothing rates the
    /// bacon. "Schweinefilet" is not told apart by this, its line was always read without the wrapping.
    /// </summary>
    private bool IsWrappedInAKeptProduct(string meat, string line) =>
        SighiProfileRepository.NeedsAClearLine(OrganicApart(meat))
        && WordsAround(line, meat).Any(w => w.PartAt > 0 && InOrOn().IsMatch(w.InFront) && IsKeptProduct(w.Text));

    /// <summary>"in Essig", "in Buttermilch": what the cut was steeped in, unless the line goes on ("in Salz gewendet").</summary>
    private static bool IsSteeped(WordAround word) =>
        Steeping().IsMatch(word.Text) && InOrOn().IsMatch(word.InFront) && string.IsNullOrWhiteSpace(word.Behind);

    /// <summary>Behind a comma a food the lists know is rated by itself. One they do not know ("Jerky") is lost there, so it counts.</summary>
    private bool IsSaidOfTheCut(WordAround word) =>
        !word.InBracket && Named(word.Text) == MeatStates.Named.Nothing
            ? !IsAddedOrRuledOut(word)
            : (word.InBracket || ForExample().IsMatch(word.InFront) || InShape().IsMatch(word.InFront) || BehindPurpose().IsMatch(word.InFront) || ArtBehind().IsMatch(word.Behind))
                && !word.BehindAnotherFood && !IsNextToTheMeat(word);

    /// <summary>
    /// "Schweinelende, ohne Knochen Kasseler": the parser drops a phrase with all that follows it, so nothing else rates the
    /// product. A product that opens its part ("Schweinefilet, 2 Scheiben Speck") or is joined ("und etwas Speck") is a food of its own.
    /// </summary>
    private static bool IsLeftOutOfTheName(WordAround word) =>
        !word.InBracket && !word.BehindAnotherFood && !IsAddedOrRuledOut(word) && !OpensAFood().IsMatch(word.InFront);

    private bool IsHarmless(WordAround around, string meat) =>
        (ForPurpose().IsMatch(around.InFront) && Infinitive().IsMatch(around.Text)) || IsHarmless(around.Text, meat);

    private bool IsHarmless(string word, string meat) =>
        SaysHowItIsSold().IsMatch(word)
        || MeatStates.IsNotKept(word)
        || SeasoningOrSauce().IsMatch(word)
        || MeatStates.Cut().IsMatch(word)
        || meat.Split(' ', '-').Contains(word, StringComparer.OrdinalIgnoreCase)
        || neutral.IsNonFood(word)
        || (SighiProfileRepository.IsFreshCut(word) ? AnimalInWord().Match(word) is { Success: true } own && IsAnimalOf(meat, own.Value) : IsAnimalOf(meat, word))
        || (Named(word) == MeatStates.Named.Nothing && (PlainAdjective().IsMatch(word) || Prepared().IsMatch(word)));

    /// <summary>The loose words also stand in "Verbrauch", "Räuchertofu" and "Speckbohnen", so there the meat has to be known.</summary>
    private bool IsKeptProduct(string word) =>
        !SeasoningOrSauce().IsMatch(word) && (KeptProduct().IsMatch(word) || (KeptWordPart().IsMatch(word) && traits.Match(word).Contains.HasFlag(FoodTraits.Meat)));

    /// <summary>"Pastrami-Gewürz", "Sauerbratengewürz".</summary>
    [GeneratedRegex("(?:gew(?:ü|ue)rz(?:e|mischung)?|rub|sauce|so(?:ß|ss)e)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SeasoningOrSauce();

    /// <summary>Amounts, parts, shapes, shops, origins and purposes, which leave open neither the animal nor how the cut was kept.</summary>
    [GeneratedRegex("""
        ^(?:\p{L}{1,2}|und|vo[mn]|de[rmns]|d(?:ie|as)|ein(?:e[mnrs]?)?|aus|beim?|nach|zu[mr]|f(?:ü|ue)r|mit|ohne|auf|pro|per|bis|circa|etwa|ungef(?:ä|ae)hr|knapp|mind(?:estens)?|max(?:imal)?
        |evtl|ggf|bzw|jeweils|insgesamt|bitte|auch|gerne?|m(?:ö|oe)glichst|besten|liebsten|beispiel|sehr|gut(?:e[mnrs]?)?|lieber|optional|nicht|kein(?:e[mnrs]?)?|quer|l(?:ä|ae)ngs|sch(?:ö|oe)n(?:e[mnrs]?)?
        |gramm|kilo(?:gramm)?|pfund|dag|(?:st(?:ü|ue)ck|scheibe|tranche|streife|w(?:ü|ue)rfel|portion|person|h(?:ä|ae)lfte|teil)(?:e?n|e)?|ganze[mnrs]?|halbe[mnrs]?|dicke|gewicht|(?:roh|gesamt|netto)gewicht
        |knochen|bein|haut|schwarte|fett(?:rand|deckel|schicht|anteil|auflage)?|sehnen?|silberhaut|faser(?:n|ung)?|(?:zimmer|raum)(?:temperatur|warm)|k(?:ü|ue)hlschrank
        |metzger(?:ei)?|fleischer(?:ei)?|(?:fleisch)?theke|markt|hof|bauer(?:n(?:hof)?)?|region|bio(?:qualit(?:ä|ae)t|fleisch)?|qualit(?:ä|ae)t|weide(?:haltung)?|freiland(?:haltung)?|tk|tiefgek(?:ü|ue)hlt
        |black|angus|aberdeen|hereford|wagyu|galloway|simmental(?:er)?|charolais|limousin|prime|choice|irish|irland|schweiz|deutschland|(?:ö|oe)sterreich|argentinien|uruguay|usa
        |frisch|roh|mager|zart|saftig|scharf|flach|rand|dick|d(?:ü|ue)nn|fein|grob|ganz|halb|klein|gro(?:ß|ss)|lang|kurz|trocken|mehr|belieben|bedarf|geschmack|wunsch
        |leicht|etwas|dicker|d(?:ü|ue)nner|mundgerecht(?:e[mnrs]?)?|grill|pfanne|(?:back)?ofen|topf|messer|vakuum|suppen?|g(?:ä|ae)ste|verbrauch|verzehr|marmorierung
        |grillen|kochen|schmoren|kurzbraten|schmorbraten|(?:koch|grill)fleisch|grillsteaks?
        |oder|sowie|plus|beziehungsweise|statt|alternativ|ersatzweise|wahlweise|salz|pfeffer|(?:oliven|raps|sonnenblumen)?(?:ö|oe)l|butter|medium|rare|(?:mittel|end)st(?:ü|ue)ck|schweizer|minuten?|vorher|nehmen|mitte|br(?:ä|ae)ter|rosa|kalt)$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex SaysHowItIsSold();

    /// <summary>"argentinisch", "küchenfertig", in small letters only: a noun may be a product. "mehrwöchig" and "säuerlich" are said of kept meat.</summary>
    [GeneratedRegex(@"^(?!\p{Ll}*(?:t(?:ä|ae)g|w(?:ö|oe)ch|monat|j(?:ä|ae)hr|lagr|s(?:ä|ae)uer|schimm))(?:\p{Ll}+(?:ig|lich|(?<!f)isch|end)(?:e[mnrs]?)?|(?:frisch|mager|zart|saftig|dick|d(?:ü|ue)nn|fein|grob|klein|gro(?:ß|ss)|lang|kurz|scharf)e[mnrs]?)$",
        RegexOptions.CultureInvariant)]
    private static partial Regex PlainAdjective();

    /// <summary>
    /// "gewürfelt", "zugeschnitten": what is done to fresh meat. Spelled out, because words for keeping it have the same form
    /// ("gealtert", "gehangen", "vergoren"), and so do "durchgezogen" (steeped) and "vorgesalzen".
    /// </summary>
    [GeneratedRegex("""
        ^(?!durch-?ge(?:zogen|salzen))(?:(?:ab|auf|aus|vor(?=-?ge(?:schnitten|putzt|w(?:ä|ae)rmt|k(?:ü|ue)hlt))|zu|fein|grob|d(?:ü|ue)nn|dick|klein|flach|mit|durch|frisch|gut|leicht|kurz|scharf|vakuum|tief|kr(?:ä|ae)ftig|rosa|an|quer|l(?:ä|ae)ngs)?-?
        (?:ge(?:schnitten|w(?:ü|ue)rfelt|hackt|putzt|waschen|sp(?:ü|ue)lt|teilt|viertelt|achtelt|trennt|l(?:ö|oe)st|klopft|rollt|bunden|wickelt|tupft|nommen|wolft|dreht|mahlen
            |braten|grillt|kocht|schmort|gart|backen|d(?:ü|ue)nstet|w(?:ü|ue)rzt|pfeffert|salzen|(?:ö|oe)lt|zupft|k(?:ü|ue)hlt|froren|taut|schabt|schnetzelt|ritzt|f(?:ü|ue)llt|spickt|legt|wogen|messen
            |br(?:ü|ue)ht|kauft|z(?:ü|ue)chtet|zogen|f(?:ü|ue)ttert|m(?:ä|ae)stet|packt|schwei(?:ß|ss)t|wachsen|w(?:ä|ae)rmt|schlagen|dr(?:ü|ue)ckt|w(?:ü|ue)nscht|eignet|wendet|mischt|st(?:ü|ue)ckelt|h(?:ä|ae)utet)
        |abgetrocknet|ein(?:geschnitten|gefroren)|zer(?:teilt|kleinert|legt|hackt|schnitten)|ent(?:beint|sehnt|fettet|fernt|h(?:ä|ae)utet|nommen)|(?:vor|zu)?bereitet|(?:be|vor)stellt|bevorzugt|besorgt|befreit|bedeckt
        |bestrichen|durchwachsen|ver(?:packt|teilt|wendet|schn(?:ü|ue)rt)|(?:pa|pan|bard|gratin|blanch|poch|hal|filet|portion|platt|tranch|temper|zertifiz|import|fritt|saut|flamb|vakuum|mass|marmor|glas|zisel|dress|reduz|kontroll)(?:r?iert|biert))
        (?:e[mnrs]?)?)$
        """, RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Prepared();

    /// <summary>"aus dem Schinken", "Schulter oder Schinken": the leg of the pig, not what is made of it.</summary>
    private static bool IsFreshHam(WordAround word) =>
        PlainHam().IsMatch(word.Text) && (FreshInFront().IsMatch(word.InFront) || OrACut().IsMatch(word.Behind));

    /// <summary>
    /// Whether the word is a food of its own ("oder Lamm", "mit Speck") or ruled out ("kein Schwein"). "mit" and "in" excuse
    /// only the food they belong to: "in Scheiben vom Schwein" and "in Scheiben geschnittener Kasseler" are said of the cut, as
    /// are both words of "Hüftsteak (Rind oder Schwein)" and "Schweinerücken (frisch oder Kasseler)".
    /// </summary>
    private bool IsNextToTheMeat(WordAround word) =>
        IsAddedOrRuledOut(word)
        || (word.InBracket
            ? InsteadOrAsWell().Match(word.InFront) is { Success: true } first && string.IsNullOrWhiteSpace(word.InFront[..first.Index]) && !JoinedOrigin().IsMatch(word.InFront)
            : JoinedDirectly().Match(word.InFront) is { Success: true } joiner
                && !JoinedPurpose().IsMatch(word.InFront)
                && (joiner.Groups["cut"] is not { Success: true } cut || MeatStates.Cut().IsMatch(cut.Value) || PartOfAnAnimal().IsMatch(cut.Value))
                && !LineWord().Matches(word.InFront[..joiner.Index]).Any(w => IsAnimal(w.Value, out _)));

    private static bool IsAddedOrRuledOut(WordAround word) =>
        NotInTheLine().IsMatch(word.InFront)
        || ForPurpose().IsMatch(word.InFront)
        || ComesWith().IsMatch(word.InFront)
        || (WrappedInSlices().IsMatch(word.InFront) && Wrapped().IsMatch(word.Behind))
        || BrothOf().IsMatch(word.InFront)
        || AddedBonesOrFatOf().IsMatch(word.InFront)
        || (!word.InBracket && BonesOf().IsMatch(word.InFront));

    /// <summary>A word of the line and what its part (between commas and brackets) says around it.</summary>
    /// <param name="BehindAnotherFood">Behind a comma any food, in a bracket only a meat: "Rücken, Salz (Kasseler)" is said of the cut.</param>
    /// <param name="InListOfAdditions">"(mit Salbei, Speck)".</param>
    private sealed record WordAround(
        string Text, int PartAt, string InFront, string Behind = "", bool InBracket = false, bool BehindAnotherFood = false, bool InListOfAdditions = false);

    private IEnumerable<WordAround> WordsAround(string line, string meat)
    {
        var (start, end) = PlaceOf(meat, line);
        if (start < 0)
        {
            yield break;
        }

        // What stands in front of the cut belongs to it, unless something joins the two ("Lamm oder Rumpsteak", "Lamm, Rumpsteak").
        foreach (Match word in LineWord().Matches(line[..start]))
        {
            yield return new(word.Value, 0, JoinedTo().IsMatch(line[(word.Index + word.Length)..start]) ? "oder " : string.Empty);
        }

        var behindFood = false;
        var behindMeat = false;
        var additions = false;
        foreach (Match part in LinePart().Matches(line, end))
        {
            var words = LineWord().Matches(part.Value);
            var before = line.AsSpan(0, part.Index);
            var inBracket = before.Count('(') + before.Count('[') > before.Count(')') + before.Count(']');
            additions &= inBracket;
            foreach (Match word in words)
            {
                yield return new(word.Value, part.Index, part.Value[..word.Index], part.Value[(word.Index + word.Length)..], inBracket, inBracket ? behindMeat : behindFood, additions);
            }

            if (inBracket)
            {
                additions |= words.Any(w => ComesWith().IsMatch(part.Value[..w.Index]) && Named(w.Value) == MeatStates.Named.OtherFood);
            }
            else if (!TellsHow().IsMatch(part.Value))
            {
                var isKept = words.Any(w => IsKeptProduct(w.Value));
                behindMeat |= isKept || words.Any(w => Named(w.Value) == MeatStates.Named.OtherMeat && !IsAnimalOf(meat, w.Value));
                behindFood |= isKept || words.Any(w => Named(w.Value) == MeatStates.Named.OtherFood);
            }
        }
    }

    private bool IsAnimalOf(string meat, string word) =>
        IsAnimal(word, out var animal)
        && animal == (AnimalInWord().Match(meat) is { Success: true } own ? StemOf(own.Value) : "rind");

    /// <summary>
    /// The whole name first, in "Flank Steak oder Schweinesteak" its last word also stands inside the second meat.
    /// </summary>
    private static (int Start, int End) PlaceOf(string meat, string line)
    {
        var last = meat.Split(' ')[^1];
        return Last(meat, wholeWord: true) ?? Last(last, wholeWord: true) ?? Last(last, wholeWord: false) ?? (-1, -1);

        (int Start, int End)? Last(string name, bool wholeWord)
        {
            for (var at = line.LastIndexOf(name, StringComparison.OrdinalIgnoreCase); at >= 0;
                at = at == 0 ? -1 : line.LastIndexOf(name, at - 1, StringComparison.OrdinalIgnoreCase))
            {
                var end = at + name.Length;
                if (!wholeWord || ((at == 0 || !char.IsLetter(line[at - 1])) && (end == line.Length || !char.IsLetter(line[end]))))
                {
                    return (at, end);
                }
            }

            return null;
        }
    }

    /// <summary>Between commas, brackets and dashes with blanks around them.</summary>
    [GeneratedRegex(@"(?:(?!\s[–—-]\s|(?<=\s)[–—-]\s)[^,;()\[\]])+", RegexOptions.CultureInvariant)]
    private static partial Regex LinePart();

    /// <summary>"in Butter gebraten", "mit Pfeffer": no food of its own.</summary>
    [GeneratedRegex(@"^\s*(?:mit|in|im|ohne|nach|für|zum|zur|auf|als|z\.\s?B|am\s+besten)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TellsHow();

    /// <summary>"z.B. Kasseler", "vom Kasseler", "nach Kasseler Art".</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:z\.\s?B\.|zum\s+Beispiel|beispielsweise|bspw\.?|am\s+(?:besten|liebsten)|vorzugsweise|idealerweise|bevorzugt|gerne?|etwa|also|hier|sprich|d\.\s?h\.|vo[mn]|als|wie|typ|nach(?!\s+(?:geschmack|belieben|wunsch|bedarf))|sog\.|sogenannte[nmrs]?|genannt)(?!\p{L})\s*(?:\p{L}+\s+)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ForExample();

    /// <summary>"in Scheiben geschnittener Kasseler": the shape of the cut.</summary>
    [GeneratedRegex(@"^\s*(?:in|im)\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InShape();

    /// <summary>"Kasseler Art".</summary>
    [GeneratedRegex(@"^[\s-]+Art(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ArtBehind();

    /// <summary>Between "mit" and its food: "etwas geräuchertem", "2 Scheiben", "Tiroler", but no noun of its own and no "vom".</summary>
    private const string OnlyAdjectives =
        $@"(?>(?:(?!{NounOfTheCut}\s)(?:\p{{Ll}}[\p{{L}}-]*e[mnrs]?|\p{{Lu}}[\p{{L}}-]*er|etwas|viel|wenig|extra)\s+)*)";

    /// <summary>Words that pass for an adjective in small letters, or have the ending of one ("mager") without being inflected.</summary>
    private const string NounOfTheCut =
        "(?i:scheiben?|streifen|tranchen?|w(?:ü|ue)rfeln?|st(?:ü|ue)cken?|h(?:ä|ae)lften?|ganzen|mitte|knochen|rippen|schwarten?|kruste|sehnen?|h(?:ä|ae)ute?n?|fettr(?:a|ä)nder|fette?|oder|ohne|pfannen?|ofen|suppen?|seiten?|mager|sauber|locker|trocken|mehr"
        + "|braten|grillen|kochen|schmoren|backen|garen)";

    private const string Portion = @"(?:(?:ca\.\s*)?[\d½¼¾][\d½¼¾./-]*\s*)?(?:(?i:k?g|dag|EL|TL|scheiben?|tranchen?|streifen|st(?:ü|ue)ck|w(?:ü|ue)rfeln?)\s+)?";

    /// <summary>Of a food behind "oder" and "und": "200 g", "ein Stück", "auch ca. 2 Scheiben".</summary>
    private const string AmountOrArticle =
        @"(?:(?i:auch|noch|nur|lieber)\s+)?(?:(?i:ca\.|etwa)\s*)?(?:(?:[\d½¼¾][\d½¼¾./-]*|(?i:eine?|einige|ein\s+paar)(?=\s))\s*(?:(?i:k?g|dag|EL|TL|scheiben?|tranchen?|streifen|w(?:ü|ue)rfel|st(?:ü|ue)cke?|p(?:ä|ae)ckchen|packung|handvoll)\s+)?)?";

    private const string AddedWith = @"(?<!\p{L})(?i:mit|dazu|samt|nebst|inkl\.?|inklusive)\s+";

    [GeneratedRegex(
        $@"(?:{AddedWith}{OnlyAdjectives}{Portion}|(?<!\p{{L}})(?i:zu|in|im)\s+){OnlyAdjectives}$"
        + $@"|(?:{AddedWith}|(?<!\p{{L}})(?i:in|im)\s+(?!(?i:scheiben|streifen|tranchen|w(?:ü|ue)rfeln?|st(?:ü|ue)cken?)\s))(?:(?!(?i:vo[mn]|als|wie|oder)\s)\S+\s+)+(?i:und|u\.|sowie|plus|[+&])\s+{Portion}{OnlyAdjectives}$"
        + $@"|(?<!\p{{L}})(?i:für)\s+{OnlyAdjectives}(?i:beef\s+)?$",
        RegexOptions.CultureInvariant)]
    private static partial Regex ComesWith();

    /// <summary>"zum Sauerbraten", "zum sofortigen Verbrauch", but not "zum Beispiel Kasseler" and "zum Kochen Kasseler".</summary>
    [GeneratedRegex(@"(?<!\p{L})zu[mr]\s+(?!beispiel)(?:(?!\p{L}*[mw]ischen)(?:\p{L}+(?:ig|lich|isch|sam|bar|los|(?<!i)er)|\p{L}*(?:kurz|lang|scharf|schnell|direkt))en\s+)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ForPurpose();

    /// <summary>"Anbraten", "Grillen".</summary>
    [GeneratedRegex("[elr]n$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Infinitive();

    /// <summary>"zum Braten oder Grillen Kasseler": "oder" joins the two purposes, but not in "zum Braten und etwas Speck".</summary>
    [GeneratedRegex(@"(?<!\p{L})zu[mr]\s+\p{L}+\s*(?:oder|und|bzw\.?|[/&+])\s*(?:zu[mr]\s+\p{L}+|(?-i:\p{Lu})\p{L}*[elr]n|(?:an|kurz)?braten|grillen|kochen|schmoren|backen|garen)\s+(?:\p{L}+\s+)*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoinedPurpose();

    /// <summary>"zum Kochen Kasseler": the purpose has its word, what follows is said of the cut.</summary>
    [GeneratedRegex(@"(?<!\p{L})zu[mr]\s+(?:\p{L}+\s+)+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BehindPurpose();

    /// <summary>"in dünne Scheiben Speck" of "in dünne Scheiben Speck gewickelt".</summary>
    [GeneratedRegex(@"(?<!\p{L})in\s(?:\p{L}+\s+)*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WrappedInSlices();

    [GeneratedRegex(@"^\s+(?:ein|um)?ge(?:wickelt|h(?:ü|ue)llt|schlagen)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Wrapped();

    /// <summary>"200 ml Fond vom Kalb".</summary>
    [GeneratedRegex(@"(?:br(?:ü|ue)he|fond|sauce|so(?:ß|ss)e|schmalz)\s+vo[mn]\s+(?:\p{L}+\s+)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BrothOf();

    /// <summary>"in Fett vom Schwein", "mit 200 g Knochen vom Kalb".</summary>
    [GeneratedRegex($@"(?<!\p{{L}})(?i:in|mit(?=\s+\d))\s+{Portion}{OnlyAdjectives}(?i:\p{{L}}*(?:fett|knochen)\s+vo[mn])\s+(?:\p{{L}}+\s+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex AddedBonesOrFatOf();

    /// <summary>
    /// "200 g Knochen vom Kalb", "und Fett vom Schwein" right behind the cut, but not "ohne Knochen vom Schwein" and "ohne Haut
    /// und Knochen vom Schwein": there they are those of the cut.
    /// </summary>
    [GeneratedRegex($@"(?:^\s*(?:{FoodJoinerWords})?|(?:{FoodJoinerWords})(?=\s*\d))\s*{Portion}{OnlyAdjectives}(?i:\p{{L}}*(?:fett|knochen)\s+vo[mn])\s+(?:\p{{L}}+\s+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex BonesOf();

    /// <summary>"in", "im" or "auf" with no word behind it that starts something else.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:in|im|auf)\s+(?:(?!(?:mit|dazu|samt|nebst|inkl\.?|inklusive|ohne|kein(?:e[nmrs]?)?)\s)\S+\s+)*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InOrOn();

    [GeneratedRegex("^(?:\\p{L}*essig|salz|buttermilch|soja(?:sauce|so(?:ß|ss)e))$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Steeping();

    /// <summary>"kein", "ohne sichtbare", but not "ohne knochen", where a recipe in small letters goes on with a new word.</summary>
    [GeneratedRegex($@"(?<!\p{{L}})(?i:kein(?:e[nmrs]?)?|nicht|ohne)\s+(?:(?!{NounOfTheCut}\s)\p{{Ll}}+e[mnrs]?\s+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex RuledOut();

    /// <summary>
    /// Only an amount and words that describe, from the start or behind a word that joins or adds: "2 Scheiben", "dünn
    /// geschnittener", "und etwas", "auf Tiroler", "4 Scheiben Parma". A preposition or a noun starts a phrase of the cut ("am Stück", "bis 1 kg").
    /// </summary>
    [GeneratedRegex($$"""
        (?:(?:^|(?<!\p{L})(?i:mit|dazu|samt|nebst|inkl\.?|inklusive|auf|unter|kein(?:e[nmrs]?)?)(?!\p{L}))\s*
            (?>(?:(?!(?i:am|an|aus|bei|beim|bis|f(?:ü|ue)r|im|in|nach|ohne|von|vom|zu|zum|zur|als|wie|und|oder|knochen|fett|haut)(?!\p{L}))
               (?:Ca\.?|ca\.|[\d½¼¾][\d½¼¾.,/–-]*(?:\s*\p{L}+\.?)?|\p{Ll}[\p{L}-]*|\p{Lu}[\p{L}-]*er|(?:Scheibe|Tranche|Streife|Würfel|Stück|Päckchen|Packung|Handvoll)n?)\s+)*)
        |(?:{{FoodJoinerWords}})(?!(?<=(?<!\p{L})(?i:in|im|am)\s.*)\D*(?i:scheiben?|tranchen?|streifen|w(?:ü|ue)rfeln?|st(?:ü|ue)cken?)\s)\s*
            {{AmountOrArticle}}(?:(?i:d(?:ü|ue)nn|dick|fein|grob|frisch|leicht|gut|roh)\s+)?{{OnlyAdjectives}}(?:(?i:scheiben?|tranchen?|streifen|w(?:ü|ue)rfel)\s+)?{{OnlyAdjectives}})
        (?:(?<=\d\s*(?:g|kg|Scheiben?|Tranchen?|Packung|Päckchen)\s+)(?!(?:Knochen|Fett|Haut|Stücke?)\s)\p{Lu}[\p{L}-]+\s+)?$
        """, RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex OpensAFood();

    /// <summary>"in Streifen oder vom Schwein".</summary>
    [GeneratedRegex($@"(?:{FoodJoinerWords})\s+vo[mn]\s+(?:\p{{L}}+\s+)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoinedOrigin();

    /// <summary>
    /// "oder Lamm", "und 200 g mageres Lamm", "oder Filet vom Lamm". Any other word in between ("ohne Haut und Schwarte vom
    /// Schwein", "frisch und mager Schwein") shows that the joiner joins two descriptions of the cut.
    /// </summary>
    [GeneratedRegex($@"(?:{FoodJoinerWords})\s*{AmountOrArticle}{OnlyAdjectives}(?:(?<cut>\p{{L}}+)\s+(?i:vo[mn])\s+{OnlyAdjectives})?$", RegexOptions.CultureInvariant)]
    private static partial Regex JoinedDirectly();

    private const string FoodJoinerWords = @"(?<!\p{L})(?i:oder|od\.|und|u\.|sowie|plus|bzw\.?|beziehungsweise|statt|alternativ|ersatzweise|wahlweise)(?!\p{L})|[+/&]";

    /// <summary>"oder Haxe vom Kalb": a meat of its own, unlike "und Schwarte vom Schwein".</summary>
    [GeneratedRegex("^(?:hax(?:en?|n)|h(?:ä|ae)xle|stelzen?|wade|keulen?|schenkel|rippchen|spareribs|leber|herz|nieren?|zunge|hack(?:fleisch)?|fleisch|steaks?|filets?|schnitzel|gulasch)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PartOfAnAnimal();

    [GeneratedRegex(FoodJoinerWords, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InsteadOrAsWell();

    [GeneratedRegex($"[,;]|{FoodJoinerWords}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoinedTo();

    [GeneratedRegex("speck|bacon", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Bacon();

    [GeneratedRegex("speck|bacon|schinken|coppa|pancetta|guanciale|prosciutto", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HamOrBacon();

    [GeneratedRegex("^(?:speck|schinken)(?:w(?:ü|ue)rfel|streifen|scheiben)?$|^(?:roh|koch)schinken$|^bacon$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PlainBacon();

    [GeneratedRegex("^(?:schweine?)?schinken$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PlainHam();

    private const string PorkCut = "(?:schweine?)?(?:schulter|keule|nacken|hals|r(?:ü|ue)cken|lende|filet|bauch|nuss|oberschale|unterschale|h(?:ü|ue)fte|kotelett)";

    [GeneratedRegex($@"(?:(?<!\p{{L}})(?:aus\s+dem|vom|frische[nmrs]?)\s+|(?<!\p{{L}}){PorkCut}\s*(?:oder|bzw\.?|/)\s*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FreshInFront();

    [GeneratedRegex($@"^\s*(?:oder|bzw\.?|/)\s*{PorkCut}(?!\p{{L}})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OrACut();

    [GeneratedRegex("^strau(?:ß|ss)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Ostrich();

    [GeneratedRegex(@"(?:\d|½|(?<!\p{L})(?:einen?|kl(?:\.|einer)|gr(?:\.|o(?:ß|ss)er)|halber))\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Bunch();

    /// <summary>The next word that is no adjective: "Strauß glatte Petersilie".</summary>
    [GeneratedRegex(@"^\s+(?:\p{L}+e[nrs]?\s+)*(?<word>\p{L}+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WordBehind();

    /// <summary>Products no list has to know as a meat.</summary>
    [GeneratedRegex("""
        [ck]a(?:ss|ß)e?ler|rippli|sch(?:ä|ae|ü|ue)uf(?:ele?|eli|erl)|sch(?:ü|ue)fel[ei]|sauerbraten|pastrami|bresaola|cecina|mostbr(?:ö|oe)ckli|coppa|capocollo|lonz(?:a|ino)|culatello
        |pancetta|guanciale|prosciutto|jerky|biltong|b(?:ü|ue)ndnerfleisch|(?:trocken|d(?:ö|oe)rr|rauch|r(?:ä|ae)ucher|p(?:ö|oe)kel|salz)fleisch
        |^(?:(?:roh|rind(?:er|s)|kalbs?|schwein[es]?)-?)?(?:selch|sur(?:fleisch|braten|karree|kotelett|schnitzel|haxe|stelze|r(?:ü|ue)cken|schulter|bauch|ripperl))|teilsames|embuchado|^serrano(?:-?schinken)?$|^lardo$
        |fr(?:ü|ue)hst(?:ü|ue)cksfleisch|aufschnitt|^lyoner|leberk(?:ä|ae)se?|sucuk|past[iı]rma|basturma|^salada$
        |^ge(?:selcht|r(?:ä|ae)uchert|p(?:ö|oe)kelt|surt)es$|^(?:corned|cured|smoked)(?:-?beef)?$|merguez|salsiccia|chorizo|cabanossi|landj(?:ä|ae)ger|mortadella|cervelat|schinkli
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex KeptProduct();

    [GeneratedRegex("""
        bacon|speck|schinken(?!braten|schnitzel|steak|gulasch)|wurst|w(?:ü|ue)rst|salami|selch|r(?:ä|ae)ucher|rauch|p(?:ö|oe)kel
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex KeptWordPart();

    /// <summary>Only in a bracket, behind a comma it is a second food: "Rumpsteak, Lachs".</summary>
    [GeneratedRegex("^(?:thunfisch|lachs|schwertfisch|heilbutt|tuna|salmon)(?:steaks?|filets?)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FishSteak();

    /// <summary>"wilder Thymian" is no game.</summary>
    [GeneratedRegex("^wilde[mnrs]?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OnlyWild();

    [GeneratedRegex("fleisch(?:es)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WithoutFleisch();

    /// <summary>"Schweinehüfte", "Lammkeule".</summary>
    [GeneratedRegex("^" + Animals, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AnimalInFront();

    /// <summary>
    /// Animals the word lists have no entry for, breeds that mean pork, and English names. Apart from <see cref="Animals"/>,
    /// which also decides whether two words are the same food.
    /// </summary>
    [GeneratedRegex("""
        ^(?:strau(?:ß|ss)(?:en.*)?|(?:elch|rentier|k(?:ä|ae)nguru|springbock|kudu|antilope|oryx|g(?:ä|ae|e)mse|gams|steinbock|mufflon|gitzi|zebra|krokodil|kamel|esel|lama|alpaka
        |mangali(?:tz|c)a|duroc|ib(?:é|e)rico|hammel|heidschnucke|frischling|fohlen|sauen|bentheimer|(?:schw(?:ä|ae)bisch-)?h(?:ä|ae)llisch).*
        |\p{L}{2,}(?:wild|ferkel|schwein)(?:e?s|fleisch)?|\p{L}{3,}lamm(?:s|fleisch)?|widder|keiler|sau|yak|pata|kitz(?:fleisch|keule|r(?:ü|ue)cken)?|emu
        |pork|veal|lamb|mutton|venison|turkey|chicken|duck|goose|goat|rabbit|ostrich|kangaroo|boar|deer|elk|moose|reindeer|horse)$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex RareOrForeignAnimal();
}
