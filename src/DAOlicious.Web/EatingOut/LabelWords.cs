using System.Collections.Frozen;
using System.Text.Json;
using DAOlicious.Domain;

namespace DAOlicious.Web.EatingOut;

/// <summary>
/// A word printed on packs in the card language. <see cref="Gloss"/> names a hand-written
/// category ("aged", "smoked") whose meaning comes from the UI locale; allergen words have
/// none, their topic heading says what they mean.
/// </summary>
public sealed record LabelWord(string Word, string? Gloss);

/// <summary>The words for one card topic: free-from claims to look for and words that mean it is in.</summary>
public sealed record LabelTopic(string Key, IReadOnlyList<string> LookFor, IReadOnlyList<LabelWord> WatchFor);

/// <summary>Label words of one card language (docs/features/travel-packs.md), with its reviewed state.</summary>
public sealed record LabelLanguage(string Code, bool Reviewed, string MayContain, FrozenDictionary<string, LabelTopic> Topics);

/// <summary>What the label block shows for a party in one card language.</summary>
public sealed record LabelWordsForParty(LabelLanguage Language, IReadOnlyList<LabelTopic> Topics, bool ShowMayContain)
{
    /// <summary>Whether there is anything to show.</summary>
    public bool IsEmpty => Topics.Count == 0;
}

/// <summary>
/// The words to look for on packs per card language, loaded once from the embedded
/// <c>EatingOut/label-words.json</c>. Keyed by the kitchen card's own avoid keys
/// (<see cref="AllergyCard.Compose"/>), so the words are exactly as strict as the card for
/// the same party. Reviewed card data like <see cref="AllergyCardTemplates"/>; no
/// translation at runtime.
/// </summary>
public sealed class LabelWords
{
    /// <summary>Category glosses a word may name (each one a UI locale key <c>LabelWords.Gloss.&lt;id&gt;</c>).</summary>
    public static readonly IReadOnlyList<string> Glosses = ["aged", "cured", "smoked", "fermented", "vinegar", "wine"];

    private static readonly FrozenSet<string> FodmapKeys = AllergyCard.Traits
        .Where(t => Fodmap.Traits.HasFlag(t))
        .Select(AllergyCard.TraitKey)
        .ToFrozenSet(StringComparer.Ordinal);

    private static readonly Lazy<LabelWords> SharedInstance = new(() => Parse(ReadEmbedded()));

    private readonly FrozenDictionary<string, LabelLanguage> _byCode;

    private LabelWords(IReadOnlyList<LabelLanguage> languages)
    {
        Languages = languages;
        _byCode = languages.ToFrozenDictionary(l => l.Code, StringComparer.Ordinal);
    }

    /// <summary>The label words embedded in this assembly.</summary>
    public static LabelWords Shared => SharedInstance.Value;

    /// <summary>Languages in file order.</summary>
    public IReadOnlyList<LabelLanguage> Languages { get; }

    /// <summary>
    /// The words for a party in a card language: one topic per avoid line of the party's
    /// card that has words, in card order; "may contain" when an allergen topic is shown
    /// (traces do not matter for the FODMAP groups, only amounts do).
    /// Null when the language has no label words.
    /// </summary>
    public LabelWordsForParty? For(IReadOnlyList<IntoleranceSettings> party, string cardLanguage)
    {
        ArgumentNullException.ThrowIfNull(party);
        if (!_byCode.TryGetValue(cardLanguage, out var language))
        {
            return null;
        }

        List<LabelTopic> topics = [.. AllergyCard.Compose(party)
            .Where(i => i.Kind == CardItemKind.Avoid)
            .Select(i => language.Topics.GetValueOrDefault(i.Key))
            .OfType<LabelTopic>()];
        var allergens = topics.Any(t => t.Key.StartsWith("avoid.trait.", StringComparison.Ordinal) && !FodmapKeys.Contains(t.Key));
        return new LabelWordsForParty(language, topics, allergens);
    }

    /// <summary>Parses the word file (JSON object per card language code).</summary>
    public static LabelWords Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        List<LabelLanguage> languages = [];
        foreach (var lang in doc.RootElement.EnumerateObject())
        {
            var reviewed = lang.Value.TryGetProperty("reviewed", out var r) && r.ValueKind == JsonValueKind.True;
            var mayContain = lang.Value.TryGetProperty("may-contain", out var m) ? m.GetString() ?? "" : "";
            var topics = lang.Value.GetProperty("topics").EnumerateObject()
                .Select(t => new LabelTopic(t.Name, Strings(t.Value, "look-for"), Words(t.Value)))
                .ToFrozenDictionary(t => t.Key, StringComparer.Ordinal);
            languages.Add(new LabelLanguage(lang.Name, reviewed, mayContain, topics));
        }

        return new LabelWords(languages);
    }

    private static string[] Strings(JsonElement topic, string name) =>
        topic.TryGetProperty(name, out var list) ? [.. list.EnumerateArray().Select(w => w.GetString() ?? "")] : [];

    private static LabelWord[] Words(JsonElement topic) =>
        topic.TryGetProperty("watch-for", out var list)
            ? [.. list.EnumerateArray().Select(w => w.ValueKind == JsonValueKind.String
                ? new LabelWord(w.GetString() ?? "", null)
                : new LabelWord(w.GetProperty("word").GetString() ?? "", w.TryGetProperty("gloss", out var g) ? g.GetString() : null))]
            : [];

    private static string ReadEmbedded()
    {
        using var stream = typeof(LabelWords).Assembly
            .GetManifestResourceStream("DAOlicious.Web.EatingOut.label-words.json")
            ?? throw new InvalidOperationException("Embedded label-words.json is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
