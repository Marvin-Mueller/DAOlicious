using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Products named after a dish: a sauce, rub, dip or crumb (<see cref="TraitEntry.EndsName"/>, or a word of
/// <see cref="TraitEntry.NotBefore"/> behind an entry that must stand <see cref="TraitEntry.Together"/>).
/// "Köttbullar-Sauce" holds no meatballs, "Köttbullar-Sauce-Auflauf" does, and what nobody can tell
/// ("Pulled Pork Sauce Blubber") may hold them.
/// </summary>
public sealed partial class TraitMatcher
{
    /// <summary>Whether a line that names such a product holds the dish as well.</summary>
    private enum DishInProduct
    {
        None = 0,
        Possible = 1,
        Certain = 2,
    }

    /// <summary>Where the names of a folded line end: at the <see cref="LooseGaps"/>, and where the canonical name does.</summary>
    private sealed record NameGaps(List<int> Loose, int NameLength, bool HasAsides)
    {
        public static NameGaps Of(string written, LineShape? shape)
        {
            var nameLength = shape?.NameLength ?? 0;
            var loose = LooseGaps(written);
            if (nameLength > 0)
            {
                loose.Add(nameLength);
            }

            return new(loose, nameLength, shape?.HasAsides ?? false);
        }

        /// <summary>The canonical name and the written line say the same twice, so what follows ends with its own text.</summary>
        public int EndOfText(string text, int position) => position <= NameLength ? NameLength : text.Length;
    }

    /// <summary>
    /// Where the letters start that a match keeps from every shorter entry. A product keeps its whole name,
    /// so the dish is not in it. When the line may hold the dish too, the product keeps only its own last letters.
    /// </summary>
    private static int ClaimStart(TraitEntry entry, string text, string? joined, int start, NameGaps gaps)
    {
        var end = start + entry.Key.Length;
        return !entry.EndsName || DishIn(entry.Key, text, joined, end, gaps) == DishInProduct.None ? start : end - ShortestProduct;
    }

    /// <summary>"Rub" and "Dip" are the shortest product words an entry with <see cref="TraitEntry.EndsName"/> ends in.</summary>
    private const int ShortestProduct = 3;

    /// <summary>The dishes in front of a product that may be in the line, but need not: their traits depend on the product.</summary>
    private static List<(TraitEntry Entry, int End)> WithPossibleDishes(
        List<(TraitEntry Entry, int End)> found, string text, string? joined, NameGaps gaps)
    {
        var products = found.FindAll(f => f.Entry.EndsName && DishIn(f.Entry.Key, text, joined, f.End, gaps) == DishInProduct.Possible);
        return found.ConvertAll(f =>
        {
            var isPossible = products.Exists(p => p != f && f.End <= p.End && f.End > p.End - p.Entry.Key.Length)
                || ProductBehind(f.Entry, text, joined, f.End - f.Entry.Key.Length, gaps) == DishInProduct.Possible;
            return isPossible
                ? (f.Entry with { Contains = Domain.FoodTraits.None, MayContain = f.Entry.Contains | f.Entry.MayContain, Alternatives = [] }, f.End)
                : f;
        });
    }

    /// <summary>The nut butter inside a bought sweet ("Peanut Butter Cups") cannot be swapped.</summary>
    private static List<(TraitEntry Entry, int End)> WithoutSwapsInSweets(List<(TraitEntry Entry, int End)> found, string text) =>
        found.ConvertAll(f => text.AsSpan(f.End).TrimStart(' ').StartsWith(EnglishNutButters.SweetWord, StringComparison.Ordinal)
            ? (f.Entry with { Alternatives = [] }, f.End)
            : f);

    /// <summary>
    /// The same for a product word right behind the dish ("BBQ-Rippchen-<b>Dip</b>"); null when none follows within
    /// the name. Only the whole word counts: "Salzkartoffeln" are no salt.
    /// </summary>
    private static DishInProduct? ProductBehind(TraitEntry entry, string text, string? joined, int start, NameGaps gaps)
    {
        var next = start + entry.Key.Length + 1;
        if (!entry.Together || entry.NotBefore is not { } products || next >= text.Length || gaps.Loose.Contains(next - 1))
        {
            return null;
        }

        var end = WordEnd(text, next);
        var word = text[next..end];
        return products.Any(p => word.StartsWith(p, StringComparison.Ordinal) && BakeEndings.Contains(word[p.Length..], StringComparer.Ordinal))
            ? DishIn($"{entry.Key} {word}", text, joined, end, gaps)
            : null;
    }

    /// <summary>
    /// Reads what follows a product that ends at <paramref name="end"/>. Another dish or a side makes the line
    /// that dish, a form of the product or how it is made changes nothing, and any other word leaves it open.
    /// Written with a space ("Köttbullar Rahmsauce mit Püree") the line may also be the whole meal.
    /// </summary>
    private static DishInProduct DishIn(string product, string text, string? joined, int end, NameGaps gaps)
    {
        var behind = NameBehind(text, end, gaps.Loose);
        if (DishWordRegex().IsMatch(behind))
        {
            return DishInProduct.Certain;
        }

        if (!ProductTailRegex().IsMatch(behind))
        {
            return DishInProduct.Possible;
        }

        var start = end + behind.Length;
        var listed = WithGaps(text[start..Math.Max(start, gaps.EndOfText(text, end))], start, gaps.Loose);
        return StandsApart(product, joined ?? text) && !OnlyNotesRegex().IsMatch(listed) ? DishInProduct.Possible : DishInProduct.None;
    }

    /// <summary>The text with a "|" for every space that stands for a comma, a bracket or a number: a note ends there.</summary>
    private static string WithGaps(string listed, int start, List<int> loose) =>
        string.Concat(listed.Select((c, i) => c == ' ' && loose.Contains(start + i) ? '|' : c));

    /// <summary>True when a space, not a hyphen, stands between the dish and its product.</summary>
    private static bool StandsApart(string product, string joined)
    {
        var last = product.LastIndexOf(' ', StringComparison.Ordinal);
        return last > 0
            && (joined.Contains(product, StringComparison.Ordinal)
                || joined.Contains(product[..last].Replace(" ", string.Empty, StringComparison.Ordinal) + product[last..], StringComparison.Ordinal));
    }

    /// <summary>A form of the product, how it is sold or what it is like.</summary>
    private const string ProductForm =
        "(?:pulver|paste|mix|mischung|gewuerz(?:mischung|zubereitung)?|bbq|barbecue|basis|ansatz|konzentrat|granulat|wuerfel|fix|zubereitung|bio|tk|instant|light|art|style"
        + "|flaschen?|glas|glaeser|dosen?|buechsen?|tuben?|beutel|becher|packung|paeckchen|tuete|eimer|kanister"
        + "|fertig ?produkt|(?:[a-z]+frei|fettarm|fettreduziert|vegan|vegetarisch|fertig|mild|scharf|wuerzig|rauchig|suess|cremig|hell|dunkel|warm|kalt|heiss|fein|grob|frisch|trocken"
        + "|klassisch|schwedisch|japanisch|gekauft|(?:selbst|haus) ?gemacht)(?:e[mnrs]?)?)";

    [GeneratedRegex($@"\A[ns]?(?> ?{ProductForm})*\z", RegexOptions.CultureInvariant)]
    private static partial Regex ProductTailRegex();

    /// <summary>Words behind which a side may stand, so a note never reads on over them.</summary>
    private const string AddsFood = "(?:mit|mitsamt|samt|nebst|neben|und|u|sowie|plus|dazu|inkl|inklusive|auf|an|zu|ueber)";

    private const string Article = "(?:der|dem|den|die|das|des|eine[mnrs]?|ein)";

    /// <summary>What may stand between a preposition and its noun: "in der <b>heissen</b> Pfanne", "für <b>leckere</b> Burger".</summary>
    private const string Adjectives =
        "(?: (?:gross|klein|heiss|warm|kalt|beschichtet|separat|extra|eigen|lecker|perfekt|schnell|saftig|gegrillt|frisch|selbst ?gemacht|klassisch|echt"
        + "|ganz|jed|all|ander|gut|zweit|naechst|vorgeheizt|asiatisch|schwedisch|japanisch|amerikanisch)(?:e[mnrs]?)?)*";

    /// <summary>A note that ends with its noun, a recipe, a text or a wish: a word behind it ("siehe Rezept Gurkensalat") is open.</summary>
    private const string Reference =
        "(?:s[ |]+[uo]|(?:siehe|s)(?: (?:auch|mein|separates|extra|eigenes))*(?: (?:im|in|auf|an))?"
        + $"(?: {Article})? (?:(?:grund)?rezept|unten|oben|seite|s|packung|verpackung|tipps?|hinweis|anleitung|link|notiz|anmerkung)"
        + $"|auf(?: {Article})? (?:packung|verpackung|rueckseite|seite|etikett|flasche|glas|wunsch|vorrat)"
        + "|(?:bei|nach) (?:bedarf|belieben|geschmack|wunsch))(?![a-z])";

    /// <summary>
    /// What such a sauce or rub is made of or replaced by. Only these go on behind "und" or a comma
    /// ("aus Paprika, Zucker und Salz"): any other food there may lie next to the meat.
    /// </summary>
    private const string SauceFood =
        "(?:[a-z]*(?:pulver|sauce|sosse|salz|zucker|pfeffer|paprika|senf|ketchup|mayonnaise|mayo|sahne|rahm|creme fraiche|schmand|milch|butter|mehl|staerke|bruehe|fond|oel|essig|honig|sirup|tomaten?|tomatenmark"
        + "|melasse|knoblauch|zwiebel|ingwer|chili|curry|kuemmel|koriander|oregano|thymian|majoran|rosmarin|zimt|piment|muskat|muskatnuss|gewuerz|gewuerze|kraeuter|kakao|wasser|wein|bier)n?(?![a-z]))";

    /// <summary>What a product is meant for besides a dish: "für Grill und Smoker".</summary>
    private const string CookingPlace =
        "(?:grill|smoker|(?:back|pizza)?ofen|(?:brat|grill|guss|schmor)?pfanne|wok|(?:koch|schmor)?topf|airfryer|kontaktgrill|holzkohlegrill|gasgrill)(?![a-z])";

    /// <summary>
    /// What a sauce is in without being next to it. Any other noun behind "in" may be food it lies in ("in Pita").
    /// </summary>
    private const string Holder =
        "(?:(?:schale|schaelchen|(?:bio )?[a-z]*(?:schuessel|form|glas|glaeser|dose|buechse|packung|beutel|tuete|flasche|tube|becher|eimer|behaelter|kasserolle|braeter|mikrowelle|wasserbad|thermomix|mixer"
        + "|regal|abteilung|(?<!f)laden|laeden|shop|markt|maerkte|theke|kuehlschrank|gefrierfach|qualitaet|portion|menge|rezept|kochbuch))(?:en|e|n|s)?(?![a-z]))";

    /// <summary>A shop or a maker written in two words, also when a preposition stands in front of it.</summary>
    private const string TwoWordShop = "(?:asia ?(?:laden|laeden|shops?|markt|maerkten?|regal)|bull ?dog)(?![a-z])";

    private const string Comma = @"(?: ?\|[ |]*)";

    /// <summary>
    /// What it is for, how or where it is made or sold, or what may replace it: "in der Pfanne", but not
    /// "in der Pfanne auf Püree" or "im Brot". Outside a list ("für Nudeln und Reis") it ends with its noun:
    /// a word behind that ("als Beilage Preiselbeeren") may lie next to the sauce. "Zum …" and "statt …" are no
    /// longer in the text (<see cref="SplitAsides"/>).
    /// </summary>
    private const string Circumstance =
        $"(?>{Reference}"
        + $"|fuer(?: {Article})?{Adjectives} {CookingPlace}(?:(?:{Comma}| (?:und|oder|u) )(?:{Article} )?{CookingPlace})+"
        + $"|fuer(?: {Article})?{Adjectives} (?!{CookingPlace}){Meal}(?:{Comma}(?:{Article} )?{Meal})* (?:und|oder|u)(?: {Article})?{Adjectives} (?:{Meal}|(?:dressing|dip|marinade)s?n?(?![a-z]))"
        + $"|(?:aus|oder|bzw){Adjectives} {SauceFood}(?:(?:{Comma}| (?:und|oder|u) )(?:etwas |{Article} )?{SauceFood})+"
        + $"|(?:in|im)(?:[ |]+{Article})?{Adjectives}[ |]+(?:{CookingPlace}|{TwoWordShop}|{Holder})"
        + $"|(?:je|pro) {Meal}"
        + $@"|(?:fuer|als(?!{WholeMeal})|nach|aus|von|vom|oder|bzw)(?:[ |]+{Article})?{Adjectives}[ |]+(?!{AddsFood}\b|(?:in|im|fuer|als|nach|aus|von|vom)\b)(?:{TwoWordShop}|[a-z]+)"
        + "|fuer(?![a-z]))";

    /// <summary>Single words of a note: an amount, a shop, a maker of such sauces, where the recipe is or what was done to it.</summary>
    private const string NoteWord =
        $"(?:{TwoWordShop}|ml|cl|dl|l|g|kg|el|tl|(?:milli)?liter|gramm|(?:ess|tee)?loeffel|tassen?|kellen?|schuss|prisen?|packungen|person(?:en)?|ca|circa|etwa|ungefaehr|je|pro|bis|evtl|eventuell|optional|etwas|wenig|mehr|reichlich"
        + "|rest|portion(?:en)?|belieben|bedarf|wahl|wasser|z|b|dip|topping|(?:grund)?rezept|unten|oben|verduennt|erwaermt|aufgewaermt|erhitzt|abgekuehlt|gekuehlt|angeruehrt|zubereitet|aufgetaut|aufbewahrt|erhaeltlich|geraeuchert"
        + "|supermarkt|reformhaus|bioladen|ikea|heinz|kikkoman|otafuku)";

    /// <summary>
    /// What is listed behind the name and is no food next to it: nothing, or only notes. Any other word may be
    /// a side, so the line stays open. So does an "und" with no note behind it: its food may have been cut off
    /// ("und zum Dippen Pommes"). "oder mild" can be read in two ways, so each note is atomic: a page with many
    /// of them would otherwise try every combination.
    /// </summary>
    [GeneratedRegex(
        $@"\A[ |]*(?>(?:(?:und|u|plus|oder|bzw)[ |]+(?!etwas[ |]*\z))?(?:{Circumstance}|{ProductForm}|{NoteWord})(?:[ |]+|\z))*\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex OnlyNotesRegex();

    private const string DishWord =
        "(?:[a-z]*(?:pfanne|auflauf|gratin|lasagne|burger|sandwich|toast|wrap|taco|burrito|hotdog|hot dog|pizza|flammkuchen|bowl|teller|platte|topf|suppe|curry|spiess|salat)"
        + WordForm + ")";

    private const string SideWord =
        "(?:[a-z]*(?:kartoffel|pueree|pommes|frites|wedges|kroketten|roesti|knoedel|kloesse|spaetzle|nudel|pasta|spaghetti|(?<![a-z])reis|risotto|couscous|bulgur|quinoa|gemuese|bohnen|erbsen|kohl|kraut|brokkoli|mais"
        + "|brot|broetchen|baguette|bun|semmel|pita|fladen|tortilla)" + WordForm + ")";

    /// <summary>A dish or a side, what a sauce may be meant for.</summary>
    private const string Meal = $"(?:{DishWord}|{SideWord})";

    /// <summary>Behind "als" a dish or a course says that the line is the meal: "als Eintopf", "als Hauptgericht".</summary>
    private const string WholeMeal = $"(?:[ |]+{Article})?{Adjectives}[ |]+(?:{Meal}|[a-z]*(?:gericht|speise|gang|essen|mahlzeit){WordForm})";

    private const string WordForm = "(?:chen|li|en|es|n|e|s)?(?![a-z])";

    /// <summary>A word that ends in a dish or a side: with it the line is a meal, not a jar of sauce.</summary>
    [GeneratedRegex($"{DishWord}|{SideWord}", RegexOptions.CultureInvariant)]
    private static partial Regex DishWordRegex();
}
