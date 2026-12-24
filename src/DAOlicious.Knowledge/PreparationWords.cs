using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// What the cook does with a food, written where the name of another food could stand: the parser turns
/// "Ei, verquirlt mit Milch" into "ei und verquirlt mit milch". Told by the form of the word, because any verb
/// can stand there. Only uninflected words: "gehacktes" and "geschnetzeltes" are meat. Ingest only.
/// </summary>
internal static partial class PreparationWords
{
    /// <summary>
    /// The food of a text without the preparation behind it, and that preparation:
    /// "mehl fein gesiebt" → "mehl" and "fein", "gesiebt". The food is empty when the text names none.
    /// </summary>
    public static (string Food, IReadOnlyList<string> Words) Split(string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var end = words.Length;
        while (end > 0 && (Is(words[end - 1]) || Joint().IsMatch(words[end - 1])))
        {
            end--;
        }

        List<string> said = [.. words[end..].Where(w => !Joint().IsMatch(w)).Select(w => w.Trim(','))];
        return (string.Join(' ', words[..end]), [.. said.Where((w, i) => i == 0 || said[i - 1] != "nicht" || !ChangesTheFood(w))]);
    }

    /// <summary>Whether the word, with or without its ending, says only what was done to a food ("getrocknete").</summary>
    public static bool Describes(string word) =>
        NutritionKnowledge.AdjectiveEndings.Prepend(string.Empty)
            .Any(e => word.EndsWith(e, StringComparison.Ordinal) && Is(word[..^e.Length]));

    /// <summary>Whether the word makes another food of the one it belongs to, so it must stay with it.</summary>
    public static bool ChangesTheFood(string word) => Changing().IsMatch(word);

    /// <summary>The same for a word with its ending, which comes off ("geräucherten" → "geräuchert"); null for any other word.</summary>
    public static string? ChangedState(string word) =>
        NutritionKnowledge.AdjectiveEndings.Prepend(string.Empty)
            .Where(e => word.EndsWith(e, StringComparison.Ordinal)).Select(e => word[..^e.Length]).FirstOrDefault(ChangesTheFood);

    /// <summary>Whether the word names a state the food got without another food, unlike "mariniert".</summary>
    public static bool IsSmokedOrDried(string word) => SmokedOrDried().IsMatch(word);

    private static bool Is(string word) =>
        word.TrimEnd(',') is var bare && (ChangesTheFood(bare) || HowWord().IsMatch(bare) || StrongParticiple().IsMatch(bare) || WeakParticiple().IsMatch(bare));

    [GeneratedRegex("^(?:und|oder|&|,)$", RegexOptions.CultureInvariant)]
    private static partial Regex Joint();

    [GeneratedRegex(@"(?<!^un)(?:eingelegt|eingemacht|mariniert|gebeizt|ger(?:ä|ae)uchert|gep(?:ö|oe)kelt|fermentiert|vergoren|gegoren|ges(?:ä|ae)uert|getrocknet|ged(?:ö|oe)rrt|gereift|konserviert|kandiert|paniert)$", RegexOptions.CultureInvariant)]
    private static partial Regex Changing();

    [GeneratedRegex(@"(?<!^un)(?:ger(?:ä|ae)uchert|getrocknet|ged(?:ö|oe)rrt|gereift)$", RegexOptions.CultureInvariant)]
    private static partial Regex SmokedOrDried();

    /// <summary>
    /// "mit gewürztem und gesalzenem Lachs" leaves "gewürztem" on its own, the only inflected words that name no food
    /// there: "mit Gehacktem" is meat.
    /// </summary>
    [GeneratedRegex("""
        ^(?:zusammen|nicht|fertig|gut|fein|grob|leicht|kräftig|kurz|lang|schnell|langsam|warm|lauwarm|kalt|hei(?:ss|ß)|etwas|sehr|ganz|halb|dann|danach
        |glatt|schaumig|cremig|steif|glasig|sämig|geschmeidig|luftig|flach|kross|goldgelb|reichlich|gro(?:ss|ß)zügig|gründlich|vorsichtig|sorgfältig|locker|gleichmä(?:ss|ß)ig|direkt|gleich|sofort|bereits|schon|frisch|roh
        |(?:gewürzt|gepfeffert|gesalzen|gezuckert)e[mnr]|klein|gro(?:ss|ß)|dünn|dick|weich|hart|scharf|mild|süss|süß|knusprig|goldbraun|evtl\.?|eventuell|ggf\.?|abwechselnd|portionsweise|rundherum
        |miteinander|gemeinsam|zuerst|zunächst|zuletzt|anschlie(?:ss|ß)end|schlie(?:ss|ß)lich|nochmals?|erneut|wieder|vorher|separat|getrennt|extra|optional
        |eiskalt|zimmerwarm|handwarm|gar|bissfest|weichgekocht|durch|darin|daran|darauf|darunter|darüber)$
        """, RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex HowWord();

    /// <summary>The strong verbs are a closed class; any other word in "-en" may be a food ("gersten", "bergkräutern").</summary>
    [GeneratedRegex("""
        ^\p{L}*(?:ge|be|ver|zer|ent|über|unter|um)(?:schnitten|brochen|braten|backen|gossen|rieben|sotten|nommen|geben|bunden|schmolzen|schlagen
        |rissen|strichen|stochen|zogen|froren|waschen|salzen|mahlen|hoben|lassen|goren|wunden|schoben|fangen|schwungen|wiesen|worfen|halten|dorben|trieben)$
        """, RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex StrongParticiple();

    /// <summary>
    /// "gewürzt", "abgeschmeckt", "bestreut", "verquirlt", "püriert". The look-behind leaves out foods that end the
    /// same way ("gemüsesaft"), the look-aheads those that start so ("gerstenmalzextrakt", "vermut", "zervelat").
    /// At most three parts in front: "dazu" is also "da" and "zu", so any number of them could be read in too many ways.
    /// </summary>
    [GeneratedRegex("""
        ^(?:
            (?:ab|an|auf|aus|bei|durch|ein|unter|über|um|vor|nach|zu|her|hin|da|dar|dazu|hinzu|zusammen|fertig|selbst|hoch|tief
              |fein|grob|klein|hart|weich|warm|kalt|kurz|gut|leicht|frisch|halb|glatt|mit|weiter|wieder|gar|dick|dünn|gefrier){0,3}
            (?:ge(?!ramont|heimrat|frier|müse|flügel|rst|treide|würz(?!t$)|bäck|lee|lat|lb|birg|tränk|richt$|wicht$|iss|iß|ms)\p{L}{2,}t|ver(?!mut|mout|vein|jus)\p{L}{2,}t|er(?:hitz|wärm|kalt|kält|weich|starr|gänz|setz|höh|neuer)e?t)
          | be(?:streu|streich|stäub|träufel|deck|leg|mehl|spritz|sprüh|netz|schicht|handel|pinsel|tupf|zucker|füll|reit|gleit|krön|feuchte)\p{L}*t
          | (?:zer(?!vela)|ent(?!en|re)|über|unter|um)\p{L}{2,}t
          | \p{L}{2,}iert
        )(?<!saft|obst|most|kost|mett|wurst|brot|kraut|frucht|brust|extrakt|joghurt|jogurt|kompott|spinat|salat|gericht|fett|haut|hecht|biskuit|spekulat|zimt|konzentrat|sekt|sorbet)$
        """, RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex WeakParticiple();
}
