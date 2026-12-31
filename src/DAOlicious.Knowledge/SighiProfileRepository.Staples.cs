using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Staples by the SIGHI entry that covers them: the whole name through the alias table
/// (SighiProfileRepository.Aliases.cs), else a part word after the food in one compound word
/// ("Knoblauch|zehen", "Hähnchen|brustfilet", "Rinder|hack"). Processed meat stays out.
/// </summary>
public sealed partial class SighiProfileRepository
{
    private const string FreshPoultry = "geflügelfleisch frisch";
    private const string FreshBeef = "rindfleisch frisch";
    private const string FreshPork = "schweinefleisch frisch";
    private const string FreshMutton = "schaffleisch";
    private const string FreshVeal = "kalbfleisch frisch";
    private const string FreshDuck = "ente";
    private const string FreshWildBoar = "wildschwein frisch";
    private const string Game = "wildfleisch";
    private const string Venison = "hirschfleisch";
    private const string RoeDeer = "rehfleisch";
    private const string MincedMeat = "hackfleisch vorverpackt";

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
        ["rinds"] = FreshBeef,
        ["rind"] = FreshBeef,
        ["schweine"] = FreshPork,
        ["schweins"] = FreshPork,
        ["schwein"] = FreshPork,
        ["lamm"] = FreshMutton,
        ["kalbs"] = FreshVeal,
        ["kalb"] = FreshVeal,
        ["enten"] = FreshDuck,
        ["wildschwein"] = FreshWildBoar,
        ["wild"] = Game,
        ["hirsch"] = Venison,
        ["hirschkalb"] = Venison,
        ["hirschkalbs"] = Venison,
        ["reh"] = RoeDeer,
        ["wildhasen"] = Game,
        ["feldhasen"] = Game,
        ["wildtauben"] = Game,
        ["ringeltauben"] = Game,
        ["wildgans"] = Game,
        ["wildgänse"] = Game,
    };

    /// <summary>Fresh cuts, longest first so "brustfilet" wins over "filet".</summary>
    private static readonly string[] MeatCuts =
    [
        "oberschenkelfilets", "oberschenkelfilet", "brustfilets", "brustfilet", "innenfilet",
        "oberschenkel", "geschnetzeltes", "schnitzel", "schenkel", "keulen", "keule", "filets",
        "filet", "brust", "brüste", "brüstli", "braten", "gulasch", "steaks", "steak", "fleisch",
        "huftsteaks", "huftsteak", "hüftsteaks", "hüftsteak", "huft", "hüfte", "hohrücken",
        "ragout", "medaillon", "medaillons",
    ];

    /// <summary>
    /// Fresh cuts whose name also stands for what is made of them ("Schweinerücken (Kasseler)"). Shanks and ribs stay out,
    /// they are cured more often than not, and so does "Pfeffer": marinated in wine and vinegar.
    /// </summary>
    private static readonly string[] CutsAlsoSoldKept =
    [
        "rücken", "rückenfilet", "rückenfilets", "rückensteak", "rückensteaks", "schulter", "schulterbraten",
        "plätzli", "kotelett", "koteletts", "kotelette", "karree", "karrees", "lende", "lenden", "nacken",
        "nackensteak", "nackensteaks", "nackenbraten", "hals", "hochrippe", "nierstück", "tafelspitz", "beinscheibe",
        "beinscheiben", "filetsteak", "filetsteaks", "rumpsteak", "rumpsteaks", "ribeye", "ribeyes", "ribeyesteak",
        "ribeyesteaks", "entrecôte", "entrecôtes", "entrecote", "entrecotes",
    ];

    private static readonly string[] CutsOnlyOfBeef =
        ["roastbeef", "rumpsteak", "rumpsteaks", "entrecôte", "entrecôtes", "entrecote", "entrecotes"];

    /// <summary>
    /// Cuts that mean beef when no animal is named, without blanks and hyphens. Bare "Kotelett", "Lende" and "Steak"
    /// can be any animal, "Beefsteak" can be minced meat and "Tomahawk-Steak" pork, so they stay out.
    /// </summary>
    private static readonly string[] BeefCuts =
    [
        .. CutsOnlyOfBeef,
        "tafelspitz", "ribeye", "ribeyes", "ribeyesteak", "ribeyesteaks", "tbonesteak", "tbonesteaks",
        "porterhousesteak", "porterhousesteaks", "flanksteak", "flanksteaks", "hüftsteak", "hüftsteaks", "huftsteak",
        "huftsteaks", "hohrückensteak", "hohrückensteaks", "sirloinsteak", "sirloinsteaks", "flatironsteak", "flatironsteaks",
    ];

    private static readonly string[] MinceCuts = ["hackfleisch", "hack"];

    /// <summary>Plant parts after the food ("Knoblauch|zehen"): the food itself is listed.</summary>
    private static readonly string[] PlantParts = ["zehen", "zehe", "knollen", "knolle"];

    /// <summary>Flour grades after the name: "Weizenmehl Type 405", "Dinkelmehl Typ 630".</summary>
    [GeneratedRegex(@"\s+typ(e)?\s*\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex FlourGrade();

    /// <summary>
    /// "Nuss" without a kind, also with an adjective ("gehackte Nuss"). No alias, because an alias
    /// also counts as the last word of a name: "Para Nuss" and "Nuss Öl" are no nuts in general.
    /// The adjectives are spelled out, since "Pistazie Nuss" ends in "e" too.
    /// </summary>
    [GeneratedRegex(@"^(?:(?:(?:un|fein|grob)?ge\S+(?:t|en)|\S+iert|ganz|halb|frisch|klein|gro(?:ß|ss))e )*nuss$", RegexOptions.CultureInvariant)]
    private static partial Regex AnyNut();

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
        if (HistamineAliases.TryGetValue(name, out var alias))
        {
            return alias;
        }

        if (AnyNut().IsMatch(name))
        {
            return "nüsse";
        }

        if (PickledVegetables.Names(name))
        {
            return PickledVegetables.Group;
        }

        if (IsBeefCut(name))
        {
            return FreshBeef;
        }

        if (name.Contains(' ', StringComparison.Ordinal))
        {
            return null;
        }

        var word = name.Replace("-", string.Empty, StringComparison.Ordinal);
        return PlantParts.FirstOrDefault(p => word.Length > p.Length + 3 && word.EndsWith(p, StringComparison.Ordinal)) is { } part
            && _sighiIndex.ContainsKey(word[..^part.Length])
                ? word[..^part.Length]
                : MeatCutKey(word);
    }

    /// <summary>
    /// Whether the whole name is a cut that means beef, however it is spelled ("T-Bone Steak", "frisches Rib-Eye-Steak").
    /// Only the whole name: in "Hüftsteak vom Schwein" and "Ribeye Bacon" the other word says which meat it is.
    /// </summary>
    internal static bool IsBeefCut(string name) => BeefCuts.Contains(JoinedCut(name), StringComparer.Ordinal);

    private static string JoinedCut(string name) =>
        string.Concat(Normalize(name).Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries).SkipWhile(w => HarmlessBeforeMeat().IsMatch(w)));

    /// <summary>
    /// Whether the name alone does not settle that it is the fresh meat of its animal: "Schweinerücken" may be sold cured and
    /// "Hüftsteak" be of another animal, "Rindersteak" and "Rumpsteak" are what they say.
    /// </summary>
    internal static bool NeedsAClearLine(string name)
    {
        if (IsBeefCut(name))
        {
            return !CutsOnlyOfBeef.Contains(JoinedCut(name), StringComparer.Ordinal);
        }

        var word = Normalize(name).Split(' ')[^1].Replace("-", string.Empty, StringComparison.Ordinal);
        // These names have an entry of their own ("Schweinenacken", "Schweinskotelett"), also in the plural.
        return !HistamineAliases.ContainsKey(word) && !HistamineAliases.ContainsKey(word.TrimEnd('s'))
            && MeatStems.Any(s => !GameKeys.Contains(s.Value, StringComparer.Ordinal) && word.StartsWith(s.Key, StringComparison.Ordinal) && CutsAlsoSoldKept.Contains(word[s.Key.Length..], StringComparer.Ordinal));
    }

    /// <summary>"Schweinelende", "Rindergulasch": one word for an animal and a fresh cut of it.</summary>
    internal static bool IsFreshCut(string word) => MeatCutKey(Normalize(word)) is { } key && key != MincedMeat;

    private string? Known(string word) =>
        Listed(word) ?? (MeatCutKey(word) is { } meat && _sighiIndex.ContainsKey(meat) ? meat : null);

    /// <summary>
    /// Words in front of a cut of meat that leave its histamine alone ("frisches Rehgulasch"). An allow list on purpose:
    /// any other word may say that the meat was aged, cured or kept ("gereiftes Rindersteak"), so the line stays open.
    /// </summary>
    [GeneratedRegex(@"^(?:frisch|bio|mager|zart|saftig|roh|ganz|halb|klein|gro(?:ß|ss)|d(?:ü|ue)nn|dick|fein|grob|gew(?:ü|ue)rfelt|geschnitten)(?:e[mnrs]?)?$", RegexOptions.CultureInvariant)]
    private static partial Regex HarmlessBeforeMeat();

    private string? Listed(string word)
    {
        // Simple plural endings: "Zwiebeln", "Chilis", "Eigelbe".
        string[] forms = [word, .. PluralEndings.Where(ending => word.Length > 4 && word.EndsWith(ending, StringComparison.Ordinal)).Select(_ => word[..^1])];
        return forms
            .Select(f => _sighiIndex.ContainsKey(f) ? f : HistamineAliases.GetValueOrDefault(f))
            .FirstOrDefault(k => k is not null && _sighiIndex.ContainsKey(k));
    }

    /// <summary>The entry of the animal for one word that names it with a fresh cut ("Rehgulasch"), or null.</summary>
    private static string? MeatCutKey(string word)
    {
        // Every stem that fits, not only the longest: "Schweinschnitzel" is "Schwein|schnitzel", no "Schweins|chnitzel".
        foreach (var stem in MeatStems.Keys.Where(s => word.StartsWith(s, StringComparison.Ordinal))
            .OrderByDescending(s => s.Length))
        {
            var cut = word[stem.Length..];
            if (MinceCuts.Contains(cut, StringComparer.Ordinal))
            {
                return MincedMeat;
            }

            if (MeatCuts.Contains(cut, StringComparer.Ordinal) || CutsAlsoSoldKept.Contains(cut, StringComparer.Ordinal))
            {
                return MeatStems[stem];
            }
        }

        return null;
    }
}
