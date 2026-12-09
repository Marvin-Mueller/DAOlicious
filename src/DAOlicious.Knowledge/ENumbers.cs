using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// E numbers and their names (e-numbers.json): a label line written as an E number ("e330")
/// is looked up under the additive's name ("citronensäure"), so both spellings find the same
/// entry in every list. Only a name, never a judgement. Ingest only.
/// </summary>
public sealed partial class ENumbers
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private static readonly Lazy<ENumbers> EmbeddedAliases = new(LoadEmbedded);

    private readonly Dictionary<string, string> _names;

    private ENumbers(Dictionary<string, string> names)
    {
        _names = names;
    }

    /// <summary>The embedded table.</summary>
    public static ENumbers Embedded => EmbeddedAliases.Value;

    /// <summary>Code → name, for consistency checks against the other lists.</summary>
    public IReadOnlyDictionary<string, string> Names => _names;

    /// <summary>
    /// The additive's name for an E number in the canonical spelling of ingest ("e330",
    /// case ignored); any other name, and an E number not in the table, as it is.
    /// </summary>
    public string Resolve(string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return _names.TryGetValue(canonicalName.Trim(), out var name) ? name : canonicalName;
    }

    /// <summary>Parses e-numbers.json; fail-fast on a malformed code, a missing name or a duplicate code.</summary>
    public static ENumbers LoadFromJson(string json)
    {
        var raw = JsonSerializer.Deserialize<FileRaw>(json, JsonOptions)
            ?? throw new InvalidOperationException("e-numbers.json could not be deserialised.");
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var alias in raw.Aliases ?? [])
        {
            var code = alias.Code?.Trim() ?? string.Empty;
            var name = alias.Name?.Trim() ?? string.Empty;
            if (!Code().IsMatch(code) || name.Length == 0 || Code().IsMatch(name))
            {
                throw new InvalidOperationException($"E number alias needs a code like 'e330' and a name: '{alias.Code}' → '{alias.Name}'.");
            }

            if (!names.TryAdd(code, name))
            {
                throw new InvalidOperationException($"E number listed twice: '{code}'.");
            }
        }

        return new ENumbers(names);
    }

    private static ENumbers LoadEmbedded()
    {
        const string resourceName = "DAOlicious.Knowledge.data.e-numbers.json";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' not found.");
        using var reader = new StreamReader(stream);
        return LoadFromJson(reader.ReadToEnd());
    }

    // Same spelling as ingest writes (label_names.py): "e", three or four digits, an optional letter.
    [GeneratedRegex("^e[0-9]{3,4}[a-z]?$", RegexOptions.CultureInvariant)]
    private static partial Regex Code();

    private sealed record FileRaw(IReadOnlyList<AliasRaw>? Aliases);

    private sealed record AliasRaw(string? Code, string? Name);
}
