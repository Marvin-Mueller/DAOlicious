using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Everyday staples the SIGHI list rates only under a group entry: flour and noodles under
/// "Getreide" and "Teigwaren", plain milk under "pasteurisierte Milch", fresh and minced meat,
/// neutral oils and fats. Only where the list's own group entry covers the food; nut, seed and
/// olive oils, processed meat and generic "Fett" stay out on purpose.
/// </summary>
public sealed partial class SighiProfileRepository
{
    private const string FreshPoultry = "geflügelfleisch frisch";
    private const string FreshBeef = "rindfleisch frisch";
    private const string FreshPork = "schweinefleisch frisch";
    private const string FreshMutton = "schaffleisch";
    private const string MincedMeat = "hackfleisch vorverpackt";

    /// <summary>Whole names of staples → the SIGHI group entry that covers them.</summary>
    private static readonly Dictionary<string, string> StapleAliases = new(StringComparer.Ordinal)
    {
        // Grain flours (wheat, spelt, rye); buckwheat, rice and legume flours are not "Getreide" here.
        ["mehl"] = "getreide",
        ["weizenmehl"] = "getreide",
        ["dinkelmehl"] = "getreide",
        ["roggenmehl"] = "getreide",
        ["vollkornmehl"] = "getreide",
        ["weizenvollkornmehl"] = "getreide",
        ["dinkelvollkornmehl"] = "getreide",
        ["weissmehl"] = "getreide",
        ["weißmehl"] = "getreide",
        ["halbweissmehl"] = "getreide",
        ["ruchmehl"] = "getreide",
        ["zopfmehl"] = "getreide",
        // Wheat noodles; glass, rice, soba and potato noodles are no "Teigwaren" of grain.
        ["nudeln"] = "teigwaren",
        ["bandnudeln"] = "teigwaren",
        ["eiernudeln"] = "teigwaren",
        ["mie-nudeln"] = "teigwaren",
        ["mie nudeln"] = "teigwaren",
        ["mienudeln"] = "teigwaren",
        ["vollkornnudeln"] = "teigwaren",
        ["spiralnudeln"] = "teigwaren",
        ["spaghetti"] = "teigwaren",
        ["penne"] = "teigwaren",
        ["fusilli"] = "teigwaren",
        ["farfalle"] = "teigwaren",
        ["rigatoni"] = "teigwaren",
        ["makkaroni"] = "teigwaren",
        ["maccheroni"] = "teigwaren",
        ["tagliatelle"] = "teigwaren",
        ["linguine"] = "teigwaren",
        ["lasagneplatten"] = "teigwaren",
        ["hörnli"] = "teigwaren",
        // Shop milk is pasteurised or UHT (raw milk is its own entry, "Rohmilch").
        ["milch"] = "pasteurisierte milch",
        ["vollmilch"] = "pasteurisierte milch",
        ["frischmilch"] = "pasteurisierte milch",
        ["fettarme milch"] = "pasteurisierte milch",
        ["magermilch"] = "pasteurisierte milch",
        ["laktosefreie milch"] = "pasteurisierte milch",
        // Fresh meat by animal; freshness flag comes with the entry.
        ["rindfleisch"] = FreshBeef,
        ["schweinefleisch"] = FreshPork,
        ["hähnchenfleisch"] = FreshPoultry,
        ["hühnerfleisch"] = FreshPoultry,
        ["putenfleisch"] = FreshPoultry,
        ["geflügel"] = FreshPoultry,
        ["hähnchen"] = FreshPoultry,
        ["hühnchen"] = FreshPoultry,
        ["huhn"] = FreshPoultry,
        ["suppenhuhn"] = FreshPoultry,
        ["poulet"] = FreshPoultry,
        ["lammfleisch"] = FreshMutton,
        ["hackfleisch"] = MincedMeat,
        ["hack"] = MincedMeat,
        ["gemischtes hackfleisch"] = MincedMeat,
        ["hackfleisch gemischt"] = MincedMeat,
        // Neutral oils and plain fats (nut oils differ: "Walnussöl" is its own entry).
        ["öl"] = "pflanzenöl",
        ["speiseöl"] = "pflanzenöl",
        ["neutrales öl"] = "pflanzenöl",
        ["bratöl"] = "pflanzenöl",
        ["rapsöl"] = "pflanzenöl",
        ["sonnenblumenöl"] = "pflanzenöl",
        ["margarine"] = "pflanzliche fette",
        ["kokosfett"] = "pflanzliche fette",
        ["schweineschmalz"] = "tierische fette",
        ["gänseschmalz"] = "tierische fette",
        ["schmalz"] = "tierische fette",
        ["rindertalg"] = "tierische fette",
    };

