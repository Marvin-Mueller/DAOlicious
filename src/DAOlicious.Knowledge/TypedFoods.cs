using System.Text.Json;

namespace DAOlicious.Knowledge;

/// <summary>
/// Finds the German name of a food a person typed in English or Spanish, so the lists, which are
/// German, can rate it (docs/features/plate-photo.md). Reads names.json backwards and adds the
/// everyday foods of data/typed-foods.json. Ingest only.
/// </summary>
public sealed class TypedFoods
{
    private static readonly JsonSerializerOptions JsonOptions = new() { AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip };

    private static readonly Lazy<TypedFoods> EmbeddedFoods = new(() => new TypedFoods(EmbeddedData.Read("typed-foods.json"), NameTranslations.Embedded));

    private readonly Dictionary<string, Dictionary<string, string>> _data;
    private readonly NameTranslations _names;

    /// <summary>The embedded data, parsed once.</summary>
    public static TypedFoods Embedded => EmbeddedFoods.Value;

    /// <summary>Parses the content of a typed-foods.json.</summary>
    public TypedFoods(string json, NameTranslations names)
    {
        ArgumentNullException.ThrowIfNull(names);
        _data = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(json, JsonOptions)
            ?? throw new InvalidOperationException("typed-foods.json could not be deserialised.");
        _names = names;
    }

    /// <summary>The German names behind a typed food: the everyday one, or all that share the translation; empty for German text and unknown words.</summary>
    public IReadOnlyList<string> InGerman(string text, string? language)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (language is null || !_data.TryGetValue(language, out var everyday))
        {
            return [];
        }

        foreach (var form in Forms(text.Trim().ToUpperInvariant()))
        {
            if (everyday.FirstOrDefault(e => string.Equals(e.Key, form, StringComparison.OrdinalIgnoreCase)) is { Value: { } common })
            {
                return [common];
            }

            var found = _names.GermanFor(form, language);
            if (found.Count > 0)
            {
                return found;
            }
        }

        return [];
    }

    /// <summary>
    /// Whether a food typed in <paramref name="language"/> without a translation is a known name as
    /// a whole. Otherwise a German word inside it may rate only a part: "peanut butter" as butter.
    /// </summary>
    public bool IsWholeName(string text, string? language)
    {
        ArgumentNullException.ThrowIfNull(text);
        return language is null || !_data.ContainsKey(language) || _names.IsKnown(text.Trim());
    }

    /// <summary>The name in <paramref name="language"/>, or the German one when nobody translated it.</summary>
    public string Shown(string german, string? language) =>
        language is not null && _names.For(german)?.TryGetValue(language, out var name) == true ? name : german;

    /// <summary>
    /// Whether two German names are spellings of one food: case, umlauts, singular and plural
    /// ("Ei", "Eier"), and the word endings listed as the same.
    /// </summary>
    public bool SameWord(string a, string b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var (x, y) = (Fold(a), Fold(b));
        return (x.Length <= y.Length ? IsPluralOf(y, x) : IsPluralOf(x, y))
            // "Eier" and "Rinder" keep their vowel, but "Kräuter" are herbs, not more "Kraut".
            && (Math.Abs(x.Length - y.Length) != 2 || !EndsWithEr(x, y) || HasUmlaut(a) == HasUmlaut(b));
    }

    private static readonly string[] GermanEndings = ["", "e", "n", "en", "er"];

    private static bool EndsWithEr(string x, string y) => (x.Length > y.Length ? x : y).EndsWith("er", StringComparison.Ordinal);

    private static bool HasUmlaut(string word) => word.IndexOfAny(['ä', 'ö', 'ü', 'Ä', 'Ö', 'Ü']) >= 0;

    private const int MinLengthForS = 3;

    private static bool IsPluralOf(string longer, string word) => word.Length > 0
        && (GermanEndings.Any(e => longer == word + e)
            // "Steaks", but "Eis" is no plural of "Ei".
            || (word.Length > MinLengthForS && longer == word + "s"));

    private string Fold(string name)
    {
        var word = name.Trim();
        var same = _data.GetValueOrDefault("same")?.FirstOrDefault(s => word.EndsWith(s.Key, StringComparison.OrdinalIgnoreCase)) ?? default;
        // "Walnüsse" and "Walnuss" differ by the umlaut too.
        return TraitMatcher.Fold(same.Key is null ? word : word[..^same.Key.Length] + same.Value)
            .Replace("ae", "a", StringComparison.Ordinal)
            .Replace("oe", "o", StringComparison.Ordinal)
            .Replace("ue", "u", StringComparison.Ordinal);
    }

    /// <summary>The word as typed, then its other number ("egg" for "eggs", "berries" for "berry").</summary>
    private static IEnumerable<string> Forms(string word)
    {
        yield return word;
        yield return word + "S";
        yield return word + "ES";
        if (word.EndsWith('Y', StringComparison.Ordinal))
        {
            yield return word[..^1] + "IES";
        }

        foreach (var (ending, singular) in new[] { ("IES", "Y"), ("ES", ""), ("S", "") })
        {
            if (word.Length > ending.Length + 1 && word.EndsWith(ending, StringComparison.Ordinal))
            {
                yield return word[..^ending.Length] + singular;
            }
        }
    }
}
