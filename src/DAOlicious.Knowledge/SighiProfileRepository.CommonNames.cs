using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Everyday recipe names the SIGHI food list covers only through one of its own entries
/// (accuracy audit 2026-12-09, docs/knowledge-base/accuracy-audits.md): "Olivenöl" is one of
/// the list's "Pflanzenöle", "Zitronensaft" one of its "Zitrusfrüchte", "Schnittlauch" one of
/// its "Küchenkräuter (frisch oder getrocknet)", "Rüebli" one of "Gemüse (alle übrigen, frisch
/// oder tiefgekühlt)". Swiss names point to the listed food ("Vollrahm" → "Sahne (Rahm)").
/// Only names whose list entry is evident from the entry's own wording. Where the full SIGHI
/// food list rates a food the 4-page list covers through one of these entries (onion, wheat,
/// pork), the 4-page list wins: the cache carries the full list only for foods it leaves out
/// (DAOlicious-data README). Histamine only.
/// </summary>
public sealed partial class SighiProfileRepository
{
    private static readonly Dictionary<string, string> CommonNameAliases = BuildCommonNameAliases();

    /// <summary>Words that change what the food is: "eingelegte Zwiebeln" are pickles, not fresh vegetables.</summary>
    private static readonly string[] ProcessedMarkers = ["eingelegt", "mariniert", "fermentiert", "geräuchert", "sauer", "saure"];

    /// <summary>Trailing words that only describe the kind ("Joghurt nature").</summary>
    private static readonly string[] TrailingKindWords = ["nature", "natur"];

    private static readonly string[] PluralEndings = ["n", "s", "e"];

    /// <summary>
    /// Leading words that make another food of the last word: "Soja Milch" and "Kokos-Joghurt" are
    /// plant drinks and plant yoghurts, not the dairy entries "Milch" and "Joghurt".
    /// </summary>
    private static readonly string[] BaseWords =
    [
        "soja", "hafer", "mandel", "reis", "kokos", "cashew", "dinkel", "erbsen", "hanf", "haselnuss",
        "lupinen", "pflanzen", "vegan", "vegane", "veganer", "veganes", "laktosefrei", "laktosefreie",
    ];

