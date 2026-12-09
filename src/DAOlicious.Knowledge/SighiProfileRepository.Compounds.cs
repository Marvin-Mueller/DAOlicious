using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Histamine lookup via the head of German compound words (ADR 0007).</summary>
public sealed partial class SighiProfileRepository
{
    /// <summary>Endings that are not the head of a compound ("Hühnerbrühe<b>pulver</b>").</summary>
    private static readonly string[] NonHeadEndings = ["pulver", "paste", "konzentrat", "granulat", "würfel", "wuerfel"];

    /// <summary>
    /// Word endings whose head looks like a listed ingredient but is something else
    /// ("Vanillebohne" is no legume, "Butterschmalz" contains no malt).
    /// </summary>
    private static readonly string[] CompoundExceptions =
        ["vanillebohne", "vanilleschote", "tonkabohne", "kaffeebohne", "glühbirne", "schmalz"];

    /// <summary>
    /// Names the SIGHI list files under a generic entry: aged cheeses by type
    /// ("Parmesan" → "Hartkäse"), tomato and peanut products whose head word is something else
    /// ("Tomatenmark", "Erdnussbutter"), soy sauce under other spellings. Histamine only; display name and lactose stay the ingredient's.
    /// </summary>
    private static readonly Dictionary<string, string> HistamineAliases = new(StringComparer.Ordinal)
    {
        ["parmesan"] = "hartkäse",
        ["parmigiano"] = "hartkäse",
        ["parmigiano reggiano"] = "hartkäse",
        ["grana padano"] = "hartkäse",
        ["pecorino"] = "hartkäse",
        ["bergkäse"] = "hartkäse",
        ["emmentaler"] = "hartkäse",
        ["gruyère"] = "hartkäse",
        ["gruyere"] = "hartkäse",
        ["greyerzer"] = "hartkäse",
        ["sbrinz"] = "hartkäse",
        ["appenzeller"] = "hartkäse",
        ["cheddar"] = "hartkäse",
        ["manchego"] = "hartkäse",
        ["gouda"] = "gereifter käse",
        ["mittelalter gouda"] = "gereifter käse",
        ["edamer"] = "halbhartkäse",
        ["tilsiter"] = "halbhartkäse",
        ["raclettekäse"] = "halbhartkäse",
        ["camembert"] = "weichkäse gereift",
        ["brie"] = "weichkäse gereift",
        ["gorgonzola"] = "schimmelkäse",
        ["roquefort"] = "schimmelkäse",
        ["feta"] = "fetakäse",
        ["schafskäse"] = "fetakäse",
        ["tomatenmark"] = "tomatenpüree",
        ["tomatenpassata"] = "tomatenpüree",
        ["passata"] = "tomatenpüree",
        ["erdnussbutter"] = "erdnuss",
        ["erdnussmus"] = "erdnuss",
        ["kakaobohne"] = "kakao",
        ["kakaobohnen"] = "kakao",
        ["kakaonibs"] = "kakao",
        // Soy sauce under its other spellings and names: all brewed (fermented) like the
        // listed "Sojasauce" (substitute audit: "Sojasoße" used to look histamine-free).
        ["sojasoße"] = "sojasauce",
        ["sojasosse"] = "sojasauce",
        ["soja-sauce"] = "sojasauce",
        ["shoyu"] = "sojasauce",
        ["tamari"] = "sojasauce",
        ["kecap manis"] = "sojasauce",
        // Foods the list rates only through its own group entry ("all other vegetables",
        // "kitchen herbs, fresh or dried", "citrus fruits", "vegetable oils"): named here so a
        // recipe line is known instead of a knowledge gap (kb-top-unknowns, ADR 0070). Only
        // foods the list does not name on their own; a listed food keeps its own entry.
        ["olivenöl"] = "pflanzenöl",
        ["zitrone"] = "zitrusfrucht",
        ["zitronensaft"] = "zitrusfrucht",
        ["zitronenschale"] = "zitrusfrucht",
        ["zitronenabrieb"] = "zitrusfrucht",
        ["limette"] = "zitrusfrucht",
        ["limettensaft"] = "zitrusfrucht",
        ["zucchini"] = "gemüse allgemein",
        ["pak choi"] = "gemüse allgemein",
        ["pak choy"] = "gemüse allgemein",
        ["pak-choi"] = "gemüse allgemein",
        ["basilikum"] = "küchenkräuter",
        ["majoran"] = "küchenkräuter",
        ["lorbeerblatt"] = "küchenkräuter",
        ["lorbeerblätter"] = "küchenkräuter",
        ["lorbeer"] = "küchenkräuter",
        ["thymian"] = "küchenkräuter",
        ["rosmarin"] = "küchenkräuter",
        ["oregano"] = "küchenkräuter",
        ["salbei"] = "küchenkräuter",
        ["estragon"] = "küchenkräuter",
        ["dill"] = "küchenkräuter",
        ["petersilie"] = "küchenkräuter",
        ["schnittlauch"] = "küchenkräuter",
        ["kerbel"] = "küchenkräuter",
        ["bohnenkraut"] = "küchenkräuter",
        ["liebstöckel"] = "küchenkräuter",
    };

