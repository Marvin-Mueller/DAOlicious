using DAOlicious.Domain;

namespace DAOlicious.Web.EatingOut;

/// <summary>
/// The foods people wrote down themselves ("not tolerated" and disliked), as a host needs them compared
/// (docs/features/host-guide.md). Wider than <see cref="TasteRule"/> and the verdict, which the household's
/// own lists use: any language of the app, lists typed as one entry, and a word at the start or end of a longer one. On the
/// host's page a dish too few does no harm; a dish with a food from the list above it does.
/// </summary>
/// <param name="entries">The entries as typed.</param>
internal sealed class OwnWords(IEnumerable<string> entries)
{
    /// <summary>What separates the foods of a list typed as one entry.</summary>
    private static readonly string[] ListSeparators = [" und ", " and ", " y ", " oder ", " or ", " o ", ",", ";", "/", "&", "+"];

    /// <summary>"Alle Fische", "no fish": the food behind it is meant.</summary>
    private static readonly string[] Quantifiers =
        ["alle", "alles", "jeder", "jede", "jeden", "kein", "keine", "keinen", "all", "any", "every", "no", "todo", "todos", "toda", "todas", "ningún"];

    private static readonly char[] NameSeparators = [' ', '-', '/', ',', ';', ':', '.', '(', ')', '"', '„', '“', '”', '«', '»'];

    /// <summary>German plural endings, and none.</summary>
    private static readonly string[] PluralEndings = ["", "en", "n", "e", "s"];

    private static readonly string[] EggParts = ["eigelb", "eiweiss", "eiweiß", "eiklar", "eidotter", "eischnee"];

    /// <summary>A food this long counts as the start of a longer word.</summary>
    private const int MinStart = 4;

    /// <summary>What a person may have typed for fish in general.</summary>
    private static readonly string[] Fish = ["fisch", "fish", "pescado"];

    private readonly List<string> _foods = [.. entries.SelectMany(FoodsOf).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// Whether an entry means fish as such, alone or in a list. "Geräucherter Fisch" or "fish sauce" do
    /// not: that person still eats fresh fish.
    /// </summary>
    public bool MeanFish => _foods.Any(food => Fish.Any(fish => TasteRule.MatchesTranslated(food, fish)));

    /// <summary>Whether one of the foods is in one of the names or texts, in any language.</summary>
    public bool AreIn(IEnumerable<string?> names) =>
        _foods.Count > 0 && names.OfType<string>().Any(name =>
        {
            var parts = Parts(name);
            return _foods.Any(food => TasteRule.MatchesFood(food, name) || HasRun(parts, Parts(food)));
        });

    private static IEnumerable<string> FoodsOf(string entry) =>
        entry.Split(ListSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(WithoutQuantifier);

    private static string WithoutQuantifier(string food) =>
        food.Split(' ', 2) is [var first, var rest] && Quantifiers.Contains(first, StringComparer.OrdinalIgnoreCase) ? rest : food;

    private static string[] Parts(string name) => name.Split(NameSeparators, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// Whether the parts of a food stand in the name side by side, each in singular or plural, or as the
    /// start or end of a compound ("Kokos" in "Kokosmilch", "milk" in "buttermilk").
    /// </summary>
    private static bool HasRun(string[] name, string[] food) =>
        food.Length > 0 && Enumerable.Range(0, Math.Max(0, name.Length - food.Length + 1))
            .Any(start => food.Index().All(part => Meets(part.Item, name[start + part.Index])));

    private static bool Meets(string part, string word) =>
        TasteRule.Matches(part, word) || TasteRule.MatchesTranslated(part, word) || Starts(part, word);

    /// <summary>
    /// "Erdnüsse" starts "Erdnussöl", so plural endings and umlauts are taken off. Short words only
    /// count whole ("Ei" is not in "Eisbergsalat"), but the parts of an egg are named.
    /// </summary>
    private static bool Starts(string part, string word)
    {
        var (food, name) = TasteRule.CompoundKeys(part, word);
        (food, name) = (WithoutUmlauts(food), WithoutUmlauts(name));
        return Stems(food).Any(stem => name.StartsWith(stem, StringComparison.Ordinal))
            || (food is "ei" or "eier" && EggParts.Any(egg => name.StartsWith(egg, StringComparison.Ordinal)));
    }

    private static IEnumerable<string> Stems(string food) =>
        PluralEndings.Where(ending => food.EndsWith(ending, StringComparison.Ordinal))
            .Select(ending => food[..^ending.Length])
            .Where(stem => stem.Length >= MinStart);

    private static string WithoutUmlauts(string text) => text.Replace('ä', 'a').Replace('ö', 'o').Replace('ü', 'u');
}
