using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>The words that tell of a can or jar, its content and what the content lies in.</summary>
internal static partial class CannedFish
{
    /// <summary>"Döschen", "Büchsli", "Gläschen"</summary>
    private const string SmallPack = "(?:d(?:ö|oe)s|b(?:ü|ue)chs|gl(?:ä|ae)s)(?:chen|li)";

    [GeneratedRegex($@"dose|b(?:ü|ue)chse|konserve|gl(?:as|äser|aeser)|\bgl\b|{SmallPack}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PackStem();

    /// <summary>"Dose", "400-g-Dose", "Konservendosen", "Dosenware", but neither "Tomatendose" nor "Dosentomaten".</summary>
    [GeneratedRegex($"""
        ^(?:\d+-?)?(?:k?g-)?(?:konserven|fisch|blech|weißblech|weissblech|schraub|einmach|weck|mini)?-?
        (?:dosen?|b(?:ü|ue)chsen?|konserven?|gl(?:as|äsern?|aesern?)?|{SmallPack})(?:-?ware|-?fisch|-?inhalt)?$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Pack();

    /// <summary>"Dosen-Forelle", "Büchsenlachs".</summary>
    [GeneratedRegex("^(?:dosen|b(?:ü|ue)chsen|konserven)-?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PackInFront();

    [GeneratedRegex("^(?:auf|in|ins)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Into();

    [GeneratedRegex("^gl(?:ä|ae)s(?:er|chen)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Glasses();

    [GeneratedRegex("gl(?:as|äsern?|aesern?|(?:ä|ae)s(?:chen|li))|^gl$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Jar();

    [GeneratedRegex($@"((?<!\p{{L}})(?:dosen?|b(?:ü|ue)chsen?|konserven?|gl(?:as|äsern?|aesern?)|{SmallPack}))\s*(?:[/,:]\s*)?(?:(?:à|a|je|zu|von|ca\.?|etwa|mit)\s+)*[\d.,½¼¾–-]+\s*(?:g|gr|gramm|kg|ml)(?!\p{{L}})\.?(?:\s*(?:abtropfgewicht|füllgewicht|füllmenge|netto|abgetropft))?\s*,?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Size();

    [GeneratedRegex(@"[\p{L}\d]+(?:-[\p{L}\d]+)*|[^\s\p{L}\d]", RegexOptions.CultureInvariant)]
    private static partial Regex Token();

    /// <summary>Where the food of a pack in front ends.</summary>
    [GeneratedRegex(@"^(?:[,;:()\[\]/+&–—-]|und|oder|sowie|plus|bzw|mit|samt|nebst|zu[mr]?|für)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Stop();

    /// <summary>What joins the things a food lies in: "in Öl <b>und</b> Kräutern eingelegte".</summary>
    [GeneratedRegex("^(?:[,/&+]|und|oder|sowie)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Joiner();

    [GeneratedRegex("^(?:oder|bzw|beziehungsweise|/)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Or();

    /// <summary>What says that the next food has nothing to do with the pack: "oder <b>frische</b> Forelle", "oder <b>eine</b> Forelle".</summary>
    [GeneratedRegex("^(?:eine?[nmrs]?|(?:fang)?frische?[nmrs]?|tk|tiefgek(?:ü|ue)hlte?[nmrs]?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OnItsOwn();

    [GeneratedRegex("^(?:je|jeweils|beides?|alles)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Each();

    [GeneratedRegex("^(?:aus|in|im|von|vom)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Origin();

    [GeneratedRegex("^(?:der|dem|den|die|das|einer?|einem|kleinen?|gro(?:ß|ss)en?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Article();

    [GeneratedRegex("^(?:nicht|kein(?:e[nmrs]?)?|ohne|statt|anstatt|weder|noch|nie|für)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Negation();

    [GeneratedRegex("^(?:in|im)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Medium();

    /// <summary>"eingelegte", "eingekochter", "marinierten", "haltbar gemachte" in front of a food.</summary>
    [GeneratedRegex(@"^\p{L}*(?:ge\p{L}+(?:t|en)|iert)e[nmrs]?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Kept();

    /// <summary>A word in front of what the food lies in: "in <b>nativem</b> olivenöl", "in <b>würziger</b> sauce".</summary>
    [GeneratedRegex(@"^\p{L}+e[mr]$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Adjective();

    /// <summary>What says that the food behind it is not in the pack: "ohne Öl", "statt Öl", "aus Öl abgetropft".</summary>
    [GeneratedRegex("^(?:ohne|statt|anstatt|aus)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Without();

    [GeneratedRegex("^mit$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Company();
}
