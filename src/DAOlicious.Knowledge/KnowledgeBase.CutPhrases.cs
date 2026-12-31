using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// The phrases around the words behind a cut of meat ("mit etwas", "ohne Haut und", "in Scheiben"): whether they add a
/// food of its own or say something of the cut (KnowledgeBase.CutContradicted.cs).
/// </summary>
public sealed partial class KnowledgeBase
{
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
        + "|metzger|fleischer|braten|grillen|kochen|schmoren|backen|garen|haxen?|keulen?|wade|zunge|nieren?|stelzen?)";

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

    /// <summary>"in Salz und Zucker".</summary>
    [GeneratedRegex(@"^\s*(?:(?:und|[+&])\s+\p{L}+\s*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AtMostASecondFood();

    /// <summary>"kein", "ohne sichtbare", but not "ohne knochen", where a recipe in small letters goes on with a new word.</summary>
    [GeneratedRegex($@"(?<!\p{{L}})(?i:kein(?:e[nmrs]?)?|nicht|ohne)\s+(?:(?!{NounOfTheCut}\s)\p{{Ll}}+e[mnrs]?\s+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex RuledOut();

    /// <summary>
    /// Only an amount and words that describe, from the start or behind a word that joins or adds: "2 Scheiben", "dünn
    /// geschnittener", "und etwas", "auf Tiroler", "4 Scheiben Parma". A preposition or a noun starts a phrase of the cut ("am Stück", "bis 1 kg").
    /// </summary>
    [GeneratedRegex($$"""
        (?:(?:^|(?<!\p{L})(?i:mit|dazu|samt|nebst|inkl\.?|inklusive|auf|unter|kein(?:e[nmrs]?)?)(?!\p{L}))\s*
            (?>(?:(?!(?i:am|an|aus|bei|beim|bis|f(?:ü|ue)r|im|in|nach|ohne|von|vom|zu|zum|zur|als|wie|und|oder|knochen|fett|haut|metzger|fleischer)(?!\p{L}))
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
}
