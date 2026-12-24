using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Histamine lookup via the head of German compound words (ADR 0007).</summary>
public sealed partial class SighiProfileRepository
{
    /// <summary>Endings that are not the head of a compound ("Hühnerbrühe<b>pulver</b>").</summary>
    private static readonly string[] NonHeadEndings = ["pulver", "paste", "doppelkonzentrat", "konzentrat", "granulat", "würfel", "wuerfel", "würfeli", "wuerfeli"];

    /// <summary>
    /// Spices called pepper that are none (allspice, Sichuan, pink peppercorns, long pepper): the
    /// full list rates only black and white pepper, so these stay a gap, also as "rosa Pfeffer".
    /// </summary>
    private static readonly string[] NotPepper = ["jamaikapfeffer", "szechuanpfeffer", "sichuanpfeffer", "rosapfeffer", "langpfeffer"];

    private static bool IsNotPepper(IEnumerable<string> words) =>
        NotPepper.Any(e => string.Concat(words).Contains(e, StringComparison.Ordinal));

    /// <summary>
    /// Word endings whose head looks like a listed ingredient but is something else
    /// ("Vanillebohne" is no legume, "Butterschmalz" contains no malt, "Grillgewürze" are no "Würze", "Wildschwein" is no "Wein").
    /// </summary>
    private static readonly string[] CompoundExceptions =
        ["vanillebohne", "vanilleschote", "tonkabohne", "kaffeebohne", "glühbirne", "schmalz", "gewürze", "schwein", .. NotPepper];

    /// <summary>"Kirschwein" ends in the letters of "schwein", but it is a wine.</summary>
    private static bool IsCompoundException(string word) =>
        !word.EndsWith("kirschwein", StringComparison.Ordinal)
        && CompoundExceptions.Any(e => word.EndsWith(e, StringComparison.Ordinal));

    /// <summary>
    /// Listed words that end another word only by its spelling: "Reisessig" is rice vinegar, not
    /// glacial acetic acid ("Eisessig"), buckwheat is no wheat, and "Erdbeereis" is no rice. The next shorter head counts instead.
    /// </summary>
    private static readonly (string Word, string Head)[] AccidentalHeads =
    [
        ("reisessig", "eisessig"), ("buchweizen", "weizen"),
        ("beereis", "reis"), ("ingwereis", "reis"), ("holundereis", "reis"), ("rhabarbereis", "reis"),
        ("likoereis", "reis"), ("liköreis", "reis"), ("wassereis", "reis"),
        ("mäusespeck", "speck"),
    ];

    private static bool IsHead(string word, string key) =>
        word.Length > key.Length && word.EndsWith(key, StringComparison.Ordinal)
        && !AccidentalHeads.Any(a => a.Head == key && word.EndsWith(a.Word, StringComparison.Ordinal));

    /// <summary>Plant drinks are listed as "…milch" ("Sojamilch"); shops call them "…drink".</summary>
    private static readonly string[] PlantBases = ["soja", "hafer", "reis", "mandel", "kokos", "dinkel", "cashew", "erbsen"];

    private static readonly string[] PlantProductForms = ["drink", "kochcreme", "cuisine", "sahne", "creme", "schlagcreme"];

    /// <summary>
    /// Histamine profile via a known alias (the one table in SighiProfileRepository.Aliases.cs,
    /// whole name, flour grade dropped: "Weizenmehl Type 405" → "Getreide"), a part word after
    /// the food ("Knoblauchzehen" → "Knoblauch", "Hähnchenbrust" → fresh poultry), or a plant
    /// drink or cream by its base ("Sojadrink", "Hafer-Kochcreme" → "Sojamilch", "Hafermilch").
    /// null when none applies.
    /// </summary>
    public HistamineProfile? HistamineOfAlias(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        var name = Normalize(canonicalName);
        return StapleHistamine(name) ?? PlantDrinkHistamine(name);
    }

