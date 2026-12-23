using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// The pack or state written behind a food without a comma: "Kichererbsen aus dem Glas",
/// "Pilze getrocknet". The last word is then no food, so the name is turned into the form the
/// lists are read by ("kichererbsen", "getrocknete pilze").
/// </summary>
public static partial class FoodInMedium
{
    /// <summary>
    /// States whose food is rated by its own entry, also in front ("geröstete Mandeln"). Not
    /// listed, because they make another food of it: "eingelegt", "mariniert", "geräuchert",
    /// "fermentiert". Such a line keeps its gap.
    /// </summary>
    private const string SameFood =
        "tiefgekühlt|tiefgefroren|gefroren|frisch|getrocknet|roh|gekocht|vorgekocht|gegart|vorgegart|gesotten|gedämpft|gedünstet"
        + "|blanchiert|geröstet|gebraten|gebacken|passiert|püriert|gemahlen|gesalzen|ungesalzen|ungeschält";

    /// <summary>
    /// "Frisch" is a state (<see cref="SameFood"/>) and missing here on purpose: a word in both lists
    /// can be read two ways, and a name that repeats it would take a pattern exponentially long.
    /// </summary>
    private const string HowDone = "hart|weich|fein|grob|leicht|gut|kurz|ganz|sehr|schonend|selbst";

    /// <summary>Not "gehackt": minced meat has an entry of its own.</summary>
    private const string Cut = "geschält|gepellt|halbiert|geviertelt|gewürfelt|geschnitten|gerieben|zerdrückt|abgetropft";

    internal const string PickledGherkin = "essiggurke";

    /// <summary>Vegetables sold in vinegar, next to gherkins; <see cref="PickledVegetables"/> reads the same ones.</summary>
    internal const string VegetablesInVinegar =
        "artischocken?(?:herz(?:en)?|b(?:ö|oe)den)?|peperoni|peperoncini|pepperoni|pfefferoni|pfefferonen|paprika|paprikaschoten?|jalape[nñ]os?"
        + "|wei(?:ss|ß)(?:kohl|kraut|kabis)|blumenkohl|kohlrabi|radieschen|rettiche?|daikon|chilis?|chilischoten?|zwiebeln?|zwiebelchen"
        + "|rande|randen|bete|beete|sellerie|k(?:ü|ue)rbis|maisk(?:ö|oe)lbchen|maiskolben|zucchini|zucchetti";

    /// <summary>
    /// What may stand between "aus" and the pack ("aus einer großen Dose", "vom Glas"). Every pattern
    /// that reads a pack takes it from here, so that none drops a pack another one had to see.
    /// </summary>
    internal const string OfThePack = @"(?:\s+(?:der|dem|den|einer|einem))?(?:\s+\d+)?(?:\s+\S+e[nmr])?\s+";

    /// <summary>A pack behind its "aus" or "in" ("der Dose"), up to the end of the word.</summary>
    internal const string PackWords = $@"{OfThePack}(?:{Pack})(?!\S)";

    private const string PackBehind = $@"\s+(?:im|in|aus|von|vom){OfThePack}(?:{Pack})";

    /// <summary>
    /// Vegetables that lie in vinegar when they come from a jar, so the fresh food's entry would be
    /// too mild. Gherkins have an entry of their own, the others keep a gap; red cabbage is cooked
    /// with vinegar in a can too. No "mit" in front, where another food would get lost.
    /// </summary>
    [GeneratedRegex($@"^(?:(?!(?:mit|ohne)\s)\S+\s+)*\S*(?:(?<gherkin>(?<can>gurken?))|(?<can>rotkohl|rotkraut|rotkabis|blaukraut)|ingwer|knoblauch(?:zehen?)?|{VegetablesInVinegar})(?:\s+(?:{HowDone}|{SameFood}|{Cut}))*"
        + $@"\s+(?:im|in|aus|von|vom){OfThePack}(?:\S*(?:glas|gläsern)|(?(can)\S*(?:dosen?|büchsen?)|(?!)))$", RegexOptions.CultureInvariant)]
    private static partial Regex SoldPickled();

