using System.Reflection;
using System.Text.Json;

namespace DAOlicious.Knowledge;

/// <summary>One dish type: folded keywords of the dish name and its likely ingredients (German canonical names).</summary>
public sealed record DishType(string Type, IReadOnlyList<string> Keywords, IReadOnlyList<string> Likely);

/// <summary>
/// Likely hidden ingredients per dish type for the menu photo (hidden-ingredients.json,
/// ADR 0033, wish 14c). Ingest only: the lines it returns are rated like described ones and
/// stored with a "likely" mark, which <c>DishEstimate</c> never lets decide "probably not".
/// </summary>
public sealed class HiddenIngredients
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private HiddenIngredients(IReadOnlyList<DishType> types)
    {
        Types = types;
    }

    /// <summary>All dish types, in file order.</summary>
    public IReadOnlyList<DishType> Types { get; }

    /// <summary>
    /// Likely ingredients of a dish, in order, without duplicates and without what the menu
    /// already describes. The type the reader chose wins; only without a known type do the
    /// keywords of the dish name decide (<see cref="TypesNamedIn"/>).
    /// </summary>
    /// <param name="dishName">Dish name as on the menu, any language.</param>
    /// <param name="type">Dish type the reader chose, or null.</param>
    /// <param name="described">Canonical names the menu itself lists for the dish.</param>
    public IReadOnlyList<string> For(string dishName, string? type, IEnumerable<string> described)
    {
        ArgumentNullException.ThrowIfNull(dishName);
        ArgumentNullException.ThrowIfNull(described);
        var seen = new HashSet<string>(described.Select(TraitMatcher.Fold), StringComparer.Ordinal);
        var chosen = Types.Where(t => string.Equals(t.Type, type, StringComparison.OrdinalIgnoreCase)).ToList();
        return [.. (chosen.Count > 0 ? chosen : TypesNamedIn(dishName))
            .SelectMany(t => t.Likely)
            .Where(l => seen.Add(TraitMatcher.Fold(l)))];
    }

    /// <summary>
    /// The types a dish name names, in file order. A keyword counts only as a whole word or as
    /// the end of a compound ("Tomatensuppe", "Schokoladentorte"), also with a plural ending,
    /// never inside a word ("Tortellini" is no "Torte", "Saucisse" no "Sauce"); per word the
    /// longest matching keyword wins ("Flammkuchen" is pizza, not "Kuchen").
    /// </summary>
    public IReadOnlyList<DishType> TypesNamedIn(string dishName)
    {
        ArgumentNullException.ThrowIfNull(dishName);
        var name = TraitMatcher.Fold(dishName);
        var named = new HashSet<DishType>();

        // Phrases first; their words are then used up, so "sauce demi-glace" is a sauce, not a "glace".
        var rest = $" {name} ";
        foreach (var type in Types)
        {
            foreach (var phrase in type.Keywords.Where(k => k.Contains(' ', StringComparison.Ordinal)))
            {
                foreach (var ending in PluralEndings)
                {
                    var match = $" {phrase}{ending} ";
                    if (rest.Contains(match, StringComparison.Ordinal))
                    {
                        _ = named.Add(type);
                        rest = rest.Replace(match, "  ", StringComparison.Ordinal);
                    }
                }
            }
        }

        foreach (var word in rest.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var best = Types
                .SelectMany(t => t.Keywords.Where(k => !k.Contains(' ', StringComparison.Ordinal) && EndsWord(word, k)).Select(k => (Type: t, k.Length)))
                .OrderByDescending(m => m.Length)
                .FirstOrDefault();
            if (best.Type is not null)
            {
                _ = named.Add(best.Type);
            }
        }

        return [.. Types.Where(named.Contains)];
    }

    private static readonly string[] PluralEndings = ["", "s", "e", "n", "en", "es", "i"];

    private static bool EndsWord(string word, string keyword) =>
        PluralEndings.Any(e => word.EndsWith(keyword + e, StringComparison.Ordinal));

    /// <summary>The embedded data.</summary>
    public static HiddenIngredients LoadEmbedded()
    {
        const string resourceName = "DAOlicious.Knowledge.data.hidden-ingredients.json";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' not found.");
        using var reader = new StreamReader(stream);
        return LoadFromJson(reader.ReadToEnd());
    }

    /// <summary>Parses hidden-ingredients.json; fail-fast on a wrong version, empty or duplicate types.</summary>
    public static HiddenIngredients LoadFromJson(string json)
    {
        var raw = JsonSerializer.Deserialize<FileRaw>(json, JsonOptions)
            ?? throw new InvalidOperationException("hidden-ingredients.json could not be deserialised.");
        if (raw.Version != 1)
        {
            throw new InvalidOperationException($"hidden-ingredients.json version {raw.Version} is not supported.");
        }

        var types = new List<DishType>();
        foreach (var t in raw.Types ?? [])
        {
            var type = string.IsNullOrWhiteSpace(t.Type) ? throw new InvalidOperationException("Dish type without a name.") : t.Type.Trim();
            if (types.Any(x => x.Type == type))
            {
                throw new InvalidOperationException($"Dish type '{type}' is listed twice.");
            }

            var keywords = (t.Keywords ?? []).Select(TraitMatcher.Fold).Where(k => k.Length > 0).ToList();
            var likely = (t.Likely ?? []).Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.Trim()).ToList();
            if (keywords.Count == 0 || likely.Count == 0)
            {
                throw new InvalidOperationException($"Dish type '{type}' needs keywords and likely ingredients.");
            }

            types.Add(new DishType(type, keywords, likely));
        }

        return new HiddenIngredients(types);
    }

    private sealed class FileRaw
    {
        public int Version { get; set; }

        public List<TypeRaw>? Types { get; set; }
    }

    private sealed class TypeRaw
    {
        public string? Type { get; set; }

        public List<string>? Keywords { get; set; }

        public List<string>? Likely { get; set; }
    }
}