    private HistamineProfile? PlantDrinkHistamine(string name)
    {
        var joined = name.Replace("-", string.Empty, StringComparison.Ordinal).Replace(" ", string.Empty, StringComparison.Ordinal);
        var plant = PlantBases.FirstOrDefault(p => joined.StartsWith(p, StringComparison.Ordinal)
            && PlantProductForms.Contains(joined[p.Length..], StringComparer.Ordinal));
        return plant is not null && _sighiIndex.TryGetValue(plant + "milch", out var milk) ? MapHistamine(milk) : null;
    }

    /// <summary>
    /// Histamine profile of a plant cream or milk by its plant, however it is spelled: the listed
    /// plant drink ("Bio-Soja-Sahne" → "Sojamilch"), else the plant itself ("Cashewrahm" →
    /// "Cashewnuss"). null when neither is listed: the dairy word at the end says nothing about it.
    /// </summary>
    public HistamineProfile? HistamineOfPlantCream(string plant)
    {
        ArgumentNullException.ThrowIfNull(plant);
        var name = Normalize(plant);
        string[] keys = [name + "milch", name, name + "nuss", name + "samen"];
        return name.Length > 0 && keys.FirstOrDefault(_sighiIndex.ContainsKey) is { } key ? MapHistamine(_sighiIndex[key]) : null;
    }

    /// <summary>
    /// Foods that lose their last "e" before the ending, although the short form is listed or part of
    /// a listed word too: "Gemüsebrühwürfel", "Pilzpulver", "Kirschkonzentrat" ("Kirsch" alone is the spirit).
    /// </summary>
    private static readonly string[] ShortenedStems = ["brüh", "brueh", "kirsch", "pilz"];

    /// <summary>
    /// The word lost its last "e" before the ending ("Himbeerpulver", "Walderdbeerpulver",
    /// "Minzpaste"): only with it does it name a food. A four-letter head counts only as the whole
    /// word, it hits by chance: "Pimente" ends in "Ente".
    /// </summary>
    private bool LostItsE(string word) =>
        ShortenedStems.Any(s => word.EndsWith(s, StringComparison.Ordinal))
        || (Known(word) is null && CompoundHeadKey(word) is null
            && (Known(word + "e") is not null || CompoundHeadKey(word + "e") is { Length: > 4 }));

    /// <summary>
    /// The food a powder, paste or cube is made of, however it is joined: "erdnussbutter" for
    /// "Erdnussbutterpulver" and "Erdnussbutter-Pulver". It is then rated as that whole food, not by
    /// the last word of it ("Butter"). Null when the powder has an entry of its own ("Milchpulver").
    /// </summary>
    public string? FoodOfPowder(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        var name = Normalize(canonicalName);
        if (NonHeadEndings.FirstOrDefault(e => name.EndsWith(e, StringComparison.Ordinal)) is not { } ending)
        {
            return null;
        }

        var food = name[..^ending.Length].TrimEnd('-');
        var last = food.Split([' ', '-'])[^1];
        var hasOwnEntry = CommonNameKey(name) is not null || Known(last + ending) is not null;
        return last.Length > 3 && !hasOwnEntry ? food[..^last.Length] + WithItsE(last) : null;
    }

    private string WithItsE(string word) => LostItsE(word) ? word + "e" : word;

    /// <summary>
    /// Histamine profile via the head of a German compound when the exact name is not listed:
    /// the longest listed single-word ingredient (at least 4 letters) the last word ends with,
    /// e.g. "Gemüsebrühe" → "Brühe", "Kirschtomaten" → "Tomate", "Trockenhefe" → "Hefe".
    /// Ingest only; the result is persisted like any other flag.
    /// </summary>
    public HistamineProfile? HistamineOfCompoundHead(string canonicalName) =>
        CompoundHeadKey(canonicalName) is { } key ? MapHistamine(_sighiIndex[key]) : null;

    /// <summary>
    /// "Apfel Essig" with a plain space is the listed "Apfelessig". Only for a listed vinegar: any
    /// other word may be a food next to the vinegar, and " - " or a comma separates two foods.
    /// </summary>
    private bool IsSpacedVinegar(string canonicalName, string[] words) =>
        words[^1] == "essig" && Known(words[^2] + "essig") is not null
        && Normalize(canonicalName).EndsWith(words[^2] + " essig", StringComparison.Ordinal);

