using System.Collections.Frozen;
using System.Text.Json;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Roadmap;

/// <summary>
/// Backlog titles in the reader's language. The backlog (<c>docs/automation/ideas.md</c>)
/// is English, like everything in the repository; translations of its short titles live in
/// <c>Locales/roadmap/&lt;code&gt;.json</c> as flat <c>"slug": "Title"</c> objects. Every
/// entry is optional: a slug without a translation keeps the English title, so new ideas
/// show up right away and get their translation later.
/// A language looks along its fallback chain only within its own base language (Zurich
/// German → Swiss Standard German → German, with ß written as ss for the Swiss variants),
/// never into another one: a Spanish reader gets the English original, not German.
/// Loaded once, lookups are dictionary reads; pure and deterministic.
/// </summary>
public sealed class RoadmapTitles
{
    private static readonly Lazy<RoadmapTitles> SharedInstance = new(() => Load(ReadEmbedded));

    private static readonly JsonSerializerOptions FileOptions = new()
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly FrozenDictionary<string, FrozenDictionary<string, string>> _byLanguage;

    private RoadmapTitles(FrozenDictionary<string, FrozenDictionary<string, string>> byLanguage)
    {
        _byLanguage = byLanguage;
    }

    /// <summary>The titles embedded in this assembly.</summary>
    public static RoadmapTitles Shared => SharedInstance.Value;

    /// <summary>Builds the titles from a file reader (language code → JSON text or null).</summary>
    public static RoadmapTitles Load(Func<string, string?> readFile)
    {
        ArgumentNullException.ThrowIfNull(readFile);
        return new RoadmapTitles(UiLanguage.All.ToFrozenDictionary(
            l => l.Code,
            l => Parse(readFile(l.Code)),
            StringComparer.Ordinal));
    }

    /// <summary>
    /// The title of <paramref name="slug"/> in <paramref name="language"/>, or
    /// <paramref name="original"/> (the English backlog or pull request title) when there is none.
    /// </summary>
    public string For(UiLanguage language, string slug, string original)
    {
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(original);
        if (string.IsNullOrEmpty(slug))
        {
            return original;
        }

        for (var lang = language; lang is not null && lang.BaseLanguage == language.BaseLanguage; lang = UiLanguage.Find(lang.Fallback))
        {
            if (_byLanguage.TryGetValue(lang.Code, out var titles) && titles.TryGetValue(slug, out var title))
            {
                return language != UiLanguage.German && language.BaseLanguage == "de"
                    ? title.Replace("\u00DF", "ss", StringComparison.Ordinal)
                    : title;
            }
        }

        return original;
    }

    /// <summary>Raw slug/title pairs of one language file as written (for checks and tests).</summary>
    public static IReadOnlyDictionary<string, string> ReadFile(UiLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);
        return Parse(ReadEmbedded(language.Code));
    }

    private static FrozenDictionary<string, string> Parse(string? json) =>
        string.IsNullOrWhiteSpace(json)
            ? []
            : (JsonSerializer.Deserialize<Dictionary<string, string>>(json, FileOptions) ?? [])
                .Where(e => !string.IsNullOrWhiteSpace(e.Value))
                .ToFrozenDictionary(e => e.Key, e => e.Value.Trim(), StringComparer.Ordinal);

    private static string? ReadEmbedded(string code)
    {
        using var stream = typeof(RoadmapTitles).Assembly.GetManifestResourceStream($"DAOlicious.Web.Roadmap.{code}.json");
        if (stream is null)
        {
            return null;
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