    /// <summary>Plant drinks are listed as "…milch" ("Sojamilch"); shops call them "…drink".</summary>
    private static readonly string[] PlantBases = ["soja", "hafer", "reis", "mandel", "kokos", "dinkel", "cashew", "erbsen"];

    private static readonly string[] PlantProductForms = ["drink", "kochcreme", "cuisine", "sahne", "creme", "schlagcreme"];

    /// <summary>
    /// Histamine profile via a known alias: aged cheeses by type, plant drinks and creams by
    /// their base ("Sojadrink", "Hafer-Kochcreme" → "Sojamilch", "Hafermilch"), everyday staples
    /// by the group entry that covers them ("Weizenmehl Type 405" → "Getreide",
    /// "Knoblauchzehen" → "Knoblauch", "Hähnchenbrust" → fresh poultry). null when none applies.
    /// </summary>
    public HistamineProfile? HistamineOfAlias(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        var name = Normalize(canonicalName);
        return HistamineAliases.TryGetValue(name, out var alias) && _sighiIndex.TryGetValue(alias, out var entry)
            ? MapHistamine(entry)
            : PlantDrinkHistamine(name) ?? StapleHistamine(name);
    }

    private HistamineProfile? PlantDrinkHistamine(string name)
    {
        var joined = name.Replace("-", string.Empty, StringComparison.Ordinal).Replace(" ", string.Empty, StringComparison.Ordinal);
        var plant = PlantBases.FirstOrDefault(p => joined.StartsWith(p, StringComparison.Ordinal)
            && PlantProductForms.Contains(joined[p.Length..], StringComparer.Ordinal));
        return plant is not null && _sighiIndex.TryGetValue(plant + "milch", out var milk) ? MapHistamine(milk) : null;
    }

    /// <summary>
    /// Histamine profile via the head of a German compound when the exact name is not listed:
    /// the longest listed single-word ingredient (at least 4 letters) the last word ends with,
    /// e.g. "Gemüsebrühe" → "Brühe", "Kirschtomaten" → "Tomate", "Trockenhefe" → "Hefe".
    /// Ingest only; the result is persisted like any other flag.
    /// </summary>
    public HistamineProfile? HistamineOfCompoundHead(string canonicalName) =>
        CompoundHeadKey(canonicalName) is { } key ? MapHistamine(_sighiIndex[key]) : null;

    /// <summary>The SIGHI key found as head of the compound, or null (exposed for tests).</summary>
    public string? CompoundHeadKey(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        // Tokens without a letter are amounts or ratios, not the food ("Gelierzucker 2:1").
        var words = Normalize(canonicalName).Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Any(char.IsLetter)).ToArray();
        if (words.Length == 0)
        {
            return null;
        }

        var word = words[^1];
        foreach (var ending in NonHeadEndings)
        {
            if (word.Length > ending.Length + 3 && word.EndsWith(ending, StringComparison.Ordinal))
            {
                word = word[..^ending.Length];
            }
        }

        // Plural and linking forms: "tomaten" → "tomate", "champignons" → "champignon",
        // "macadamianüsse" → "macadamianuss". An exact listed form beats a shorter head.
        string[] forms =
        [
            word,
            word.EndsWith('n', StringComparison.Ordinal) || word.EndsWith('s', StringComparison.Ordinal) ? word[..^1] : word,
            word.EndsWith("nüsse", StringComparison.Ordinal) ? word[..^5] + "nuss" : word,
        ];
        return forms.Any(f => CompoundExceptions.Any(e => f.EndsWith(e, StringComparison.Ordinal)))
            ? null
            : forms.FirstOrDefault(_sighiIndex.ContainsKey) ?? _sighiIndex.Keys
            .Where(k => k.Length >= 4 && !k.Contains(' ', StringComparison.Ordinal)
                && forms.Any(f => f.Length > k.Length && f.EndsWith(k, StringComparison.Ordinal)))
            .OrderByDescending(k => k.Length)
            .FirstOrDefault();
    }
}
