using System.Text.RegularExpressions;

namespace DAOlicious.Data;

/// <content>Amounts and shares of a left-out food: cut alone, they would belong to the next one.</content>
public static partial class StepLeaveOut
{
    /// <summary>
    /// An amount or a share right before the mention: "200 g |Gouda", "2 kleine Dosen |Tomaten", "Die Hälfte |des
    /// Goudas", "Den Rest vom |Gouda", "half of |the Gouda".
    /// </summary>
    [GeneratedRegex(@"(?:[\d½¼¾⅓⅔⅛]\S*(?:\s+\p{L}+\.?){0,2}"
        + @"|(?<!\p{L})(?:Hälfte|Drittel|Viertel|Teil|Teile|Rest|Prise|Prisen|Stück|Handvoll|Schuss|Spritzer|Bund|Dose|Becher|Glas|Packung|Esslöffel|Teelöffel|EL|TL"
        + @"|wenig|viel|mehr|zwei|drei|vier|half|third|quarter|rest|part|pinch|handful|piece|mitad|tercio|cuarto|resto|parte|pizca|puñado|trozo))"
        + @"(?:\s+(?:vom|von|of|de|del))?\s+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Share();

    /// <summary>A mention with the article that hangs it on the noun before: "des Goudas", "der Zitrone".</summary>
    [GeneratedRegex(@"^de[sr]\s", RegexOptions.CultureInvariant)]
    private static partial Regex Genitive();

    /// <summary>"Den Saft |der Zitrone".</summary>
    [GeneratedRegex(@"\s\p{Lu}\p{L}+\s+$", RegexOptions.CultureInvariant)]
    private static partial Regex NounBefore();
}
