using DAOlicious.Domain;

namespace DAOlicious.Web.EatingOut;

/// <summary>
/// The foods people wrote down themselves ("not tolerated" and disliked), as a host needs them compared
/// (docs/features/host-guide.md). Wider than <see cref="TasteRule"/> and the verdict, which the household's
/// own lists use: any language of the app, lists typed as one entry, and a word inside a longer name. On the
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

    /// <summary>What a person may have typed for fish in general.</summary>
    private static readonly string[] Fish = ["fisch", "fish", "pescado"];

    private readonly List<string> _foods = [.. entries.SelectMany(FoodsOf).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// Whether an entry means fish as such, alone or in a list. "Geräucherter Fisch" or "fish sauce" do
    /// not: that person still eats fresh fish.
    /// </summary>
    public bool MeanFish => _foods.Any(food => Fish.Any(fish => TasteRule.MatchesTranslated(food, fish)));

    /// <summary>Whether one of the foods is in a German name or in a name in another language.</summary>
    public bool AreIn(IEnumerable<string?> german, IEnumerable<string?> translated) =>
        _foods.Count > 0
        && (german.Any(name => _foods.Any(food => TasteRule.MatchesFood(food, name)))
            || translated.OfType<string>().Select(Parts).Any(name => _foods.Any(food => HasRun(name, Parts(food)))));

    private static IEnumerable<string> FoodsOf(string entry) =>
        entry.Split(ListSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(WithoutQuantifier);

    private static string WithoutQuantifier(string food) =>
        food.Split(' ', 2) is [var first, var rest] && Quantifiers.Contains(first, StringComparer.OrdinalIgnoreCase) ? rest : food;

    private static string[] Parts(string name) => name.Split(NameSeparators, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// Whether the parts of a food stand in the name side by side, each in singular or plural or as the
    /// end of a compound ("milk" in "buttermilk").
    /// </summary>
    private static bool HasRun(string[] name, string[] food) =>
        food.Length > 0 && Enumerable.Range(0, Math.Max(0, name.Length - food.Length + 1))
            .Any(start => food.Index().All(part => Meets(part.Item, name[start + part.Index])));

    private static bool Meets(string part, string word) => TasteRule.Matches(part, word) || TasteRule.MatchesTranslated(part, word);
}