    private static Dictionary<string, string> BuildCommonNameAliases()
    {
        var groups = new (string Target, string[] Names)[]
        {
            ("schweinefleisch frisch", ["schweinsmedaillon", "schweinefleisch", "schwein", "schweinsfilet", "schweinefilet", "schweinsbraten",
                "schweinebraten", "schweinenacken", "schweinshals", "schweinebauch", "schweinsplätzli", "schweineschnitzel",
                "schweinsschnitzel", "schweinsgeschnetzeltes", "schweinsvoressen", "schweinsragout"]),
            ("rindfleisch frisch", ["roastbeef", "rindsfilet", "rindsvoressen", "rindsragout", "rindsgulasch"]),
            ("innereien", ["nierli", "kalbsnierli", "niere", "kutteln"]),
            ("kochschinken", ["hinterschinken"]),
            ("thunfisch", ["thon"]),
            ("mozzarella", ["mozzarella-perlen", "mozzarellaperlen", "mozzarellakugeln"]),
            ("konfitüre", ["apfelgelee"]),
            ("säfte verträglich", ["cassissaft"]),
            ("sahne", ["vollrahm", "halbrahm", "doppelrahm", "kaffeerahm", "saucenhalbrahm", "schlagrahm"]),
            ("sauerrahm", ["saurer halbrahm", "saurer rahm", "sauerhalbrahm", "schmand"]),
            ("pasteurisierte milch", ["milch", "vollmilch", "halbfettmilch", "magermilch"]),
            ("angesäuerte buttermilch", ["buttermilch"]),
            ("joghurt", ["jogurt"]),
            ("butter", ["butterflöckli", "butterflocken"]),
            ("ziegenfrischkäse", ["ziegen-frischkäse"]),
            // Not egg white: the full SIGHI list rates raw egg white as a liberator, the leaflet has no entry for it.
            ("ei", ["eier", "eigelb"]),
            ("knoblauch", ["knoblauchzehe"]),
            ("getreide", ["mehl", "weissmehl", "halbweissmehl", "ruchmehl", "vollkornmehl", "dinkelmehl",
                "weizenmehl", "roggenmehl", "zopfmehl", "knöpflimehl", "spätzlimehl", "couscous", "bulgur", "weizen",
                "roggen", "gerste", "graupen", "rollgerste", "griess", "grieß", "weizengriess", "hartweizengriess",
                "dunst", "weizenmehl type 405", "weizenmehl type 550", "weizenmehl type 1050", "mehl type 405",
                "weizenvollkornmehl", "weichweizenmehl", "kuchenmehl", "pizzamehl"]),
            ("backwaren", ["paniermehl", "panko", "brösmeli", "semmelbrösel", "butterkeks", "keks", "löffelbiskuit",
                "zwieback", "biskuit", "guetzli", "butterguetzli", "biskuitboden", "tortenboden", "tortilla",
                "weizentortilla", "blätterteig", "strudelteig", "kuchenteig", "mürbeteig"]),
            ("maisstärke", ["maizena"]),
            ("erbse", ["erbsli"]),
            ("teigwaren", ["pasta", "nudel", "spaghetti", "penne", "hörnli", "cannelloni", "bandnudel", "eiernudel",
                "mie-nudel", "mienudel", "tagliatelle", "fusilli", "makkaroni", "lasagneblatt", "lasagneblätter", "spätzli",
                "knöpfli", "pastateig", "farfalle", "rigatoni", "linguine", "fettuccine", "orecchiette"]),
            ("pflanzenöl", ["öl", "olivenöl", "rapsöl", "sonnenblumenöl", "sesamöl", "maiskeimöl", "distelöl",
                "traubenkernöl", "bratöl", "speiseöl", "erdnussöl"]),
            ("zitrusfrucht", ["zitrone", "zitronensaft", "zitronenschale", "zitronenzeste", "limette", "limettensaft",
                "limettenschale", "clementine", "mandarine"]),
            ("küchenkräuter", ["kräuter", "petersilie", "schnittlauch", "basilikum", "basilikumblätter", "rosmarin",
                "rosmarinnadeln", "thymian", "thymianblättchen", "salbei", "salbeiblätter", "koriander",
                "korianderblättchen", "dill", "minze", "pfefferminze", "zitronenmelisse", "oregano", "majoran",
                "estragon", "kerbel", "liebstöckel", "lorbeer", "lorbeerblatt", "lorbeerblätter", "oreganoblättchen", "oreganoblätter", "bärlauch"]),
            ("gemüse allgemein", ["zwiebel", "schalotte", "bundzwiebel", "frühlingszwiebel", "lauchzwiebel", "lauch", "rüebli",
                "bundrüebli", "karotte", "möhre", "fenchel", "zucchini", "zucchetti", "kohlrabi", "sellerie",
                "knollensellerie", "stangensellerie", "blumenkohl", "broccoli", "brokkoli", "kabis", "weisskabis",
                "rotkabis", "wirz", "federkohl", "grünkohl", "rosenkohl", "chinakohl", "pak-choi", "pak choi",
                "radiesli", "radieschen", "rettich", "gurke", "salatgurke", "kürbis", "kefe", "zuckerschote",
                "spargel", "mangold", "rande", "pastinake", "süsskartoffel", "rucola", "nüsslisalat", "kopfsalat",
                "eisbergsalat", "lattich", "chicorée"]),
            ("scharfe gewürze", ["chili", "peperoncino", "cayennepfeffer", "chiliflocken", "chilipulver"]),
            ("walnuss", ["baumnuss", "baumnusskern", "baumnusshälfte", "walnusskern", "walnusshälfte"]),
            ("nüsse", ["haselnuss", "mandel", "mandelblättchen", "mandelstifte", "mandelstift", "mandelsplitter", "mandelmehl",
                "mandelmus", "mandelkern", "rauchmandel", "haselnusskern", "haselnussmus", "pistazie", "pekannuss", "paranuss"]),
            ("pilze", ["shiitake", "austernpilz", "kräuterseitling", "pfifferling", "eierschwämmli", "eierschwamm",
                "waldpilz", "mischpilz", "enoki", "pilz"]),
            ("tierische fette", ["butterschmalz", "bratbutter", "ghee", "schweineschmalz", "gänseschmalz", "schmalz"]),
            ("schwarztee", ["schwarzer tee", "earl grey tee", "earl grey", "assam", "darjeeling"]),
            ("mate-tee", ["mate", "mate tee"]),
            ("apfel", ["äpfel"]),
            ("kokosnuss", ["kokosraspel", "kokosflocken"]),
            ("agavendicksaft", ["agavensirup"]),
            ("hähnchenschenkel", ["pouletschenkel", "poulet-unterschenkel", "poulet-oberschenkel"]),
            ("geflügelfleisch frisch", ["poulet", "pouletbrust", "pouletbrüstli", "pouletfleisch"]),
            ("hackfleisch vorverpackt", ["hackfleisch", "rinderhackfleisch", "rindshackfleisch", "schweinehackfleisch",
                "schweinshackfleisch", "kalbshackfleisch", "putenhackfleisch", "gemischtes hackfleisch", "hackfleisch gemischt"]),
            ("kotelette", ["kotelett", "schweinskotelett"]),
            ("speck", ["speckwürfeli", "specktranche"]),
            ("salami", ["chorizo"]),
            ("schaffleisch", ["lamm", "lammfleisch", "lammrack"]),
            ("sojasauce", ["teriyaki-sauce", "teriyakisauce", "teriyaki"]),
        };
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (target, names) in groups)
        {
            foreach (var name in names)
            {
                map.Add(name, target);
            }
        }

