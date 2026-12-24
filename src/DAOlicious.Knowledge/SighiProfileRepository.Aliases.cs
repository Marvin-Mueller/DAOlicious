using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// The one table of names the SIGHI list rates only under another of its own entries: aged
/// cheeses by type ("Parmesan" → "Hartkäse"), products whose head word is something else
/// ("Tomatenmark"), other spellings ("Sojasoße"), staples and everyday foods under a group
/// entry ("Weizenmehl" → "Getreide", "Olivenöl" → "Pflanzenöle", "Schnittlauch" → "Küchenkräuter",
/// "Rüebli" → "Gemüse (alle übrigen)") and Swiss names of listed foods ("Vollrahm" → "Sahne").
/// Only where the target entry's own wording covers the food; spices the list does not name
/// (pepper, nutmeg, cinnamon) stay a gap, and so do "Minze"/"Pfefferminze", which the full list
/// rates on their own. Histamine only; display name and lactose stay the ingredient's. The
/// lookup order is documented in docs/knowledge-base/sources.md.
/// </summary>
public sealed partial class SighiProfileRepository
{
    private static readonly Dictionary<string, string> HistamineAliases = BuildHistamineAliases();

    /// <summary>Every alias of the table, for consistency checks against the other lists.</summary>
    public static IReadOnlyCollection<string> AliasNames => HistamineAliases.Keys;

    /// <summary>Words that change what the food is: "eingelegte Zwiebeln" are pickles, not fresh vegetables.</summary>
    private static readonly string[] ProcessedMarkers = ["eingelegt", "mariniert", "fermentiert", "geräuchert", "sauer", "saure"];

    /// <summary>Trailing words that only describe the kind ("Joghurt nature").</summary>
    private static readonly string[] TrailingKindWords = ["nature", "natur"];

    /// <summary>The name without the words at its end that only describe the kind.</summary>
    internal static string WithoutTrailingKind(string name)
    {
        var text = name.TrimEnd();
        while (TrailingKindWords.FirstOrDefault(k => text.EndsWith(" " + k, StringComparison.OrdinalIgnoreCase)) is { } kind)
        {
            text = text[..^kind.Length].TrimEnd();
        }

        return text;
    }

    private static readonly string[] PluralEndings = ["n", "s", "e"];

    /// <summary>
    /// Leading words that make another food of the last word: "Soja Milch" and "Kokos-Joghurt" are
    /// plant drinks and plant yoghurts, not the dairy entries "Milch" and "Joghurt".
    /// </summary>
    private static readonly string[] BaseWords =
    [
        "soja", "hafer", "mandel", "reis", "kokos", "cashew", "dinkel", "erbsen", "hanf", "haselnuss",
        "lupinen", "shirataki", "konjak", "konjac", "pflanzen", "vegan", "vegane", "veganer", "veganes", "laktosefrei", "laktosefreie",
    ];

    /// <summary>Bread, dough and pasta entries: with a filling in front the name is a dish, not the plain food.</summary>
    private static readonly string[] FillableKeys = ["teigwaren", "brot", "backwaren"];

    /// <summary>
    /// Fillings the list has no entry of its own for, so <see cref="Known"/> cannot tell them apart.
    /// Matched anywhere in the word: "Frischkäse", "Bratwurst" and "Kräuterbutter" fill bread too.
    /// </summary>
    private static readonly string[] FillingWords =
    [
        "käse", "schinken", "wurst", "fleisch", "frikadelle", "schnitzel", "döner", "kebab", "gyros", "falafel",
        "fisch", "matjes", "krabben", "butter", "schoko", "belegt", "gefüllt",
    ];

    private static readonly string[] GameKeys = [FreshWildBoar, Game, Venison, RoeDeer];

    /// <summary>Cured and game meat entries: a plant version is another food. Not cheese, where "vegetarisch" only names the rennet.</summary>
    private static readonly string[] MeatKeys = ["speck", "trockenfleisch", .. GameKeys];

    private static readonly string[] MeatFreeWords = ["vegetarisch", "veggie", "pflanzlich", "fleischlos"];

