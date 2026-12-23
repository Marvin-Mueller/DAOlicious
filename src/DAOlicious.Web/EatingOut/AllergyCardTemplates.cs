using System.Collections.Frozen;
using System.Text.Json;
using DAOlicious.Domain;

namespace DAOlicious.Web.EatingOut;

/// <summary>One card language: its reviewed state and the sentences by template key.</summary>
public sealed record CardLanguage(string Code, string Name, bool Reviewed, FrozenDictionary<string, string> Texts)
{
    /// <summary>The sentence for a key (the key itself if missing; the completeness test forbids that).</summary>
    public string this[string key] => Texts.TryGetValue(key, out var text) ? text : key;

    /// <summary>
    /// "Not even traces" for a line. A sentence that ends on what is fine ("rye, barley and oats
    /// are fine") has its own words that name the allergen, or the limit would seem to be about those.
    /// </summary>
    public string TracesFor(string key) => Texts.GetValueOrDefault($"{key}.traces") ?? this["traces"];
}

/// <summary>
/// The fixed, reviewed sentences of the kitchen card per restaurant language (ADR 0033),
/// loaded once from the embedded <c>EatingOut/allergy-card.json</c>. Domain text for the
/// staff, independent of the UI language (ADR 0008 covers only the UI). No translation at
/// runtime.
/// </summary>
public sealed class AllergyCardTemplates
{
    /// <summary>Keys every language needs besides <see cref="AllergyCard.AllKeys"/>.</summary>
    public static readonly IReadOnlyList<string> FixedKeys =
        [
            "name", "title", "intro.one", "intro.party", "intro.choice.one", "intro.choice.party",
            "avoid.heading", "traces", "ask.heading", "thanks", "note", "note.choice",
        ];

    private static readonly Lazy<AllergyCardTemplates> SharedInstance = new(() => Parse(ReadEmbedded()));

    private readonly FrozenDictionary<string, CardLanguage> _byCode;

    private AllergyCardTemplates(IReadOnlyList<CardLanguage> languages)
    {
        Languages = languages;
        _byCode = languages.ToFrozenDictionary(l => l.Code, StringComparer.Ordinal);
    }

    /// <summary>The templates embedded in this assembly.</summary>
    public static AllergyCardTemplates Shared => SharedInstance.Value;

    /// <summary>Card languages in file order.</summary>
    public IReadOnlyList<CardLanguage> Languages { get; }

    /// <summary>
    /// The card language for a code, else the UI's base language, else English.
    /// </summary>
    public CardLanguage Pick(string? code, string uiBaseLanguage) =>
        (code is null ? null : _byCode.GetValueOrDefault(code))
        ?? _byCode.GetValueOrDefault(uiBaseLanguage)
        ?? _byCode["en"];

    /// <summary>Parses the template file (JSON object per language code).</summary>
    public static AllergyCardTemplates Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        List<CardLanguage> languages = [];
        foreach (var lang in doc.RootElement.EnumerateObject())
        {
            var reviewed = lang.Value.TryGetProperty("reviewed", out var r) && r.ValueKind == JsonValueKind.True;
            var texts = lang.Value.EnumerateObject()
                .Where(p => p.Value.ValueKind == JsonValueKind.String)
                .ToFrozenDictionary(p => p.Name, p => p.Value.GetString() ?? "", StringComparer.Ordinal);
            languages.Add(new CardLanguage(lang.Name, texts.GetValueOrDefault("name", lang.Name), reviewed, texts));
        }

        return new AllergyCardTemplates(languages);
    }

    private static string ReadEmbedded()
    {
        using var stream = typeof(AllergyCardTemplates).Assembly
            .GetManifestResourceStream("DAOlicious.Web.EatingOut.allergy-card.json")
            ?? throw new InvalidOperationException("Embedded allergy-card.json is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
