using DAOlicious.Domain;

namespace DAOlicious.Web.EatingOut;

/// <summary>
/// The foods people wrote down themselves ("not tolerated" and disliked), as a host needs them compared
/// (docs/features/host-guide.md). Wider than <see cref="TasteRule"/> and the verdict, which the household's
/// own lists use: any language of the app, lists typed as one entry, and a word anywhere in a longer one. On the
/// host's page a dish too few does no harm; a dish with a food from the list above it does.
/// </summary>
/// <param name="entries">The entries as typed.</param>
/// <param name="translated">
/// Names of the household's ingredients in other languages (<c>IRecipeQuery.TranslatedIngredients</c>). With them
/// "rice" is looked for as "reis" too, so it is found in foods nobody translated.
/// </param>
internal sealed class OwnWords(IEnumerable<string> entries, IReadOnlyDictionary<string, IReadOnlyList<string>>? translated = null)
{
    /// <summary>What separates the foods of a list typed as one entry.</summary>
    private static readonly string[] ListSeparators = [" und ", " and ", " y ", " oder ", " or ", " o ", ",", ";", "/", "&", "+"];

    /// <summary>"Alle Fische", "no fish": the food behind it is meant.</summary>
    private static readonly string[] Quantifiers =
        ["alle", "alles", "jeder", "jede", "jeden", "kein", "keine", "keinen", "all", "any", "every", "no", "todo", "todos", "toda", "todas", "ningún"];

    private static readonly char[] NameSeparators = [' ', '-', '/', ',', ';', ':', '.', '(', ')', '"', '„', '“', '”', '«', '»'];

    /// <summary>German plural endings, and none.</summary>
    private static readonly string[] PluralEndings = ["", "en", "n", "e", "s"];

    /// <summary>How a food is prepared says nothing about which food is meant: "rohe Zwiebeln".</summary>
    private static readonly string[] States =
        ["roh", "rohe", "roher", "rohes", "rohen", "frisch", "frische", "frischer", "frisches", "frischen", "raw", "fresh", "crudo", "cruda", "crudos", "crudas"];

    /// <summary>"Ei" is too short to look for inside a word ("Eisbergsalat"), so its words are named.</summary>
    private static readonly string[] EggStarts = ["eier", "eigelb", "eiwei", "eiklar", "eidotter", "eischnee"];

    /// <inheritdoc cref="EggStarts"/>
    private static readonly string[] EggEnds = ["vollei", "huhnerei", "wachtelei", "ruhrei", "spiegelei"];

    /// <summary>A food this long counts inside a longer word.</summary>
    private const int MinInside = 4;

    /// <summary>Shorter, but clear at the end of a word ("hazelnut").</summary>
    private const string Nut = "nut";

    /// <summary>What a person may have typed for fish in general.</summary>
    private static readonly string[] Fish = ["fisch", "fish", "pescado"];

    private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _translated = translated ?? new Dictionary<string, IReadOnlyList<string>>();