    private const string Buckwheat = "echter buchweizen";

    /// <summary>
    /// Aliases that never count as the last word of a longer name: "Frischkäsezubereitung 5 % Fett" states
    /// a fat content and "Fisch mit Fett" is fish.
    /// </summary>
    private static readonly string[] WholeNameOnly = ["fett"];

    private static Dictionary<string, string> BuildHistamineAliases()
    {
        var groups = new (string Target, string[] Names)[]
        {
            // Aged cheeses by type.
            ("hartkäse", ["parmesan", "parmigiano", "parmigiano reggiano", "grana padano", "pecorino", "bergkäse",
                "emmentaler", "gruyère", "gruyere", "greyerzer", "sbrinz", "appenzeller", "cheddar", "manchego"]),
            ("gereifter käse", ["gouda", "mittelalter gouda"]),
            ("halbhartkäse", ["edamer", "tilsiter", "raclettekäse"]),
            ("weichkäse gereift", ["camembert", "brie"]),
            ("schimmelkäse", ["gorgonzola", "roquefort"]),
            ("fetakäse", ["feta", "schafskäse"]),
            // Products whose head word is something else.
            ("tomatenpüree", ["tomatenmark", "tomatenpassata", "passata", "tomatendoppelkonzentrat", "tomatenextrakt",
                .. from times in (string[])["doppelt", "zweifach", "dreifach"]
                   select $"tomatenmark {times} konzentriert"]),
            ("erdnuss", ["erdnussbutter", "erdnussmus"]),
            ("kakao", ["kakaobohne", "kakaobohnen", "kakaonibs"]),
            // Soy sauce under other spellings: all brewed like the listed "Sojasauce".
            ("sojasauce", ["sojasoße", "sojasosse", "soja-sauce", "shoyu", "tamari", "kecap manis", "teriyaki-sauce",
                "teriyakisauce", "teriyaki",
                .. from eel in (string[])["unagi", "aal"]
                   from link in (string[])["", " ", "-"]
                   from sauce in (string[])["sauce", "sosse", "soße"]
                   select eel + link + sauce,
                "unagi tare", "unagi-tare", "eel sauce", "eel-sauce"]),
            // Group entries ("all other vegetables", "kitchen herbs", "citrus fruits", "vegetable oils"):
            // only foods the list does not name on their own (an exact entry is looked up first).
            // Nut oils differ ("Walnussöl" is its own entry); seed oils other than rapeseed, sunflower and
            // corn stay open.
            ("pflanzenöl", ["olivenöl", "öl", "speiseöl", "neutrales öl", "bratöl", "rapsöl", "sonnenblumenöl", "frittieröl",
                "maiskeimöl"]),
            ("zitrusfrucht", ["zitrone", "zitronensaft", "zitronenschale", "zitronenabrieb", "limette", "limettensaft",
                "zitronenzeste", "limettenschale", "clementine", "klementine", "mandarine"]),
            ("gemüse allgemein", ["zucchini", "pak choi", "pak choy", "pak-choi", "zwiebel", "schalotte", "bundzwiebel",
                "frühlingszwiebel", "lauch", "rüebli", "bundrüebli", "karotte", "möhre", "fenchel", "zucchetti",
                "kohlrabi", "sellerie", "knollensellerie", "stangensellerie", "blumenkohl", "broccoli", "brokkoli",
                "kabis", "weisskabis", "rotkabis", "wirz", "federkohl", "grünkohl", "rosenkohl", "chinakohl",
                "radiesli", "radieschen", "rettich", "gurke", "salatgurke", "kürbis", "kefe", "zuckerschote", "spargel",
                "mangold", "rande", "pastinake", "süsskartoffel", "rucola", "nüsslisalat", "kopfsalat", "eisbergsalat",
                "lattich", "chicorée"]),
            ("küchenkräuter", ["basilikum", "majoran", "lorbeerblatt", "lorbeerblätter", "lorbeer", "thymian",
                "rosmarin", "oregano", "salbei", "estragon", "dill", "petersilie", "schnittlauch", "kerbel",
                "bohnenkraut", "liebstöckel", "kräuter", "basilikumblätter", "rosmarinnadeln", "thymianblättchen",
                "salbeiblätter", "koriander", "korianderblättchen", "zitronenmelisse", "bärlauch"]),
            // Grain flours and wheat noodles; legume and glass noodles stay out.
            ("getreide", ["mehl", "weizenmehl", "dinkelmehl", "roggenmehl", "vollkornmehl", "weizenvollkornmehl",
                "dinkelvollkornmehl", "weissmehl", "weißmehl", "halbweissmehl", "ruchmehl", "zopfmehl", "knöpflimehl",
                "spätzlimehl", "couscous", "bulgur"]),
            // Rice flour is milled rice with nothing added; the list rates "Reis" and every rice product
            // it names (rice starch, rice noodles, rice cakes) alike. Rice drinks stay their own entries.
            ("reis", ["reismehl", "vollkornreismehl", "reisvollkornmehl", "naturreismehl", "klebreismehl"]),
            ("teigwaren", ["nudeln", "bandnudeln", "eiernudeln", "mie-nudeln", "mie nudeln", "mienudeln",
                "vollkornnudeln", "spiralnudeln", "spaghetti", "penne", "fusilli", "farfalle", "rigatoni", "makkaroni",
                "maccheroni", "tagliatelle", "linguine", "lasagneplatten", "hörnli", "pasta", "nudel", "cannelloni"]),
            // Shop milk is pasteurised or UHT (raw milk is its own entry, "Rohmilch").
            ("pasteurisierte milch", ["milch", "vollmilch", "frischmilch", "fettarme milch", "magermilch",
                "laktosefreie milch", "halbfettmilch"]),
            // Fresh meat by animal; minced meat is the packed entry.
            ("rindfleisch frisch", ["rindfleisch"]),
            ("schweinefleisch frisch", ["schweinefleisch"]),
            ("geflügelfleisch frisch", ["hähnchenfleisch", "hühnerfleisch", "putenfleisch", "geflügel", "hähnchen",
                "hühnchen", "huhn", "suppenhuhn", "poulet", "pouletbrust", "pouletbrüstli", "pouletfleisch"]),
            ("schaffleisch", ["lammfleisch", "lamm", "lammrack"]),
            ("hackfleisch vorverpackt", ["hackfleisch", "hack", "gemischtes hackfleisch", "hackfleisch gemischt"]),
            // Plain fats. A bare "Fett" is butter, margarine, lard or oil (sources.md FSC): the list rates
            // them alike, so either group entry fits. Only as the whole name, see WholeNameOnly.
            ("pflanzliche fette", ["margarine", "kokosfett", "fett", "pflanzenfett", "pflanzliches fett",
                "bratfett", "backfett", "kochfett", "frittierfett", "fritierfett", "fritteusenfett", "friteusenfett"]),
            ("tierische fette", ["tierisches fett", "schweineschmalz", "gänseschmalz", "schmalz", "rindertalg"]),
            // Swiss and other everyday names of listed foods (accuracy audit).
            ("sahne", ["vollrahm", "halbrahm", "doppelrahm", "kaffeerahm", "saucenhalbrahm", "schlagrahm"]),
            ("sauerrahm", ["saurer halbrahm", "saurer rahm", "sauerhalbrahm"]),
            ("angesäuerte buttermilch", ["buttermilch"]),
            ("joghurt", ["jogurt"]),
            ("butter", ["butterflöckli", "butterflocken"]),
            ("ziegenfrischkäse", ["ziegen-frischkäse"]),
            // Not egg white: the full list rates raw egg white as a liberator, the leaflet has no entry for it.
            ("ei", ["eier", "eigelb"]),
            ("knoblauch", ["knoblauchzehe"]),
            ("backwaren", ["paniermehl", "panko", "brösmeli", "brosmen", "brotbrosmen", "semmelbrösel"]),
            ("maisstärke", ["maizena"]),
            ("erbse", ["erbsli"]),
            ("scharfe gewürze", ["chili", "peperoncino", "cayennepfeffer", "chiliflocken", "chilipulver"]),
            ("walnuss", ["baumnuss"]),
            ("mandeln", ["mandel", "mandelmus", "rauchmandel", "mandelkleie"]),
            ("nüsse", ["haselnuss", "pistazie", "pekannuss", "paranuss"]),
            ("apfel", ["äpfel"]),
            ("kokosnuss", ["kokosraspel", "kokosflocken"]),
            ("agavendicksaft", ["agavensirup"]),
            ("hähnchenschenkel", ["pouletschenkel", "poulet-unterschenkel", "poulet-oberschenkel"]),
            ("kotelette", ["kotelett", "schweinskotelett"]),
            ("speck", ["speckwürfeli", "specktranche"]),
            ("salami", ["chorizo"]),
            // Everyday names the full SIGHI food list pass added (pork cuts, minced meat by animal,
            // pasta and dough kinds, biscuits, offal, mushrooms, nuts, animal fats, black tea kinds).
            ("schweinefleisch frisch", ["schweinsmedaillon", "schwein", "schweinsfilet", "schweinefilet", "schweinsbraten", "schweinebraten", "schweinenacken", "schweinshals", "schweinebauch", "schweinsplätzli", "schweineschnitzel", "schweinsschnitzel", "schweinsgeschnetzeltes", "schweinsvoressen", "schweinsragout"]),
            ("rindfleisch frisch", ["roastbeef", "rindsfilet", "rindsvoressen", "rindsragout", "rindsgulasch"]),
            ("innereien", ["nierli", "kalbsnierli", "niere", "kutteln"]),
            ("kochschinken", ["hinterschinken"]),
            ("thunfisch", ["thon", "tuna", "tonno", "albacore"]),
            ("mahi mahi", ["mahimahi", "mahi"]),
            // English and French names of listed fish [FNL].
            ("makrele", ["mackerel", "maquereau", "maquereaux"]),
            ("hering", ["herring", "hareng"]),
            ("sardelle", ["anchovy", "anchois"]),
            ("sardine", ["pilchard"]),
            ("forelle", ["trout", "truite"]),
            ("seelachs", ["saithe", "coley", "lieu noir"]),
            ("mozzarella", ["mozzarella-perlen", "mozzarellaperlen", "mozzarellakugeln"]),
            // Jelly is jam made of the juice (sources.md NDE).
            ("konfitüre", ["apfelgelee", "quittengelee", "holundergelee", "holunderbeergelee"]),
            ("säfte verträglich", ["cassissaft"]),
            ("sauerrahm", ["schmand"]),
            ("getreide", ["weizen", "roggen", "gerste", "graupen", "rollgerste", "griess", "grieß", "weizengriess", "hartweizengriess", "dunst", "weizenmehl type 405", "weizenmehl type 550", "weizenmehl type 1050", "mehl type 405", "weichweizenmehl", "kuchenmehl", "pizzamehl"]),
            ("backwaren", ["butterkeks", "keks", "löffelbiskuit", "zwieback", "biskuit", "guetzli", "butterguetzli", "plätzchen", "butterplätzchen", "biskuitboden", "tortenboden", "tortilla", "weizentortilla", "blätterteig", "strudelteig", "kuchenteig", "mürbeteig"]),
            ("teigwaren", ["bandnudel", "eiernudel", "mie-nudel", "mienudel", "lasagneblatt", "lasagneblätter", "spätzli", "knöpfli", "pastateig", "fettuccine", "orecchiette"]),
            ("küchenkräuter", ["oreganoblättchen", "oreganoblätter"]),
            ("gemüse allgemein", ["lauchzwiebel"]),
            ("haselnuss", ["haselnussmus"]),
            ("pilze", ["shiitake", "austernpilz", "austernseitling", "kräuterseitling", "pfifferling", "eierschwämmli", "eierschwamm", "waldpilz", "mischpilz", "enoki", "pilz"]),
            ("tierische fette", ["butterschmalz", "bratbutter", "ghee"]),
            ("schwarztee", ["schwarzer tee", "earl grey tee", "earl grey", "assam", "darjeeling"]),
            ("mate-tee", ["mate", "mate tee"]),
            // Sauces and spreads rated by the ingredient that defines them and carries their histamine
            // (accuracy audit). Sources: pesto genovese is basil, aged Parmigiano Reggiano or
            // Pecorino, pine nuts, garlic and oil (Consorzio del Pesto Genovese, production rules);
            // tapenade is black olives with capers and anchovies (Larousse Gastronomique); hummus is
            // cooked chickpeas with tahini and lemon (Codex Alimentarius, CXS 2-1981 regional standard
            // for hummus with tahina); sweet chili sauce is red chili, sugar, vinegar and garlic (product
            // labels of the common brands). "Veganes Pesto" stays a gap (base word).
            ("hartkäse", ["pesto", "pesto genovese", "pesto alla genovese", "pesto rosso", "basilikumpesto",
                "bärlauchpesto"]),
            ("olive", ["tapenade", "olivenpaste", "olivenaufstrich"]),
            ("kichererbse", ["hummus", "humus", "hommus", "houmous", "kicherbse", "kichererbsli", "chichererbse", "chichererbsli"]),
            ("scharfe gewürze", ["chilisauce", "chili-sauce", "chili sauce", "sweet chili sauce", "sweet-chili-sauce",
                "sweet chilisauce", "sweet-chilisauce", "süsse chilisauce", "süße chilisauce", "sriracha", "sambal oelek",
                "sambal olek", "sambal", "harissa", "harissapaste", "harissa-paste", "gochujang", "gochujang-paste"]),
            // More ready-made sauces by their defining ingredient (follow-up of the audit above).
            // Sources: harissa is a paste of hot red chili with garlic, oil and spices (Larousse
            // Gastronomique; UNESCO intangible heritage file "Harissa", Tunisia 2022); gochujang is
            // fermented red chili paste with glutinous rice and soybean (Codex Alimentarius CXS 294R-2009,
            // regional standard for gochujang); tzatziki is strained yoghurt with cucumber and garlic and
            // raita is yoghurt with vegetables or herbs (Larousse Gastronomique); guacamole is mashed
            // avocado with lime, onion and chili, baba ganoush is roasted aubergine with tahini (Oxford
            // Companion to Food). Ajvar stays a gap: it is roasted peppers alone or with aubergine,
            // so neither entry is safe for every jar.
            ("joghurt", ["tzatziki", "zaziki", "tsatsiki", "tzaziki", "raita"]),
            ("avocado", ["guacamole", "guacamol"]),
            // Salsa is chopped tomato with onion, chili, coriander and lime (salsa roja, pico de gallo;
            // Oxford Companion to Food), the jarred dip cooked tomato with peppers and onion (product
            // labels of the common brands): both stand on tomato like the list's tomato sauce. Only the
            // plain or tomato names; "Salsa verde" is herbs and fruit salsas ("Mango-Salsa") are their
            // fruit, so they stay out (whole name and earlier food word win, see CommonNameKey).
            ("tomate", ["salsa", "salsa-dip", "salsadip", "salsa dip", "tomatensalsa", "tomaten-salsa", "salsa roja", "salsa fresca", "salsa mexicana", "pico de gallo"]),
            ("aubergine", ["baba ganoush", "baba ghanoush", "baba ganouj", "baba ghanouj", "babaganoush"]),
            ("hackfleisch vorverpackt", ["rinderhackfleisch", "rindshackfleisch", "schweinehackfleisch", "schweinshackfleisch", "kalbshackfleisch", "putenhackfleisch"]),
            // Names of the accuracy audit 2026-12-10, each under the list entry whose wording covers it.
            // Salsiz is an air-dried raw sausage and Rippli are cured, smoked pork ribs (Kulinarisches
            // Erbe der Schweiz); paneer is an unripened acid-set fresh cheese (Codex Alimentarius,
            // CXS 221-2001 unripened cheese); German "Weichkäse" is a ripened cheese group
            // (Käseverordnung, Anlage 1); miso is fermented soybean paste; kumquats are citrus fruits
            // (Citrus japonica) and candied peel is citrus peel; nori is the alga Pyropia; coriander
            // and fennel seeds are the spices of the same plants; most wasabi pastes are horseradish
            // (product labels), real wasabi a close relative; garam masala is built on black pepper
            // and cloves (product labels of the common brands). Juices take their fruit's rating, as
            // the list does for its own juices.
            ("salami", ["salsiz", "salsizli"]),
            ("geräuchertes fleisch", ["rippli", "geräuchertes rippli", "geräucherte rippli", "rauchrippli",
                "schweinsrippli geräuchert"]),
            ("frischkäse", ["paneer"]),
            ("weichkäse gereift", ["weichkäse"]),
            ("sojaprodukte", ["miso", "misopaste", "miso-paste"]),
            ("zitrusfrucht", ["kumquat", "zitronat", "orangeat"]),
            ("nori-algen", ["nori", "noriblatt", "noriblätter", "nori-alge", "noriblätter geröstet"]),
            ("gewürzkoriander", ["koriandersamen", "korianderkörner", "koriandersaat"]),
            ("fenchel", ["fenchelsamen", "fenchelsaat", "fenchelkörner"]),
            ("kardamom", ["kardamomkapsel", "kardamomkapseln", "kardamomsamen"]),
            ("gewürznelken", ["nelke", "gewürznelke", "nelkenpulver"]),
            ("meerrettich", ["wasabi", "wasabipaste", "wasabi-paste", "meerrettich glas", "glas meerrettich",
                "meerrettich aus dem glas"]),
            ("kokosmilch", ["kokosmilch-pulver", "kokosmilch pulver", "kokosnussmilch-pulver", "kokosnussmilch pulver"]),
            ("scharfe gewürze", ["garam masala"]),
            ("birne", ["birnensaft"]),
            ("karotte", ["karottensaft", "rüeblisaft", "möhrensaft"]),
            ("eiweiß", ["eiweisse", "eiweiße"]),
            ("küchenkräuter", ["kresse", "gartenkresse"]),
            // The list names balsamic "Aceto balsamico di Modena"; recipes often drop the "aceto"
            // or put the colour last.
            ("aceto balsamico di modena", ["balsamico di modena", "balsamessig di modena",
                "aceto balsamico di modena igp", "balsamico weiss", "balsamico weiß", "balsamico hell",
                "balsamico dunkel", "balsamico rosso"]),
            // Chefkoch audit: cold-pressed rapeseed oil, coriander leaves as a kitchen herb, the
            // plural of the listed "Peperoncino", chocolate sprinkles under the listed
            // spelling, and pudding powder by its vanilla flavouring (the rest is starch, well tolerated).
            ("rapsöl", ["rapskernöl"]),
            ("küchenkräuter", ["koriandergrün"]),
            ("scharfe gewürze", ["peperoncini"]),
            ("schokoladenstreusel", ["schokostreusel"]),
            ("vanillearoma", ["vanillepuddingpulver"]),
            // Names from the live app's coverage list. Cake glaze is starch set with carrageenan and
            // sauce binder is starch with maltodextrin and milk sugar, all three well tolerated (product
            // labels, sources.md TGL and SBI); the elderflower is what the list rates as its syrup;
            // plain nachos are maize, oil and salt (NAC), and a flavoured one does not take it (SighiProfileRepository.Snacks.cs).
            ("carrageen", ["tortenguss", "tortenguss klar", "tortenguss rot", "tortengusspulver",
                "tortenguss erdbeer", "erdbeertortenguss", "erdbeer tortenguss", "erdbeer-tortenguss"]),
            ("stärke", ["saucenbinder", "saucenbinder hell", "saucenbinder dunkel", "soßenbinder", "sossenbinder",
                "soßenbinder hell", "soßenbinder dunkel", "sossenbinder hell", "sossenbinder dunkel"]),
            ("holunderblütensirup", ["holunderblüte", "holunderblütendolde", "holunderdolde"]),
            ("mais", ["nacho", "nachochip", "tortillachip", "tortilla chips"]),
            // Everyday spellings of listed foods (sources.md EVD). Guanciale, pancetta and lardo are cured
            // cheek, belly and back fat, so they are "Speck" like bacon; bresaola is salted, air-dried
            // raw beef. A bare "Schinken" and "Schinkenwürfel" stay a gap: the name does not say
            // raw or cooked ham, and the list rates the two apart.
            ("hartkäse", ["cheddarkäse", "parmesankäse", "manchegokäse", "emmentalerkäse"]),
            ("gereifter käse", ["goudakäse"]),
            ("junger gouda", ["junger goudakäse"]),
            ("halbhartkäse", ["edamerkäse", "tilsiterkäse"]),
            ("speck", ["bacon", "baconwürfel", "pancetta", "pancettawürfel", "guanciale", "lardo", "lardo di colonnata"]),
            ("trockenfleisch", ["bresaola"]),
            (Game, ["wildgulasch", "wildragout", "wildhase", "feldhase", "wildtaube", "ringeltaube", "wildgans", "wildgänse"]),
            (FreshWildBoar, ["wildschwein"]),
            ("cashewnuss", ["cashew", "cashewmus"]),
            ("rucola", ["rucolablatt", "rucolablätter"]),
            ("teigwaren", ["spätzle", "eierspätzle", "eierspätzli", "knöpfle"]),
            ("getreide", ["gerstengraupen", "perlgraupen", "dinkelkorn", "dinkelkörner"]),
            ("brot", ["baguette", "ciabatta", "brötchen", "vollkornbrötchen", "burgerbrötchen", "hamburgerbrötchen",
                "laugenbrötchen", "fladenbrote", "crouton", "croûton", "brötchen vom vortag", "baguette vom vortag",
                "brot vom vortag"]),
            ("backwaren", ["brösel", "weckmehl"]),
            // Plain foods under the entry of the same plant (sources.md PLN): romanesco is a cauliflower
            // variety, radicchio the same chicory variety as Chicorée, coconut flour ground dried
            // coconut. Bamboo shoots and jackfruit stay a gap: they come canned in brine, and the
            // group entry is for fresh and frozen vegetables only.
            ("blumenkohl", ["romanesco", "romanescoröschen", "käsekohl"]),
            ("chicorée", ["radicchio", "radicchio rosso", "radicchio di treviso", "radicchiosalat", "cicorino rosso"]),
            ("okra", ["okraschote", "okraschoten"]),
            ("gemüse allgemein", ["schwarzwurzel", "schwarzwurzeln"]),
            ("kokosnuss", ["kokosmehl", "kokosnussmehl"]),
            // Gomasio is toasted sesame ground with salt.
            ("sesam", ["gomasio", "gomashio", "sesamsalz", "sesam-salz"]),
            // Gaps of the fourth accuracy audit (sources.md GAP). Burrata is a mozzarella shell around
            // cream, both well tolerated; teff is a grain; a berry mix holds strawberries and
            // raspberries, so it takes the stricter berry. Peanut and sesame oil, ice cream ("Glace"),
            // shirataki, sugar eyes and baby-leaf salad (often with spinach and rocket) stay a gap.
            ("entrecôte", ["entrecôte double", "entrecôtes doubles"]),
            ("salami", ["salamischeibe", "salamitranche"]),
            ("schokolade", ["schokowürfel", "schokowürfeli", "smarties"]),
            ("haferflocken", ["haferflöckli"]),
            ("eiweiß", ["eiweiss"]),
            ("mozzarella", ["burrata", "burratina"]),
            ("apfel", ["apfelsaft"]),
            ("reis", ["riso venere"]),
            ("getreide", ["teff", "teffmehl", "teff-mehl"]),
            ("kürbis", ["kürbispüree", "kürbismus"]),
            ("himbeere", ["beerenmischung", "beerenmix", "gemischte beeren"]),
            ("ingwer", ["ginger beer", "gingerbeer"]),
            ("tierische fette", ["bratcrème", "bratcreme"]),
            // Nutritional yeast is baker's yeast that was heated and dried, and the list rates yeast
            // "fresh / dried" alike (sources.md NYE). Yeast extract stays its own, stricter entry.
            // Its other names are folded onto these two (NutritionalYeasts).
            ("hefe", ["hefeflocken", "melassehefeflocken"]),
            // The list rates unhulled buckwheat and the plant apart, and shops sell both hulled and
            // unhulled grain: only a name that says "ungeschält" takes that entry, any other the stricter one.
            // Soba are noodles of its flour, often with wheat. Chili oil is oil with chili (sources.md FSC).
            ("buchweizen ungeschält", ["ungeschälter buchweizen", "ungeschälte buchweizenkörner"]),
            (Buckwheat, ["buchweizen", "buchweizenkorn", "buchweizenkörner", "buchweizengrütze", "buchweizenflocken",
                "buchweizenmehl", "buchweizenvollkornmehl", "heidenmehl", "kasha", "kascha", "sarrasin",
                .. from noodle in (string[])["buchweizen", "soba"]
                   from link in (string[])["", " ", "-"]
                   from ending in (string[])["nudel", "nudeln"]
                   select noodle + link + ending,
                "soba"]),
            ("scharfe gewürze", [.. from chili in (string[])["chili", "chilli"]
                   from link in (string[])["", " ", "-"]
                   select chili + link + "öl"]),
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
    /// "Kokos-Joghurt") or flavours a maize snack ("Käse-Nachos"). Null when none applies (exposed for tests).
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

        var last = WholeNameOnly.Contains(words[^1], StringComparer.Ordinal) ? null : Known(words[^1]);
        if (last is not null && (Listed(words[^1]) is not null || words[..^1].TrueForAll(w => HarmlessBeforeMeat().IsMatch(w)))
            && words[..^1].All(w => DescribesOnly(w, last) && (!MaizeSnacks.Contains(words[^1], StringComparer.Ordinal) || IsUnflavoured(w))))
        {
            return last;
        }

        // "Soja Milch" written apart is still "Sojamilch"; otherwise a gap, never the dairy entry.
        return words.Count > 1 ? Known(string.Concat(words)) : null;
    }

    /// <summary>
    /// An earlier word only describes the last one ("rote", "Bio", "Rapsöl oder"): it is no base
    /// word, no food of its own with another list entry, no filling ("Käse-Spätzle") and does not
    /// take the meat out of a meat ("vegetarischer Bacon").
    /// </summary>
    private bool DescribesOnly(string word, string lastKey) =>
        !BaseWords.Any(b => word.StartsWith(b, StringComparison.Ordinal))
        && !(FillableKeys.Contains(lastKey, StringComparer.Ordinal) && FillingWords.Any(f => word.Contains(f, StringComparison.Ordinal)))
        && !(MeatKeys.Contains(lastKey, StringComparer.Ordinal) && MeatFreeWords.Any(m => word.StartsWith(m, StringComparison.Ordinal)))
        && (Known(word) is not { } own || own == lastKey)
        && !IsShapeOfAStricterNut(word, lastKey);

    /// <summary>
    /// "Walnusskern-Nudeln": the pasta alone would hide the walnut, also when the walnut's own rating is
    /// not combined with it. A nut no stricter than the food ("Pistazienkern-Pesto") changes nothing.
    /// </summary>
    private bool IsShapeOfAStricterNut(string word, string lastKey) =>
        NutForms.RatedName(word) is { } name && Known(name) is { } nut
        && MapHistamine(_sighiIndex[nut]).Class < MapHistamine(_sighiIndex[lastKey]).Class;

    private static bool IsPlantBase(string word) =>
        !word.StartsWith("laktosefrei", StringComparison.Ordinal) && BaseWords.Any(b => word.StartsWith(b, StringComparison.Ordinal));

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

    /// <summary>Histamine profile of an everyday name (see <see cref="CommonNameKey"/>), or null.</summary>
    public HistamineProfile? HistamineOfCommonName(string canonicalName) =>
        CommonNameKey(canonicalName) is { } key ? MapHistamine(_sighiIndex[key]) : null;
}