    /// <summary>A word in front that makes another food of it: "marinierte Pilze tk" are not rated like "tk Pilze".</summary>
    [GeneratedRegex(@"(?:^|\s)\S*(?:eingelegt|mariniert|geräuchert|fermentiert|gepökelt|gebeizt)(?:e[nmrs]?)?\s", RegexOptions.CultureInvariant)]
    private static partial Regex AnotherFoodInFront();

    /// <summary>
    /// What was done to a meat, written behind what it lies in ("in Öl mariniert"). "Gesalzen" is
    /// seasoning there, and herbs are chopped or dried themselves ("in Petersilie gehackt").
    /// </summary>
    [GeneratedRegex(@"\s(?:luftgetrocknet|geräuchert|mariniert|eingelegt|gepökelt|(?<herbs>getrocknet|gedörrt|gehackt|gemahlen))(?=\s|$)", RegexOptions.CultureInvariant)]
    private static partial Regex KeptBehind();

    private static readonly HashSet<string> States = new([.. SameFood.Split('|'), "tk"], StringComparer.Ordinal);

    private static readonly HashSet<string> HowDoneWords = new([.. HowDone.Split('|'), "frisch"], StringComparer.Ordinal);

    /// <summary>
    /// "eier hart gekocht" → "eier" and "gekocht". The food keeps at least one word, and there are no
    /// states when that word names no food ("frisch gekocht") or the cook picks one ("tomaten frisch oder getrocknet").
    /// </summary>
    private static (string Food, IReadOnlyList<string> States) StatesBehind(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var firstName = Array.FindIndex(words, w => w.Any(char.IsLetter));
        var states = new List<string>();
        var end = words.Length;
        for (var i = words.Length - 1; i > firstName; i--)
        {
            var saysHow = end == i + 1 && states.Count > 0 && HowDoneWords.Contains(words[i]);
            if (!saysHow && !States.Contains(words[i]))
            {
                break;
            }

            if (!saysHow)
            {
                states.Insert(0, words[i]);
            }

            end = i;
        }

        var food = string.Join(' ', words[..end]);
        return states.Count == 0 || HowDoneWords.Contains(food) || food.EndsWith(" oder", StringComparison.Ordinal) ? (name, []) : (food, states);
    }

    /// <summary>
    /// Only states may follow: in "Salami gebraten und frisch gehackte Petersilie" a second food does.
    /// </summary>
    [GeneratedRegex($@"(?<=\s(?:{SameFood}))\s+(?:und|&)\s+(?=(?:(?:{HowDone})\s+)*(?:{SameFood})(?:\s+(?:{HowDone}|{SameFood}|tk|{Cut}))*(?:{PackBehind})?(?:$|\s+(?:und|&|oder|in|im)\s))",
        RegexOptions.CultureInvariant)]
    private static partial Regex JoinedStates();

    /// <summary>How a food in such a state is cut behind an "und".</summary>
    [GeneratedRegex($@"(?<=\s(?:{SameFood}))\s+(?:und|&)\s+(?:in\s+(?:\w+\s+){{1,2}}geschnitten|(?:(?:{HowDone}|frisch|klein)\s+)*(?:{Cut}))(?=(?:{PackBehind})?$)", RegexOptions.CultureInvariant)]
    private static partial Regex JoinedCut();

    /// <summary>
    /// "Cashewkerne geröstet und gesalzen" is one food in two states, no joined line, and "Eier
    /// gekocht und geschält" are cooked eggs.
    /// </summary>
    public static string WithoutJoinedStates(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return JoinedStates().Replace(JoinedCut().Replace(canonicalName, string.Empty), " ");
    }

