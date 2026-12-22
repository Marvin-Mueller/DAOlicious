using System.Reflection;
using System.Text.Json;

namespace DAOlicious.Knowledge;

/// <summary>
/// Foods checked to carry no allergen, no lactose and no other trait (allergen-free.json,
/// ADR 0070). The histamine list says nothing about allergens, so a food only it knows is fully
/// known only when it stands here. The match is strict on purpose: every word of the name must be
/// a listed food or a describing word, because a wrong hit would hide a missing allergen. Ingest only.
/// </summary>
public sealed class AllergenFreeFoods
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private static readonly Lazy<AllergenFreeFoods> EmbeddedFoods = new(LoadEmbedded);

    /// <summary>Plural and linking endings of a food ("Kürbis|se", "Limette|n|saft").</summary>
    private static readonly string[] FoodEndings = ["", "e", "n", "en", "s", "se"];

    private static readonly string[] AdjectiveEndings = ["", .. NutritionKnowledge.AdjectiveEndings];

    /// <summary>Shorter foods end too many other words to stand for a compound.</summary>
    private const int ShortestCompoundHead = 4;

    private readonly HashSet<string> _foods;
    private readonly HashSet<string> _names;
    private readonly HashSet<string> _describing;
    private readonly string[] _compoundHeads;
    private readonly HashSet<string> _forms;
    private readonly int _longestFood;

    private AllergenFreeFoods(FileRaw raw)
    {
        _foods = [.. Folded(raw.Groups!.SelectMany(g => g.Foods ?? []))];
        _names = [.. Folded(raw.Groups!.SelectMany(g => g.Names ?? []))];
        _describing = [.. Folded(raw.Describing ?? [])];
        _forms = [.. Folded(raw.Forms ?? [])];
        _compoundHeads = [.. _foods.Where(f => f.Length >= ShortestCompoundHead && !f.Contains(' ', StringComparison.Ordinal))];
        _longestFood = _foods.Max(f => f.Split(' ').Length);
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
        return Matches(canonicalName) || Matches(canonicalName.Replace("-", string.Empty, StringComparison.Ordinal));
    }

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
            _compoundHeads.Any(head => stem.EndsWith(head, StringComparison.Ordinal))
            || _forms.Any(form => stem.Length > form.Length
                && stem.EndsWith(form, StringComparison.Ordinal)
                && IsFood(stem[..^form.Length])));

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

    private static AllergenFreeFoods LoadEmbedded()
    {
        const string resourceName = "DAOlicious.Knowledge.data.allergen-free.json";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' not found.");
        using var reader = new StreamReader(stream);
        return LoadFromJson(reader.ReadToEnd());
    }

    private sealed record FileRaw(IReadOnlyList<GroupRaw>? Groups, IReadOnlyList<string>? Forms, IReadOnlyList<string>? Describing);

    private sealed record GroupRaw(string? Reason, IReadOnlyList<string>? Foods, IReadOnlyList<string>? Names);
}