        return map;
    }

    /// <summary>
    /// The SIGHI key of an everyday name: the whole name (hyphens joined, "Soja-Milch" is
    /// "Sojamilch"), else its last word ("rote Zwiebeln", "glattblättrige Petersilie",
    /// "Bio-Zitrone") with simple plural endings, unless the name says the food was pickled,
    /// marinated or smoked, or an earlier word makes another food of it ("Mandel Milch",
    /// "Kokos-Joghurt"). Null when none applies (exposed for tests).
    /// </summary>
    public string? CommonNameKey(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        var name = Normalize(canonicalName);
        if (Known(name) is { } whole)
        {
            return whole;
        }

        // "Soja-Milch" is "Sojamilch": a hyphen joins one compound word.
        if (name.Contains('-', StringComparison.Ordinal) && Known(name.Replace("-", string.Empty, StringComparison.Ordinal)) is { } joined)
        {
            return joined;
        }

        var words = name.Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries).ToList();
        while (words.Count > 1 && TrailingKindWords.Contains(words[^1], StringComparer.Ordinal))
        {
            words.RemoveAt(words.Count - 1);
        }

        if (words.Count == 0 || IsNotPepper(words) || words.Any(w => ProcessedMarkers.Any(m => w.StartsWith(m, StringComparison.Ordinal))))
        {
            return null;
        }

        var last = Known(words[^1]);
        if (last is not null && words[..^1].All(w => DescribesOnly(w, last)))
        {
            return last;
        }

        // "Soja Milch" written apart is still "Sojamilch"; otherwise a gap, never the dairy entry.
        return words.Count > 1 ? Known(string.Concat(words)) : null;
    }

    /// <summary>
    /// An earlier word only describes the last one ("rote", "Bio", "Rapsöl oder"): it is no base
    /// word and no food of its own with another list entry.
    /// </summary>
    private bool DescribesOnly(string word, string lastKey) =>
        !BaseWords.Any(b => word.StartsWith(b, StringComparison.Ordinal))
        && (Known(word) is not { } own || own == lastKey);

    private string? Known(string word)
    {
        // Simple plural endings: "Zwiebeln", "Chilis", "Eigelbe".
        string[] forms = [word, .. PluralEndings.Where(ending => word.Length > 4 && word.EndsWith(ending, StringComparison.Ordinal)).Select(_ => word[..^1])];
        return forms
            .Select(f => _sighiIndex.ContainsKey(f) ? f : CommonNameAliases.GetValueOrDefault(f) ?? HistamineAliases.GetValueOrDefault(f))
            .FirstOrDefault(k => k is not null && _sighiIndex.ContainsKey(k));
    }

    /// <summary>Histamine profile of an everyday name (see <see cref="CommonNameKey"/>), or null.</summary>
    public HistamineProfile? HistamineOfCommonName(string canonicalName) =>
        CommonNameKey(canonicalName) is { } key ? MapHistamine(_sighiIndex[key]) : null;
}