    /// <summary>Animal word at the start of a meat cut ("Hähnchen|brustfilet", "Rinder|hack").</summary>
    private static readonly Dictionary<string, string> MeatStems = new(StringComparer.Ordinal)
    {
        ["hähnchen"] = FreshPoultry,
        ["hühnchen"] = FreshPoultry,
        ["hühner"] = FreshPoultry,
        ["huhn"] = FreshPoultry,
        ["puten"] = FreshPoultry,
        ["pute"] = FreshPoultry,
        ["poulet"] = FreshPoultry,
        ["geflügel"] = FreshPoultry,
        ["rinder"] = FreshBeef,
        ["rind"] = FreshBeef,
        ["schweine"] = FreshPork,
        ["schwein"] = FreshPork,
        ["lamm"] = FreshMutton,
    };

    /// <summary>Fresh cuts, longest first so "brustfilet" wins over "filet".</summary>
    private static readonly string[] MeatCuts =
    [
        "oberschenkelfilets", "oberschenkelfilet", "brustfilets", "brustfilet", "innenfilet",
        "oberschenkel", "geschnetzeltes", "schnitzel", "schenkel", "keulen", "keule", "filets",
        "filet", "brust", "braten", "gulasch", "steaks", "steak", "fleisch",
    ];

    private static readonly string[] MinceCuts = ["hackfleisch", "hack"];

    /// <summary>Plant parts after the food ("Knoblauch|zehen"): the food itself is listed.</summary>
    private static readonly string[] PlantParts = ["zehen", "zehe", "knollen", "knolle"];

    /// <summary>Flour grades after the name: "Weizenmehl Type 405", "Dinkelmehl Typ 630".</summary>
    [GeneratedRegex(@"\s+typ(e)?\s*\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex FlourGrade();

    /// <summary>
    /// Histamine profile of an everyday staple through the SIGHI group entry that covers it,
    /// by whole name or by a part word after the food. null when none applies.
    /// </summary>
    private HistamineProfile? StapleHistamine(string name) =>
        StapleKey(name) is { } key && _sighiIndex.TryGetValue(key, out var entry) ? MapHistamine(entry) : null;

    /// <summary>The SIGHI key a staple resolves to, or null (exposed for tests).</summary>
    public string? StapleKey(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        var name = FlourGrade().Replace(Normalize(canonicalName), string.Empty);
        if (StapleAliases.TryGetValue(name, out var alias))
        {
            return alias;
        }

        if (name.Contains(' ', StringComparison.Ordinal))
        {
            return null;
        }

        var word = name.Replace("-", string.Empty, StringComparison.Ordinal);
        if (PlantParts.FirstOrDefault(p => word.Length > p.Length + 3 && word.EndsWith(p, StringComparison.Ordinal)) is { } part
            && _sighiIndex.ContainsKey(word[..^part.Length]))
        {
            return word[..^part.Length];
        }

        var stem = MeatStems.Keys.Where(s => word.StartsWith(s, StringComparison.Ordinal))
            .OrderByDescending(s => s.Length)
            .FirstOrDefault();
        if (stem is null)
        {
            return null;
        }

        var cut = word[stem.Length..];
        return cut switch
        {
            _ when MinceCuts.Contains(cut, StringComparer.Ordinal) => MincedMeat,
            _ when MeatCuts.Contains(cut, StringComparer.Ordinal) => MeatStems[stem],
            _ => null,
        };
    }
}