    private readonly List<string> _foods = [.. entries.SelectMany(FoodsOf)
        .SelectMany(food => (translated is null ? [] : GermanOf(food, translated)).Prepend(food))
        .Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// The foods as typed that no ingredient of the household has as its whole name in another language:
    /// "basmati rice" alone does not tell the German word for "rice". Only a person can compare them for sure.
    /// </summary>
    public IReadOnlyList<string> Unplaced { get; } = translated is null ? [] : [.. entries.SelectMany(FoodsOf)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Where(food => !translated.Values.Any(names => names.Any(name => TasteRule.MatchesTranslated(food, name))) && !IsGerman(food, translated))];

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

    /// <summary>"reis" for "rice", also when the recipes only translate it as "basmati rice".</summary>
    private static IEnumerable<string> GermanOf(string food, IReadOnlyDictionary<string, IReadOnlyList<string>> translated)
    {
        var parts = Parts(food);
        return translated.Where(t => t.Value.Any(name => HasRun(Parts(name), parts))).Select(t => t.Key);
    }

    /// <summary>
    /// A German name itself, or part of one but of no translated one: "Kokos" in "kokosmilch", not
    /// "corn" in "cornflakes".
    /// </summary>
    private static bool IsGerman(string food, IReadOnlyDictionary<string, IReadOnlyList<string>> translated)
    {
        var parts = Parts(food);
        return translated.Keys.Any(name => TasteRule.MatchesTranslated(food, name))
            || (translated.Keys.Any(name => HasRun(Parts(name), parts))
                && !translated.Values.Any(names => names.Any(name => HasRun(Parts(name), parts))));
    }

    /// <summary>The names of one ingredient in other languages, as far as the recipes know them.</summary>
    public IReadOnlyList<string> NamesOf(string canonicalName) => _translated.GetValueOrDefault(canonicalName) ?? [];

    private static IEnumerable<string> FoodsOf(string entry) =>
        entry.Split(ListSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(food => WithoutFirst(WithoutFirst(WithoutNote(food), Quantifiers), States))
            .Where(food => food.Length > 0);

    /// <summary>"Champignons (roh)" is the food in front of the bracket.</summary>
    private static string WithoutNote(string food) => food.Split('(')[0].Trim() is { Length: > 0 } plain ? plain : food.Trim('(', ')', ' ');

    private static string WithoutFirst(string food, string[] words) =>
        food.Split(' ', 2) is [var first, var rest] && words.Contains(first, StringComparer.OrdinalIgnoreCase) ? rest : food;

    private static string[] Parts(string name) => name.Split(NameSeparators, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Whether the parts of a food stand in the name side by side, each alone or inside a longer word.</summary>
    private static bool HasRun(string[] name, string[] food) =>
        food.Length > 0 && Enumerable.Range(0, Math.Max(0, name.Length - food.Length + 1))
            .Any(start => food.Index().All(part => Meets(part.Item, name[start + part.Index])));

    private static bool Meets(string part, string word) =>
        TasteRule.Matches(part, word) || TasteRule.MatchesTranslated(part, word) || IsInside(part, word);

    /// <summary>
    /// "Kirsche" is in "Sauerkirschen" and "Nüsse" in "Walnusskerne": umlauts and plural endings are
    /// taken off, then the stem counts anywhere in the word.
    /// </summary>
    private static bool IsInside(string part, string word)
    {
        var (food, name) = TasteRule.CompoundKeys(part, word);
        (food, name) = (Plain(food), Plain(name));
        return food switch
        {
            "ei" or "eier" => name is "ei" || EggStarts.Any(egg => name.StartsWith(egg, StringComparison.Ordinal))
                || EggEnds.Any(egg => name.EndsWith(egg, StringComparison.Ordinal)),
            Nut or "nuts" => name.EndsWith(Nut, StringComparison.Ordinal) || name.EndsWith("nuts", StringComparison.Ordinal),
            // The one common food that only sounds like it holds the other.
            "reis" when name.StartsWith("preiselbeer", StringComparison.Ordinal) => false,
            _ => name == food || Stems(food).Any(stem => name.Contains(stem, StringComparison.Ordinal)),
        };
    }

    private static IEnumerable<string> Stems(string food) =>
        PluralEndings.Where(ending => food.EndsWith(ending, StringComparison.Ordinal))
            .Select(ending => food[..^ending.Length])
            .Where(stem => stem.Length >= MinInside);

    /// <summary>Without umlauts, and the Spanish plural of "nuez" and "pez" in the singular.</summary>
    private static string Plain(string text)
    {
        var plain = text.Replace('ä', 'a').Replace('ö', 'o').Replace('ü', 'u');
        return plain.EndsWith("eces", StringComparison.Ordinal) ? plain[..^3] + "z" : plain;
    }
}