    /// <summary>
    /// The name with every state in front and without its pack; unchanged when it names neither.
    /// "Tomaten mit Basilikum aus der Dose" stays whole: without the pack only the basil would be rated.
    /// Salt behind the name is seasoning and drops out; in front ("gesalzenes Rindfleisch") it cures.
    /// </summary>
    private static string StateInFront(string name)
    {
        var food = OutOfPack().Replace(name.Trim(), string.Empty);
        if (AnotherFoodInFront().IsMatch(food) || SecondFood().IsMatch(food))
        {
            return name.Trim();
        }

        var (bare, states) = StatesBehind(food);
        return string.Join(' ', states.Where(s => s != "gesalzen").Select(s => s == "tk" ? s : $"{s}e").Append(bare));
    }

    /// <summary>The state behind "Kichererbsen + Rindfleisch TK" is the meat's, and closing the gap would hide the chickpeas.</summary>
    [GeneratedRegex(@"\s(?:mit|ohne|plus|sowie|samt|nebst|[+/–-])\s", RegexOptions.CultureInvariant)]
    private static partial Regex SecondFood();

    /// <summary>
    /// The food in front of a pack or state, or empty when the name has neither. A cut counts too: in "haselnüsse
    /// gehackt oder gemahlen" the nuts are ground.
    /// </summary>
    private static string BareFood(string name)
    {
        var bare = StatesBehind(OutOfPack().Replace(name, string.Empty)).Food;
        while (bare.LastIndexOf(' ', StringComparison.Ordinal) is > 0 and var end && OnlyState().IsMatch(bare[(end + 1)..]))
        {
            bare = StatesBehind(bare[..end]).Food;
        }

        return bare == name ? string.Empty : bare;
    }

    /// <summary>The food with what is said of it behind the medium: "rindfleisch in öl mariniert" → "rindfleisch mariniert".</summary>
    internal static string WithStateBehindMedium(string canonicalName, string food)
    {
        if (MediumOf(canonicalName) is not { } medium)
        {
            return food;
        }

        var namesNoFood = SaysNoFood(KeptBehind().Replace(medium, string.Empty));
        return food + string.Concat(KeptBehind().Matches(medium)
            .Where(m => namesNoFood || !m.Groups["herbs"].Success).Select(m => m.Value)) + PackBehindMedium(medium);
    }

    /// <summary>
    /// The vegetable whose jar keeps a gap, without that jar ("chili in scheiben aus dem glas" →
    /// "chili"); null for every other name and when the jar cannot be told apart from the food.
    /// </summary>
    internal static string? VegetableFromPickleJar(string canonicalName)
    {
        var name = canonicalName.Trim();
        var food = MediumOf(name) is { } medium ? InMedium().Match(name).Groups["food"].Value + PackBehindMedium(medium) : name;
        if (SoldPickled().Match(food) is not { Success: true } jar || jar.Groups["gherkin"].Success)
        {
            return null;
        }

        // "Milde in Öl eingelegte Peperoni im Glas" has no medium and a pack nothing drops. The caller
        // looks the result up again, so the name itself would never come to an end.
        var fresh = OutOfPack().Replace(food, string.Empty);
        return fresh == name ? null : fresh;
    }

    /// <summary>
    /// "gurken aus dem glas" → "essiggurke"; another vegetable that is sold pickled keeps its jar and
    /// so its gap. Null for any other food, whose pack says nothing.
    /// </summary>
    private static string? FromPickleJar(string name) => SoldPickled().Match(name) switch
    {
        { Success: false } => null,
        var jar when jar.Groups["gherkin"].Success => PickledGherkin,
        _ => name,
    };