    /// <summary>What a meat substitute is made of; the whole word, because "Sojasauce" makes nothing meat-free.</summary>
    private static readonly string[] PlantProteins = ["seitan", "tofu", "tempeh", "soja", "lupinen", "jackfruit", "pflanzen"];

    private static bool MakesMeatFree(string word) =>
        PlantProteins.Contains(word, StringComparer.Ordinal)
        || MeatFreeWords.Append("vegan").Any(w => word.StartsWith(w, StringComparison.Ordinal));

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

        // "Hühnerbouillon-Pulver", "Schokoladen-Würfeli": the hyphen joins the ending to its food. So
        // it does for a vinegar: "Apfel-Essig" is the listed "Apfelessig", not any "Essig".
        var joins = words.Length > 1 && (IsSpacedVinegar(canonicalName, words)
            || ((words[^1] == "essig" || NonHeadEndings.Contains(words[^1], StringComparer.Ordinal))
                && Normalize(canonicalName).EndsWith("-" + words[^1], StringComparison.Ordinal)));
        var word = joins ? words[^2] + words[^1] : words[^1];

        // "Soja-Milch-Pulver" is no dairy milk: a plant word before a dairy entry makes another food of it.
        // "Laktosefreies Milchpulver" still is, and in "Haferkekse mit Milchpulver" the plant is a food of its own.
        string? UnlessPlantMilk(string? key)
        {
            var before = words.SkipLast(joins ? 2 : 1).Skip(Array.LastIndexOf(words, "mit") + 1);
            return key is not null && _sighiIndex[key].Category == SighiCategory.Dairy && before.Any(IsPlantBase) ? null : key;
        }

        // A powder or paste with an entry of its own goes by that entry, not by its milder food.
        if (!IsNotPepper(words) && NonHeadEndings.Any(e => word.EndsWith(e, StringComparison.Ordinal)))
        {
            if (CommonNameKey(canonicalName) is { } listed)
            {
                return listed;
            }

            if (Known(word) is { } own)
            {
                return UnlessPlantMilk(own);
            }
        }

        var linked = false;
        foreach (var ending in NonHeadEndings)
        {
            if (word.Length > ending.Length + 3 && word.EndsWith(ending, StringComparison.Ordinal))
            {
                word = word[..^ending.Length];
                linked = true;
            }
        }

        // Plural and linking forms: "tomaten" → "tomate", "champignons" → "champignon",
        // "macadamianüsse" → "macadamianuss". An exact listed form beats a shorter head.
        string[] forms =
        [
            word,
            word.EndsWith('n', StringComparison.Ordinal) || word.EndsWith('s', StringComparison.Ordinal) ? word[..^1] : word,
            word.EndsWith("nüsse", StringComparison.Ordinal) ? word[..^5] + "nuss" : word,
            // The linking form drops a final e: "Gemüsebrühwürfel" is a cube of "Gemüsebrühe".
            linked ? word + "e" : word,
        ];
        var key = IsNotPepper(words) || forms.Any(IsCompoundException)
            ? null
            : forms.FirstOrDefault(_sighiIndex.ContainsKey) ?? _sighiIndex.Keys
            .Where(k => k.Length >= 4 && !k.Contains(' ', StringComparison.Ordinal)
                && forms.Any(f => IsHead(f, k)))
            .OrderByDescending(k => k.Length)
            .FirstOrDefault();

        key = joins ? UnlessPlantMilk(key) : key;

        // "Bio-Hirschfilet": the animal says more than the bare "Filet", but never makes the line milder.
        // "Veganes Hirschfilet" and "Seitan-Schweinefilet" hold no animal.
        return key is not null && MeatCutKey(word) is { } meat && _sighiIndex.TryGetValue(meat, out var animal)
            && !words.SkipLast(1).Any(MakesMeatFree)
            && animal.ParsedClass < _sighiIndex[key].ParsedClass
                ? meat
                : key;
    }
}
