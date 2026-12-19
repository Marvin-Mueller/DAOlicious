using System.Collections.Frozen;
using System.Text.Json;

namespace DAOlicious.Web.Localization;

/// <summary>
/// All UI texts of every language, loaded once from the embedded files
/// <c>Locales/&lt;code&gt;.json</c> (flat "Area.Key": "Text" objects). Each language is
/// resolved up front: its fallback chain first, its own file on top. Swiss Standard German
/// inherits German with ß written as ss. Lookups at runtime are plain dictionary reads.
/// </summary>
public sealed class TextCatalog
{
    private static readonly Lazy<TextCatalog> SharedInstance = new(() => Load(ReadEmbedded));

    private readonly FrozenDictionary<string, FrozenDictionary<string, string>> _byLanguage;

    private static readonly JsonSerializerOptions FileOptions = new()
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private TextCatalog(FrozenDictionary<string, FrozenDictionary<string, string>> byLanguage)
    {
        _byLanguage = byLanguage;
    }

    /// <summary>The catalog built from the files embedded in this assembly.</summary>
    public static TextCatalog Shared => SharedInstance.Value;

    /// <summary>Raw key/value pairs of one language file exactly as written (for checks and tests).</summary>
    public static IReadOnlyDictionary<string, string> ReadFile(UiLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);
        return Parse(ReadEmbedded(language.Code));
    }

    /// <summary>Builds a catalog from a file reader (code → JSON text or null).</summary>
    public static TextCatalog Load(Func<string, string?> readFile)
    {
        ArgumentNullException.ThrowIfNull(readFile);
        var resolved = new Dictionary<string, FrozenDictionary<string, string>>(StringComparer.Ordinal);

        FrozenDictionary<string, string> Resolve(UiLanguage lang)
        {
            if (resolved.TryGetValue(lang.Code, out var done))
            {
                return done;
            }

            var texts = new Dictionary<string, string>(StringComparer.Ordinal);
            if (UiLanguage.Find(lang.Fallback) is { } parent)
            {
                var swiss = lang == UiLanguage.SwissGerman;
                foreach (var (key, value) in Resolve(parent))
                {
                    texts[key] = swiss ? value.Replace("ß", "ss", StringComparison.Ordinal) : value;
                }
            }

            foreach (var (key, value) in Parse(readFile(lang.Code)))
            {
                texts[key] = value;
            }

            var frozen = texts.ToFrozenDictionary(StringComparer.Ordinal);
            resolved[lang.Code] = frozen;
            return frozen;
        }

        foreach (var lang in UiLanguage.All)
        {
            _ = Resolve(lang);
        }

        return new TextCatalog(resolved.ToFrozenDictionary(StringComparer.Ordinal));
    }

    /// <summary>Suffix of the plain-language version of a key (<c>Verdict.Red.Explanation.Plain</c>).</summary>
    public const string PlainSuffix = ".Plain";

    /// <summary>
    /// Text for a key; the key itself when it is unknown (CI makes sure that never ships).
    /// With <paramref name="plain"/>, the key's <see cref="PlainSuffix"/> version wins where one exists.
    /// </summary>
    public string Get(UiLanguage language, string key, bool plain = false)
    {
        ArgumentNullException.ThrowIfNull(language);
        var texts = _byLanguage.GetValueOrDefault(language.Code);
        var simple = plain ? texts?.GetValueOrDefault(key + PlainSuffix) : null;
        return simple ?? texts?.GetValueOrDefault(key) ?? key;
    }

    /// <summary>Formats a text reference: placeholders {0}, {1} … with the language's culture.</summary>
    public string Format(UiLanguage language, TextRef text, bool plain = false)
    {
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(text);

        if (text.Key == TextRef.RawKey)
        {
            return string.Concat(text.Args.Select(a => Arg(language, a, plain)));
        }

        if (text.Key == TextRef.ListKey)
        {
            var items = text.Args.Select(a => Arg(language, a, plain)).ToList();
            return items.Count switch
            {
                0 => "",
                1 => items[0],
                _ => string.Format(
                    language.Culture,
                    Get(language, "Common.ListLast", plain),
                    string.Join(", ", items.Take(items.Count - 1)),
                    items[^1]),
            };
        }

        var template = Get(language, text.Key, plain);
        return text.Args.Count == 0
            ? template
            : string.Format(language.Culture, template, [.. text.Args.Select(a => (object)Arg(language, a, plain))]);
    }

    private string Arg(UiLanguage language, object? arg, bool plain) => arg switch
    {
        TextRef nested => Format(language, nested, plain),
        IFormattable f => f.ToString(null, language.Culture),
        null => "",
        _ => arg.ToString() ?? "",
    };

    private static Dictionary<string, string> Parse(string? json)
    {
        return string.IsNullOrWhiteSpace(json)
            ? [with(StringComparer.Ordinal)]
            : new Dictionary<string, string>(
                JsonSerializer.Deserialize<Dictionary<string, string>>(json, FileOptions) ?? [],
                StringComparer.Ordinal);
    }

    private static string? ReadEmbedded(string code)
    {
        using var stream = typeof(TextCatalog).Assembly.GetManifestResourceStream($"DAOlicious.Web.Locales.{code}.json");
        if (stream is null)
        {
            return null;
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
