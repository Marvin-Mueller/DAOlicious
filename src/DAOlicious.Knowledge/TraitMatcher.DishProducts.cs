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
    private sealed record NameGaps(List<int> Loose, int NameLength, bool HasAsides, string Written)
    {
        public static NameGaps Of(string written, LineShape? shape)
        {
            var nameLength = shape?.NameLength ?? 0;
            var loose = LooseGaps(written);
            if (nameLength > 0)
            {
                loose.Add(nameLength);
            }

            return new(loose, nameLength, shape?.HasAsides ?? false, written);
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

        var listed = text[(end + behind.Length)..Math.Max(end + behind.Length, gaps.EndOfText(text, end))];
        return StandsApart(product, joined ?? text) && !NoSideRegex().IsMatch(listed) ? DishInProduct.Possible : DishInProduct.None;
    }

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
        "(?:pulver|paste|mix|mischung|basis|ansatz|konzentrat|granulat|wuerfel|fix|zubereitung|bio|tk|instant|light|art|style"
        + "|flaschen?|glas|glaeser|dosen?|tuben?|beutel|becher|packung|paeckchen|tuete|eimer|kanister"
        + "|fertig ?produkt|(?:[a-z]+frei|fettarm|fettreduziert|vegan|vegetarisch|fertig|mild|scharf|wuerzig|rauchig|suess|cremig|hell|dunkel|warm|kalt|heiss|fein|grob|frisch|trocken"
        + "|klassisch|schwedisch|japanisch|gekauft|(?:selbst|haus) ?gemacht)(?:e[mnrs]?)?)";

    [GeneratedRegex($@"\A[ns]?(?: ?{ProductForm})*\z", RegexOptions.CultureInvariant)]
    private static partial Regex ProductTailRegex();

    /// <summary>
    /// What is listed behind the name and is no food next to it: nothing, an amount, a form of the product, or
    /// words that say what it is for, what replaces it or where it comes from.
    /// </summary>
    [GeneratedRegex(
        $@"\A ?(?:(?:zum|zur|nach|fuer|oder|bzw|aus|von|vom|in|im|statt|als|je|ca|evtl|eventuell|optional) .*|(?:(?:{ProductForm}|ml|cl|dl|l|g|kg|el|tl|optional|etwas|oder|nach|belieben|bedarf|z|b)(?: |\z))*)\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex NoSideRegex();

    /// <summary>A word that ends in a dish or a side: with it the line is a meal, not a jar of sauce.</summary>
    [GeneratedRegex(
        @"(?:pfanne|auflauf|gratin|lasagne|burger|sandwich|toast|wrap|taco|burrito|hotdog|hot dog|pizza|flammkuchen|bowl|teller|platte|topf|suppe|curry|spiess|salat"
        + @"|kartoffel|pueree|pommes|frites|wedges|kroketten|roesti|knoedel|kloesse|spaetzle|nudel|pasta|spaghetti|(?<![a-z])reis|risotto|couscous|bulgur|quinoa|gemuese|bohnen|erbsen|kohl|kraut|brokkoli|mais"
        + @"|brot|broetchen|baguette|bun|semmel)(?:chen|li|en|n|e|s)?(?: |\z)",
        RegexOptions.CultureInvariant)]
    private static partial Regex DishWordRegex();
}
