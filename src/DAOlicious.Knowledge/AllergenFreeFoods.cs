using System.Text.Json;

namespace DAOlicious.Knowledge;

/// <summary>
/// Foods checked to carry no allergen, no lactose and no other trait (allergen-free.json,
/// ADR 0070). The histamine list says nothing about allergens, so a food only it knows is fully
/// known only when it stands here. The match is strict on purpose: every word of the name must be
/// a listed food or a describing word, and a compound needs a known first part, because a wrong
/// hit would hide a missing allergen. Ingest only.
/// </summary>
public sealed class AllergenFreeFoods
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

    private IEnumerable<string> ChangingWords(string line) =>
        TraitMatcher.Fold(line).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(ChangingWord).OfType<string>().Distinct();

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
        IReadOnlyList<string>? Describing);

    private sealed record GroupRaw(string? Reason, IReadOnlyList<string>? Foods, IReadOnlyList<string>? Names, IReadOnlyList<string>? Describing);
}
