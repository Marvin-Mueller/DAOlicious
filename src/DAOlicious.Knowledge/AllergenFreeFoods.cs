using System.Text.Json;
using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Foods checked to carry no allergen, no lactose and no other trait (allergen-free.json,
/// ADR 0070). The histamine list says nothing about allergens, so a food only it knows is fully
/// known only when it stands here. The match is strict on purpose: every word of the name must be
/// a listed food or a describing word, and a compound needs a known first part, because a wrong
/// hit would hide a missing allergen. Ingest only.
/// </summary>
public sealed partial class AllergenFreeFoods
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private static readonly Lazy<AllergenFreeFoods> EmbeddedFoods = new(() => LoadFromJson(EmbeddedData.Read("allergen-free.json")));

    /// <summary>Plural and linking endings of a food ("Kürbis|se", "Limette|n|saft").</summary>
    private static readonly string[] FoodEndings = ["", "e", "n", "en", "s", "se"];

    private static readonly string[] AdjectiveEndings = ["", .. NutritionKnowledge.AdjectiveEndings];

    private readonly HashSet<string> _foods;
    private readonly HashSet<string> _names;
    private readonly HashSet<string> _describing;
    private readonly HashSet<string> _prefixes;
    private readonly HashSet<string> _forms;
    private readonly string[] _changing;
    private readonly string[] _coatings;
    private readonly HashSet<string> _addsNothing;
    private readonly HashSet<string> _foreignAddsNothing;
    private readonly string[] _endings;
    private readonly int _longestFood;

    /// <summary>One list per group with describing words of its own: they count only next to its foods.</summary>
    private readonly AllergenFreeFoods[] _ownWords;

    private AllergenFreeFoods(FileRaw raw)
        : this(raw, raw.Groups!, [])
    {
        _ownWords = [.. raw.Groups!.Where(g => g.Describing is { Count: > 0 })
            .Select(g => new AllergenFreeFoods(raw, [g], g.Describing!))];
    }

    private AllergenFreeFoods(FileRaw raw, IReadOnlyList<GroupRaw> groups, IReadOnlyList<string> ownDescribing)
    {
        _foods = [.. Folded(groups.SelectMany(g => g.Foods!))];
        _names = [.. Folded(groups.SelectMany(g => g.Names ?? []))];
        _describing = [.. Folded(raw.Describing ?? []), .. Folded(ownDescribing)];
        _prefixes = [.. Folded(raw.Prefixes ?? [])];
        _forms = [.. Folded(raw.Forms ?? [])];
        _changing = [.. Folded(raw.Changing ?? [])];
        _coatings = [.. Folded(raw.Coatings ?? [])];
        _addsNothing = [.. Folded(raw.AddsNothing ?? [])];
        _foreignAddsNothing = [.. Folded(raw.ForeignAddsNothing ?? [])];
        _endings = [.. Folded(raw.Endings ?? [])];
        _longestFood = _foods.Max(f => f.Split(' ').Length);
        _ownWords = [];
    }

    /// <summary>The embedded list.</summary>
    public static AllergenFreeFoods Embedded => EmbeddedFoods.Value;

    /// <summary>The listed foods and names, folded, for consistency checks against the other lists.</summary>
    public IReadOnlyCollection<string> Names => [.. _foods, .. _names];

    /// <summary>
    /// Whether the canonical name is a checked food: a listed name, or listed foods with nothing but
    /// describing words around them ("frisches Basilikum", "Olivenöl extra vergine").
    /// </summary>
    public bool Contains(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        // A hyphen may join one compound ("Sushi-Reis") or two words ("Agar-Agar"): either may match.
        return Matches(canonicalName)
            || Matches(canonicalName.Replace("-", string.Empty, StringComparison.Ordinal))
            || _ownWords.Any(own => own.Contains(canonicalName));
    }

    /// <summary>
    /// Whether the word has an entry of its own ("Zitronengras", "Weintrauben"). Two listed foods run together
    /// ("Spinatbasilikum") are a checked food for <see cref="Contains(string)"/>, but no entry.
    /// </summary>
    public bool HasEntry(string word) => TraitMatcher.Fold(word) is var folded && (_names.Contains(folded) || IsListed(folded));

    /// <summary>
    /// Whether the food stays a checked one with every drying, pickling or filling word of its
    /// recipe line, wherever the word stands: the parser drops what follows a comma, so
    /// "Papaya, getrocknet" is only "papaya" by name.
    /// </summary>
    public bool Contains(string canonicalName, string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return Contains(canonicalName)
            && ChangingWords(line).All(word => Contains($"{canonicalName} {word}"));
    }

    /// <summary>Whether the recipe line names a drying, pickling or filling word ("Gemüse, paniert").</summary>
    public bool IsChanged(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return ChangingWords(line).Any();
    }

    /// <summary>
    /// Whether the recipe line says nothing about the food but its name, an amount and how it is
    /// cut or sold. An allow list on purpose: a word it lacks costs an honest "not checked".
    /// </summary>
    public bool AddsNothing(string line, string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return EveryWord(line, word => name.Split(' ').Contains(word) || AddsNothing(word));
    }

    /// <summary>
    /// The same for names from another language ("2 smoked salmon fillets"): with the words of that
    /// language, and the names also in the plural or joined to a cut.
    /// </summary>
    public bool AddsNothingForeign(string line, IReadOnlyCollection<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        var own = names.SelectMany(n => n.Split(' ')).ToHashSet();
        var folded = TraitMatcher.Fold(line);
        return !StripsRegex().IsMatch(folded) && EveryWord(SpoonRegex().Replace(folded, " "), word => own.Any(name => TraitMatcher.IsWithCuts(name, word))
            || AddsNothingForeign(word));
    }

    /// <summary>The same for a single folded word that is no name.</summary>
    internal bool AddsNothingForeign(string word) => _foreignAddsNothing.Contains(word) || AddsNothing(word);

    /// <summary>A French spoon; its "soupe" must not pass as a word of its own ("soupe de saumon").</summary>
    [GeneratedRegex(@"\b(?:cuilleres?|c) a (?:soupe|cafe|s|c)\b")]
    private static partial Regex SpoonRegex();

    /// <summary>"Fish strips" are mostly breaded; "cut into thin strips" and "strips of salmon" are a cut.</summary>
    [GeneratedRegex(@"(?<!\b(?:in|into)(?: \p{L}+){0,2} )\bstrips\b(?! of\b)")]
    private static partial Regex StripsRegex();

    private static bool EveryWord(string line, Func<string, bool> fits)
    {
        ArgumentNullException.ThrowIfNull(line);
        return TraitMatcher.Fold(line).Split(' ', StringSplitOptions.RemoveEmptyEntries).All(fits);
    }

    private bool AddsNothing(string word) =>
        _addsNothing.Contains(word) || Stems(word, AdjectiveEndings).Any(_describing.Contains);

    /// <summary>The folded text without its amounts and other words that add nothing ("2 Stück Zucchini" → "zucchini").</summary>
    public string WithoutFillers(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return string.Join(' ', TraitMatcher.Fold(text).Split(' ').Where(word => !_addsNothing.Contains(word)));
    }

    private IEnumerable<string> ChangingWords(string line)
    {
        var words = TraitMatcher.Fold(line).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Select((word, i) => IsDriedOff(words, i) ? null : ChangingWord(word) ?? Coating(words, i))
            .OfType<string>().Distinct();
    }

    /// <summary>"Zucchini, trocken getupft": dried off, not a dried food.</summary>
    private static bool IsDriedOff(string[] words, int at) =>
        words[at] == "trocken" && at + 1 < words.Length
        && (words[at + 1].Contains("tupf", StringComparison.Ordinal) || words[at + 1].Contains("schuettel", StringComparison.Ordinal)
            || words[at + 1].Contains("schleuder", StringComparison.Ordinal) || words[at + 1].Contains("rieben", StringComparison.Ordinal));

    /// <summary>
    /// The sauce or crust the food comes in ("Mais, in Marinade", "in Grillsauce"), but not the one it is
    /// bought for ("Olivenöl für die Marinade").
    /// </summary>
    private string? Coating(string[] words, int at) =>
        words[Math.Max(0, at - 4)..at].Any(w => w is "fuer" or "zur" or "zum")
            ? null
            : _coatings.FirstOrDefault(c => words[at].EndsWith(c, StringComparison.Ordinal));

    /// <summary>The listed word behind an adjective, also as its last part ("sonnen|getrocknet|e").</summary>
    private string? ChangingWord(string word) =>
        Stems(word, AdjectiveEndings)
            .Where(stem => !stem.StartsWith("un", StringComparison.Ordinal)) // "ungewürzt"
            .Select(stem => _changing.FirstOrDefault(c => stem == c || (c.Length > 5 && stem.EndsWith(c, StringComparison.Ordinal))))
            .FirstOrDefault(c => c is not null);

    private bool Matches(string name)
    {
        var words = TraitMatcher.Fold(name).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Any(char.IsLetter)).ToArray();
        return _names.Contains(string.Join(' ', words))
            || _names.Contains(string.Join(' ', words.Where(w => !Describes(w))))
            || OnlyFoods(words);
    }

    private bool OnlyFoods(string[] words)
    {
        var foods = 0;
        for (var i = 0; i < words.Length;)
        {
            var taken = FoodLength(words, i);
            if (taken == 0 && !Describes(words[i]))
            {
                return false;
            }

            foods += taken;
            i += Math.Max(taken, 1);
        }

        return foods > 0;
    }

    /// <summary>How many words from <paramref name="start"/> on name one food ("rote bete" is two), 0 for none.</summary>
    private int FoodLength(string[] words, int start)
    {
        for (var length = Math.Min(_longestFood, words.Length - start); length > 1; length--)
        {
            if (_foods.Contains(string.Join(' ', words, start, length)))
            {
                return length;
            }
        }

        return IsFood(words[start]) ? 1 : 0;
    }

    private bool IsFood(string word) =>
        IsListed(word)
        || Stems(word, FoodEndings).Any(stem =>
            _endings.Any(ending => stem.EndsWith(ending, StringComparison.Ordinal))
            || IsCompound(stem)
            || _forms.Any(form => stem.Length > form.Length
                && stem.EndsWith(form, StringComparison.Ordinal)
                && IsFood(stem[..^form.Length])));

    /// <summary>A listed food behind a first part that adds nothing ("Spitz|kohl"); "Brat|reis" is a dish.</summary>
    private bool IsCompound(string stem) =>
        Enumerable.Range(1, stem.Length - 1).Any(at => _foods.Contains(stem[at..]) && MayPrecede(stem[..at]));

    private bool MayPrecede(string first) => _prefixes.Contains(first) || IsListed(first) || Describes(first);

    private bool IsListed(string word) => Stems(word, FoodEndings).Any(_foods.Contains);

    private bool Describes(string word) =>
        Stems(word, AdjectiveEndings).Any(_describing.Contains) || Stems(word, FoodEndings).Any(_forms.Contains);

    private static IEnumerable<string> Stems(string word, string[] endings) =>
        endings.Where(e => word.Length > e.Length && word.EndsWith(e, StringComparison.Ordinal))
            .Select(e => word[..^e.Length]);

    private static IEnumerable<string> Folded(IEnumerable<string> names) => names.Select(TraitMatcher.Fold);

    /// <summary>Parses allergen-free.json; fail-fast on a group without a reason.</summary>
    public static AllergenFreeFoods LoadFromJson(string json)
    {
        var raw = JsonSerializer.Deserialize<FileRaw>(json, JsonOptions);
        return raw?.Groups is { Count: > 0 } groups
            && groups.All(g => !string.IsNullOrWhiteSpace(g.Reason) && g.Foods is { Count: > 0 })
                ? new AllergenFreeFoods(raw)
                : throw new InvalidOperationException("allergen-free.json needs groups, each with a reason and foods.");
    }

    private sealed record FileRaw(
        IReadOnlyList<GroupRaw>? Groups,
        IReadOnlyList<string>? Endings,
        IReadOnlyList<string>? Prefixes,
        IReadOnlyList<string>? Forms,
        IReadOnlyList<string>? Changing,
        IReadOnlyList<string>? Coatings,
        IReadOnlyList<string>? AddsNothing,
        IReadOnlyList<string>? ForeignAddsNothing,
        IReadOnlyList<string>? Describing);

    private sealed record GroupRaw(string? Reason, IReadOnlyList<string>? Foods, IReadOnlyList<string>? Names, IReadOnlyList<string>? Describing);
}
