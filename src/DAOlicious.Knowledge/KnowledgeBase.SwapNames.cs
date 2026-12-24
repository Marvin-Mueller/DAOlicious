using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// A substitute's German name with the food in it, that food for the other languages, and what stands on
/// the shelf: the bake, or the food that gets a coating at home.
/// </summary>
public sealed record SwapName(string German, string Food, string ShelvedAs);

/// <summary>
/// "Glutenfrei Paniertes" and "Glutenfreier Kuchen" change only the coating or the dough, so their name keeps
/// the food of the line ("Glutenfrei panierte Zwiebelringe", "Glutenfreier Apfelkuchen"). Without it nobody
/// knows what to buy, and the shopping list adds up cutlets and onion rings. Only the name: the rating
/// goes by the plain one.
/// </summary>
public sealed partial class KnowledgeBase
{
    private const string WithoutStarch = " ohne Weizenstärke";

    /// <summary>
    /// The plain name of a bake or of battered pieces, and the endings its adjective fits. A single "Cookie" does not go with "Glutenfreie".
    /// </summary>
    private static readonly (string Plain, string[] Nouns)[] SwapsByNoun =
    [
        ("Glutenfreier Kuchen", ["kuchen"]),
        ("Glutenfreie Torte", ["torte", "torten"]),
        ("Glutenfreier Strudel", ["strudel"]),
        ("Glutenfreie Gipfel", ["gipfel"]),
        ("Glutenfreie Wähe", ["wähe", "wähen"]),
        ("Glutenfreie Cookies", ["cookies"]),
        ("Glutenfreie Nuggets", ["nuggets"]),
    ];

    /// <summary>
    /// The name of the swap <paramref name="toDisplay"/> for the line shown as <paramref name="food"/>; null
    /// when the plain name stays: another kind of swap, or a food that names the grain itself ("Dinkelkuchen").
    /// </summary>
    public SwapName? NameWithFood(string toDisplay, string food)
    {
        ArgumentNullException.ThrowIfNull(toDisplay);
        ArgumentNullException.ThrowIfNull(food);

        var starch = toDisplay.EndsWith(WithoutStarch, StringComparison.Ordinal) ? WithoutStarch : string.Empty;
        var plain = toDisplay[..^starch.Length];
        food = food.Trim();
        if (food.Contains("glutenfrei", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (plain == "Glutenfrei Paniertes")
        {
            return BreadedName(food, starch);
        }

        return SwapsByNoun.FirstOrDefault(s => s.Plain == plain) is { Nouns: { } nouns } ? BakeName(plain, nouns, food, starch) : null;
    }

    private SwapName? BreadedName(string line, string starch)
    {
        var (head, tail) = HeadAndTail(line);
        var breaded = BreadedWord().Match(head);
        var bare = (head[..breaded.Index] + head[(breaded.Index + breaded.Length)..].TrimStart()).Trim(' ', ',');
        if (bare.Length == 0 || bare.Contains("paniert", StringComparison.OrdinalIgnoreCase) || HoldsGrain(bare, GrainRole.Breading))
        {
            return null;
        }

        bare = char.ToUpperInvariant(bare[0]) + bare[1..];
        // "Schnitzel, paniert" has no ending that fits in front of the food.
        if (!breaded.Success || !breaded.Groups["ending"].Success)
        {
            return JoiningWord().IsMatch(bare) ? null : new SwapName($"{bare} mit glutenfreier Panade{starch}", bare + tail, bare);
        }

        var german = head.Insert(breaded.Index, "glutenfrei ").Replace(breaded.Value, LowerFirst(breaded.Value), StringComparison.Ordinal);
        return new SwapName(char.ToUpperInvariant(german[0]) + german[1..] + Joined(starch, tail), bare + tail, bare);
    }

    private SwapName? BakeName(string plain, string[] nouns, string line, string starch)
    {
        var (head, tail) = HeadAndTail(line);
        if (nouns.FirstOrDefault(n => head.EndsWith(n, StringComparison.OrdinalIgnoreCase)) is not { } noun
            || JoiningWord().IsMatch(head)
            || (head.Length == noun.Length && tail.Length == 0)
            || HoldsGrain(head[..^noun.Length].Trim(' ', '-')))
        {
            return null;
        }

        var adjective = plain[..(plain.IndexOf(' ', StringComparison.Ordinal) + 1)];
        return new SwapName(adjective + (LeadingAdjective().IsMatch(head) ? LowerFirst(head) : head) + Joined(starch, tail), head + tail, plain);
    }

    /// <summary>
    /// The food, and what is in or on it as long as that is no grain ("mit Äpfeln", not "mit Mürbeteig").
    /// The rest ("vom Vortag", "aus Mürbeteig") says nothing about what to buy.
    /// </summary>
    private (string Head, string Tail) HeadAndTail(string line)
    {
        var addition = Addition().Match(line);
        return !addition.Success ? (line, string.Empty)
            : (line[..addition.Index].TrimEnd(' ', ','),
                addition.Groups["kept"].Success && !HoldsGrain(addition.Value) ? " " + addition.Value.Trim() : string.Empty);
    }

    private static string Joined(string starch, string tail) =>
        starch.Length > 0 && tail.Length > 0 ? $"{starch},{tail}" : starch + tail;

    private bool HoldsGrain(string food, GrainRole apartFrom = GrainRole.None) =>
        food.Length > 0 && traits.Match(food).EntriesInLine
            .Any(e => e.Contains.HasFlag(FoodTraits.Gluten) && (apartFrom == GrainRole.None || e.Grain != apartFrom));

    private static string LowerFirst(string word) => char.ToLowerInvariant(word[0]) + word[1..];

    [GeneratedRegex(@"(?<!\p{L})paniert(?<ending>e[mnrs]?)?(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BreadedWord();

    /// <summary>"A und B" are two foods; "Auberginen- und Zucchinischeiben" are one name.</summary>
    [GeneratedRegex(@"(?<!-)\s(?:und|oder)(?!\p{L})|/", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoiningWord();

    [GeneratedRegex(@"\s(?:(?<kept>mit|ohne)|aus|vom|von|in|im|auf|nach|zum|zur|für)\s.*$|\s?\(.*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Addition();

    /// <summary>Adjectives that a display name writes with a capital only because they come first. "Schwarzwälder" keeps its own.</summary>
    [GeneratedRegex(@"^(?:vegan|vegetarisch|laktosefrei|klein|gro(?:ß|ss)|rund|frisch|saftig|gedeckt|gefüllt|warm|kalt|gebacken|tiefgekühlt|gekauft|fertig|hausgemacht|selbst ?ge(?:macht|backen))e[mnrs]?\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeadingAdjective();
}