    /// <summary>
    /// The pack that is the medium itself or stands behind a cut or a plain liquid, and so belongs to
    /// the food, always as " aus dose". In "Poulet in Kokosmilch aus der Dose" only the milk is canned.
    /// </summary>
    private static string PackBehindMedium(string medium)
    {
        var name = TrailingPreparation().Replace(LeftOut().Replace(medium, string.Empty), string.Empty);
        if (InMedium().Match(name) is { Success: true } line)
        {
            // "Zwiebeln im Glas in Öl": the pack may also stand in front of the liquid.
            var (front, behind) = (line.Groups["food"].Value, line.Groups["medium"].Value);
            if (SaysNoFood(front) && PackBehindMedium(behind) is { Length: > 0 } pack)
            {
                return pack;
            }

            name = front;
        }

        var last = name.Split(' ')[^1];
        if (PackWord().IsMatch(last) && SaysNoFood(OutOfPack().Replace(name, string.Empty)))
        {
            return $" aus {last}";
        }

        // "Zwiebeln im Glas mit Reis": another food comes with the jar.
        return name.IndexOf(" mit ", StringComparison.Ordinal) is > 0 and var end ? PackBehindMedium(name[..end]) : string.Empty;
    }

    private static bool SaysNoFood(string part) => WithoutPack(part).Length == 0 || IsPlainLiquid(part);

    private static string? MediumOf(string canonicalName) =>
        InMedium().Match(canonicalName.Trim()) is { Success: true } line && !DescribesNextFood(line.Groups["medium"].Value)
            ? line.Groups["medium"].Value
            : null;

    /// <summary>True for "rindfleisch in rotwein", whose foods are rated one by one.</summary>
    internal static bool NamesMedium(string name) => MediumOf(name) is not null;

    /// <summary>"poulet in scheiben" → "poulet"; any other name stays.</summary>
    internal static string InFrontOfMedium(string name) =>
        NamesMedium(name) ? InMedium().Match(name.Trim()).Groups["food"].Value : name;

    /// <summary>The name without the states, cuts and pack that end it.</summary>
    internal static string WithoutTrailing(string name)
    {
        for (var before = string.Empty; before != name;)
        {
            before = name;
            name = OutOfPack().Replace(TrailingStates().Replace(name, string.Empty), string.Empty);
        }

        return name;
    }

    [GeneratedRegex($@"(?:\s+(?:{HowDone}|klein|{SameFood}|tk|{Cut}))+$", RegexOptions.CultureInvariant)]
    private static partial Regex TrailingStates();

    /// <summary>
    /// The food of a name that says behind it how it is kept, also when that makes another food of
    /// it ("reis mariniert aus der dose" → "reis"); null when the name says nothing of the kind.
    /// </summary>
    internal static string? FoodOfKept(string canonicalName)
    {
        var name = MediumOf(canonicalName) is null ? canonicalName : InMedium().Match(canonicalName.Trim()).Groups["food"].Value;
        name = WithoutJoinedStates(name);
        for (var before = string.Empty; before != name;)
        {
            before = name;
            name = TrailingPreparation().Replace(KeptAtEnd().Replace(WithoutTrailing(name), string.Empty), string.Empty);
            name = TrailingJoiner().Replace(name, string.Empty);
        }

        return name == canonicalName ? null : name;
    }

    [GeneratedRegex(@"\s+(?:luftgetrocknet|geräuchert|gepökelt|gebeizt|fermentiert|gedörrt)$", RegexOptions.CultureInvariant)]
    private static partial Regex KeptAtEnd();

    [GeneratedRegex(@"\s+(?:und|&)$", RegexOptions.CultureInvariant)]
    private static partial Regex TrailingJoiner();

    /// <summary>True for "suppe aus der dose": only a food comes out of a pack, also one nobody knows.</summary>
    internal static bool NamesPackBehind(string name) => OutOfPack().IsMatch(name);

    /// <summary>True also for a pack behind an "in" or "im" ("tomaten im glas").</summary>
    internal static bool EndsWithPack(string name) => PackAtEnd().IsMatch(name);

    [GeneratedRegex(PackBehind + "$", RegexOptions.CultureInvariant)]
    private static partial Regex PackAtEnd();

    private static bool IsOnlyPack(string alternative) => OutOfPack().Replace($" {alternative}", string.Empty).Length == 0;
}
