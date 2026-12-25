using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Histamine lookup for fish whose name is not listed as such ("Lachsfilet", "Thunfischsteak",
/// "Räucherlachs"). The compound head of a fillet is the cut, and the SIGHI list files "Filet"
/// under meat, so the head rule alone rates every fish fillet like a pork fillet.
/// </summary>
public sealed partial class SighiProfileRepository
{
    /// <summary>Cuts at the end of a fish name: the fish in front decides, not the cut.</summary>
    private static readonly string[] FishCuts = ["filets", "filet", "fillets", "fillet", "steaks", "steak", "loins", "loin"];

    /// <summary>Prefixes of smoked fish ("Räucherlachs", "geräucherte Forelle", Swiss "Rauchforelle").</summary>
    private static readonly string[] SmokedPrefixes =
    [
        "räucher", "raeucher", "rauch", "geräuchert", "geraeuchert", "heissgeräuchert", "heißgeräuchert", "kaltgeräuchert",
        "warmgeräuchert",
    ];

    /// <summary>Fish whose name only starts like a listed one: "Heringskönig" is John Dory.</summary>
    private static readonly string[] NotTheFishInFront = ["heringskönig", "heringskoenig"];

    /// <summary>
    /// Endings of a stock made from fish ("Fischbrühe", "Fischfond"): long cooked, so it goes by
    /// the broth entry, never by fresh fish.
    /// </summary>
    private static readonly string[] StockEndings = ["brühe", "bruehe", "bouillon", "fond", "fumet", "sud"];

    /// <summary>SIGHI entry for stock and broth.</summary>
    private const string StockKey = "brühe";

    /// <summary>
    /// Preserved fish products by a part of their name: canned, pickled, salted, marinated, dried
    /// or frozen fish is listed generically, a fermented anchovy sauce like fish sauce. Matched
    /// against the whole name, so "in Essig" works across words. First match wins.
    /// </summary>
    private static readonly (string Part, string Key)[] PreservedFish =
    [
        ("in essig", "fische in essig"),
        ("sauer eingelegt", "fische in essig"),
        ("konserve", "fischkonserven"),
        ("dose", "fischkonserven"),
        ("büchse", "fischkonserven"),
        ("buechse", "fischkonserven"),
        ("matjes", "gesalzene fische"),
        ("kaviar", "gesalzene fische"),
        ("rogen", "gesalzene fische"),
        ("bottarga", "gesalzene fische"),
        ("tarama", "gesalzene fische"),
        ("taramosalata", "gesalzene fische"),
        ("tobiko", "gesalzene fische"),
        ("ikura", "gesalzene fische"),
        ("masago", "gesalzene fische"),
        ("anchovi", "sardelle"),
        ("rollmops", "marinierte fische"),
        ("bismarck", "marinierte fische"),
        ("stockfisch", DriedFishKey),
        ("klippfisch", DriedFishKey),
        ("bacalao", DriedFishKey),
        ("baccala", DriedFishKey),
        ("baccalà", DriedFishKey),
        ("bonitoflocken", DriedFishKey),
        ("dashi", DriedFishKey),
        ("fischstäbchen", "tiefgekühlter fisch"),
        ("fischstaebchen", "tiefgekühlter fisch"),
        ("worcester", "fischsauce"),
    ];

    /// <summary>
    /// The same for English and French products [FNL], whole words only: "fumet" is a stock, not smoked. "Morue" is the
    /// salted cod of French kitchens, "lox" salmon cured in salt. Words that only say how a fish is kept ("smoked",
    /// "canned") need the words around them: <see cref="ForeignFishStates"/>.
    /// </summary>
    private static readonly (Regex Name, string Key)[] ForeignPreservedFish =
    [
        (ForeignFishSauce(), "fischsauce"),
        (ForeignFishStock(), StockKey),
        (ForeignBreadedFish(), "tiefgekühlter fisch"),
        (ForeignPickledFish(), "fische in essig"),
        (ForeignDriedFish(), DriedFishKey),
        (ForeignSaltedFish(), CuredFishKey),
        (Kippers(), SmokedFishKey),
        (SmokedHaddock(), SmokedFishKey),
    ];

    [GeneratedRegex(@"\b(?:fish sauces?|sauces? (?:de )?poisson|nuoc[ -]?mam|nam pla)\b")]
    private static partial Regex ForeignFishSauce();

    /// <summary>"Forelle am Stock" is grilled on a stick, "salmon in stock" is on the shelf.</summary>
    [GeneratedRegex(@" (?<!\b(?:am|vom|im|dem|den|beim|in) )(?:stocks?|broths?)$|\b(?:fumet|bouillon|fond|court[ -]bouillon) de poissons?\b")]
    private static partial Regex ForeignFishStock();

    [GeneratedRegex(@"\b(?:fish (?:fingers?|sticks?)|b[âa]tonnets? de poisson)\b")]
    private static partial Regex ForeignBreadedFish();

    [GeneratedRegex(@"\b(?:in|au) (?:vinegar|vinaigre)\b")]
    private static partial Regex ForeignPickledFish();

    [GeneratedRegex(@"\bstockfish\b")]
    private static partial Regex ForeignDriedFish();

    /// <summary>"Œufs" are eggs of a hen unless a fish follows.</summary>
    [GeneratedRegex(@"\b(?:morue|saltfish|(?<!fresh )codfish|lox|caviar|roe|(?:œ|oe)ufs? de (?:poisson|saumon|truite|lompe|lump|cabillaud|morue|hareng|brochet|mulet|capelan))s?\b")]
    private static partial Regex ForeignSaltedFish();

    [GeneratedRegex(@"\bkippers?\b")]
    private static partial Regex Kippers();

    /// <summary>French and German call the smoked fish "Haddock" [FNL]; only English names the fresh one so.</summary>
    [GeneratedRegex(@"(?<!\b(?:fresh|fillets? of) )\bhaddocks?\b(?! fillets?\b)")]
    private static partial Regex SmokedHaddock();

    /// <summary>
    /// Fish cured raw with salt, sugar and herbs and left to ripen [CURED] ("Graved Lachs",
    /// "hausgebeizte Forelle", "Gravlax").
    /// </summary>
    [GeneratedRegex(@"(?<!un)gebeizt|beizlachs|\bgrav(?:(?:ed|ad)\b|(?:ed|ad)? ?(?:lachs|lax))")]
    private static partial Regex CuredFish();

    /// <summary>"Getrockneter Kabeljau", "luftgetrocknete Forelle": inflected, the word stands in front of the fish.</summary>
    [GeneratedRegex(@"^(?:luft|sonnen|gefrier)?ge(?:trocknet|dörrt|doerrt)(?<ending>e[rsnm]?)?$")]
    private static partial Regex Dried();

    private const string DriedFishKey = "getrocknete fische";

    /// <summary>
    /// The entry for dried fish when the fish itself is dried ("getrockneter Kabeljau", "Kabeljau getrocknet"), not
    /// what goes with it ("Lachs mit getrockneten Tomaten"); null for any other name or when the list lacks the entry.
    /// </summary>
    public HistamineProfile? HistamineOfDriedFish(string canonicalName, Func<string, bool> isFish)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        ArgumentNullException.ThrowIfNull(isFish);
        var words = Normalize(canonicalName).Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries);
        var isDried = Enumerable.Range(0, words.Length).Any(i => Dried().Match(words[i]) is { Success: true } dried
            && (dried.Groups["ending"] is { Success: true, Value: var ending }
                ? IsFishBehind(words.Skip(i + 1), ending, isFish)
                : i > 0 && isFish(words[i - 1])));
        return isDried && _sighiIndex.TryGetValue(DriedFishKey, out var entry) ? MapHistamine(entry) : null;
    }

    /// <summary>
    /// Whether the noun behind "getrocknete" is a fish, further adjectives aside ("getrocknete norwegische Forelle"):
    /// those take the same ending, "und" or "mit" does not.
    /// </summary>
    private static bool IsFishBehind(IEnumerable<string> words, string ending, Func<string, bool> isFish) =>
        words.TakeWhile(word => isFish(word) || word == "bio" || (word != "oder" && word.EndsWith(ending, StringComparison.Ordinal)))
            .Any(isFish);

    /// <summary>Cured fish is listed as salted fish.</summary>
    private const string CuredFishKey = "gesalzene fische";

    /// <summary>Histamine of fish kept in salt; null when the list lacks the entry (demo excerpt).</summary>
    public HistamineProfile? HistamineOfSaltedFish() =>
        _sighiIndex.TryGetValue(CuredFishKey, out var entry) ? MapHistamine(entry) : null;

    /// <summary>Generic SIGHI entries for fish the list does not name.</summary>
    private const string SmokedFishKey = "geräucherte fische";

    /// <summary>Fresh fish of unknown freshness: "from the shop shelf", the cautious reading of a recipe.</summary>
    private const string FreshFishKey = "frischfisch ladenregal";

    /// <summary>
    /// Histamine profile of an ingredient that certainly contains fish: fish stock → the broth
    /// entry; preserved products → their generic entry ("Matjes", "Graved Lachs" → salted fish,
    /// "Fischkonserve" → canned fish); smoked fish → the smoked entry; otherwise the listed fish in the name, with
    /// the cut and plural or linking forms stripped ("Makrelenfilets" → "Makrele") or as what a
    /// dish is made of ("Thonsalat" → "Thunfisch"), the strictest when it names several; otherwise, if
    /// the head is a cut or unknown, the entry for fresh fish from the shop. null when none of
    /// these applies or the list lacks the entry (e.g. the demo excerpt): the head rule decides.
    /// Ingest only.
    /// </summary>
    public HistamineProfile? HistamineOfFish(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        // "Lachs mit Gravlaxsauce" may be fresh: the sauce of cured fish holds none.
        var words = Normalize(CuredFishSauces.Drop(canonicalName)).Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return null;
        }

        var name = string.Join(' ', words);
        var key = StockEndings.Any(e => words[^1].EndsWith(e, StringComparison.Ordinal))
            ? StockKey
            : PreservedFishKey(name)
                ?? (CuredFish().IsMatch(name) ? CuredFishKey : null)
                ?? (words.Any(w => SmokedPrefixes.Any(p => w.StartsWith(p, StringComparison.Ordinal))) ? SmokedFishKey : null)
                ?? words.Reverse().Select(w => ListedFishKey(w) ?? AvoidFishInFront(w)).OfType<string>()
                    .Concat(FishOfTwoWords(name)).MinBy(k => _sighiIndex[k].ParsedClass)
                ?? (HeadIsCutOrUnknown(canonicalName) ? FreshFishKey : null);
        return key is not null && _sighiIndex.TryGetValue(key, out var entry) ? MapHistamine(entry) : null;
    }

    /// <summary>
    /// The entry for how a fish is kept, when the name says so ("Hering in Essig", "Lachs in der
    /// Dose"); null for any other name. It rates the kept fish instead of the fresh one.
    /// </summary>
    public HistamineProfile? HistamineOfPreservedFish(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return PreservedFishKey(Normalize(canonicalName)) is { } key && _sighiIndex.TryGetValue(key, out var entry)
            ? MapHistamine(entry)
            : null;
    }

    private static string? PreservedFishKey(string name) =>
        PreservedFish.FirstOrDefault(p => name.Contains(p.Part, StringComparison.Ordinal)).Key
            ?? ForeignPreservedFish.FirstOrDefault(p => p.Name.IsMatch(OtherCaviars.Respell(name, keepListed: false))).Key;

    /// <summary>
    /// True when the compound head is missing or is a cut filed under meat ("Fischfilet"): only
    /// then the name means plain fresh fish. Any other listed head ("Fischgewürz") keeps the head
    /// rule.
    /// </summary>
    private bool HeadIsCutOrUnknown(string canonicalName) =>
        CompoundHeadKey(canonicalName) is not { } head
        || (_sighiIndex.TryGetValue(head, out var entry) && entry.Category == SighiCategory.MeatEggs);

    /// <summary>The SIGHI key of the fish a single word names, or null.</summary>
    private string? ListedFishKey(string word)
    {
        var stem = FishCuts.FirstOrDefault(c => word.Length > c.Length + 2 && word.EndsWith(c, StringComparison.Ordinal)) is { } cut
            ? word[..^cut.Length]
            : word;
        // "herings" → "hering", "forellen" → "forelle"; the head rule finds "thunfisch" in "gelbflossenthunfisch".
        string[] forms = [stem, stem.EndsWith('s', StringComparison.Ordinal) || stem.EndsWith('n', StringComparison.Ordinal) ? stem[..^1] : stem];
        return forms.Select(FishKey).FirstOrDefault(k => k is not null)
            ?? forms.Select(CompoundHeadKey).FirstOrDefault(k => k is not null && IsFish(k))
            ?? FishAliases.Where(a => forms.Any(f => f.EndsWith(a, StringComparison.Ordinal))).Select(FishKey).FirstOrDefault();
    }

    /// <summary>
    /// The fish to avoid that a longer word starts with ("Thunfischsalat", "Heringstatar"), or null.
    /// Only those: a dish of a well tolerated fish may hold more than the fish.
    /// </summary>
    private string? AvoidFishInFront(string word) =>
        NotTheFishInFront.Any(n => word.StartsWith(n, StringComparison.Ordinal))
            ? null
            : _sighiIndex.Keys.Concat(FishAliases)
                .Where(name => word.StartsWith(name, StringComparison.Ordinal))
                .OrderByDescending(name => name.Length)
                .Select(FishKey)
                .FirstOrDefault(k => k is not null && _sighiIndex[k].ParsedClass == ToleranceClass.Avoid);

    /// <summary>The listed fish whose name is two words, inside a longer name ("filet de lieu noir").</summary>
    private IEnumerable<string> FishOfTwoWords(string name) =>
        FishAliases.Where(a => a.Contains(' ', StringComparison.Ordinal) && $" {name} ".Contains($" {a} ", StringComparison.Ordinal))
            .Select(FishKey).OfType<string>();

    /// <summary>Other names of listed fish, from the one alias table.</summary>
    private IEnumerable<string> FishAliases => HistamineAliases.Where(a => IsFish(a.Value)).Select(a => a.Key);

    /// <summary>The SIGHI key of a fish by its listed name or by an alias of it ("Thon" → "Thunfisch"), or null.</summary>
    private string? FishKey(string name)
    {
        var key = ResolveWithUmlautFallback(HistamineAliases.GetValueOrDefault(name, name));
        return IsFish(key) ? key : null;
    }

    private bool IsFish(string key) =>
        _sighiIndex.TryGetValue(key, out var entry) && entry.Category == SighiCategory.Fish;
}
