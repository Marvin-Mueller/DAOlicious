using System.Collections.Frozen;
using System.Globalization;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.News;

/// <summary>
/// What is new, per UI language: <c>Locales/changelog/de.md</c> (German, the source of
/// versions and keys), CHANGELOG.md (English) and <c>Locales/changelog/es.md</c>, embedded
/// and parsed once at startup. A translation must have the same versions and the same
/// number of entries per group as the German file (CI checks it); entries line up by
/// position and share the German key.
/// Languages without their own file use their fallback (Swiss variants: German with ss).
/// </summary>
public sealed class NewsCatalog
{
    private static readonly Lazy<NewsCatalog> SharedInstance = new(() => Load(ReadEmbedded));

    private readonly FrozenDictionary<string, IReadOnlyList<ChangeVersion>> _byLanguage;

    private NewsCatalog(FrozenDictionary<string, IReadOnlyList<ChangeVersion>> byLanguage)
    {
        _byLanguage = byLanguage;
    }

    /// <summary>The catalog built from the embedded files.</summary>
    public static NewsCatalog Shared => SharedInstance.Value;

    /// <summary>Codes that have their own changelog file besides German (en: CHANGELOG.md).</summary>
    public static IReadOnlyList<string> TranslatedCodes { get; } = ["en", "es"];

    /// <summary>Newest version in the German changelog, or null when there is none.</summary>
    public string? Latest => Versions(UiLanguage.German) is [var newest, ..] ? newest.Version : null;

    /// <summary>Versions in a language, newest first.</summary>
    public IReadOnlyList<ChangeVersion> Versions(UiLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);
        return _byLanguage.TryGetValue(language.Code, out var v) ? v : [];
    }

    /// <summary>Keys of the newest version: the "seen" marker for <see cref="Latest"/>.</summary>
    public IReadOnlyList<string> LatestKeys =>
        Versions(UiLanguage.German) is [var newest, ..] ? [.. newest.Entries.Select(e => e.Key)] : [];

    /// <summary>
    /// Entries the reader has not seen: everything in versions after <paramref name="seen"/>,
    /// plus entries added to that same version later (their key is not in the marker).
    /// </summary>
    public IReadOnlyList<ChangeEntry> Unseen(UiLanguage language, SeenMarker seen)
    {
        ArgumentNullException.ThrowIfNull(seen);
        return [.. Versions(language)
            .Select(v => (v, c: ChangelogParser.Compare(v.Version, seen.Version)))
            .Where(x => x.c >= 0)
            .SelectMany(x => x.c > 0 ? x.v.Entries : x.v.Entries.Where(e => !seen.Keys.Contains(e.Key)))];
    }

    /// <summary>Builds a catalog from a reader (code → markdown or null).</summary>
    public static NewsCatalog Load(Func<string, string?> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        var german = WithKeys(ChangelogParser.Parse(read("de")));
        var result = new Dictionary<string, IReadOnlyList<ChangeVersion>>(StringComparer.Ordinal)
        {
            ["de"] = german,
        };

        foreach (var code in TranslatedCodes)
        {
            result[code] = Align(german, ChangelogParser.Parse(read(code)));
        }

        foreach (var lang in UiLanguage.All.Where(l => !result.ContainsKey(l.Code)))
        {
            // de-CH and the dialects: Swiss Standard German news (ss instead of ß).
            result[lang.Code] = lang.BaseLanguage == "de" && lang != UiLanguage.German
                ? [.. german.Select(Swiss)]
                : german;
        }

        return new NewsCatalog(result.ToFrozenDictionary(StringComparer.Ordinal));
    }

    private static List<ChangeVersion> WithKeys(IReadOnlyList<ChangeVersion> versions) =>
        [.. versions.Select(v => v with { Entries = [.. v.Entries.Select(e => e with { Key = ChangelogParser.KeyOf(e) })] })];

    /// <summary>
    /// Each translated entry takes the key of the German entry at the same place. Anything
    /// that does not line up falls back to German, so a reader never misses an entry.
    /// </summary>
    private static List<ChangeVersion> Align(IReadOnlyList<ChangeVersion> german, IReadOnlyList<ChangeVersion> translated)
    {
        var byVersion = translated.ToDictionary(v => v.Version, StringComparer.Ordinal);
        return [.. german.Select(de =>
        {
            if (!byVersion.TryGetValue(de.Version, out var tr))
            {
                return de;
            }

            var entries = new List<ChangeEntry>();
            foreach (var kind in Enum.GetValues<ChangeKind>())
            {
                var source = de.Of(kind).ToList();
                var target = tr.Of(kind).ToList();
                entries.AddRange(source.Count == target.Count
                    ? source.Zip(target, (s, t) => t with { Key = s.Key, Tour = s.Tour, Spot = s.Spot })
                    : source);
            }

            return de with { Entries = entries };
        })];
    }

    private static ChangeVersion Swiss(ChangeVersion v) => v with
    {
        Entries = [.. v.Entries.Select(e => e with
        {
            Title = e.Title?.Replace("\u00DF", "ss", StringComparison.Ordinal),
            Text = e.Text.Replace("\u00DF", "ss", StringComparison.Ordinal),
        })],
    };

    /// <summary>
    /// The embedded changelog of a language with the entries of <c>changelog.d/</c> merged in
    /// (ADR 0023). Unreleased fragments count as today (UTC).
    /// </summary>
    public static string? ReadEmbedded(string code)
    {
        var file = ReadResource($"DAOlicious.Web.News.{code}.md");
        return file is null ? null : ChangelogFragment.Merge(file, code, Fragments.Value, DateOnly.FromDateTime(DateTime.UtcNow));
    }

    /// <summary>The changelog fragments built into the app (changelog.d/*.md).</summary>
    public static IReadOnlyList<ChangelogFragment> EmbeddedFragments => Fragments.Value;

    private static readonly Lazy<IReadOnlyList<ChangelogFragment>> Fragments = new(LoadFragments);

    private const string FragmentPrefix = "DAOlicious.Web.News.fragment.";

    private static List<ChangelogFragment> LoadFragments()
    {
        // changelog.d/released.txt (written by the deploy from git): "<name> <ISO time>" per line.
        var released = (ReadResource("DAOlicious.Web.News.released.txt") ?? "")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(l => l.Split(' ', 2, StringSplitOptions.TrimEntries))
            .Where(p => p.Length == 2 && DateTimeOffset.TryParse(p[1], CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            .ToDictionary(p => p[0], p => DateTimeOffset.Parse(p[1], CultureInfo.InvariantCulture), StringComparer.Ordinal);
        return [.. typeof(NewsCatalog).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(FragmentPrefix, StringComparison.Ordinal) && n.EndsWith(".md", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(n => n[FragmentPrefix.Length..^3])
            .Select(name => ChangelogFragment.Parse(name, ReadResource($"{FragmentPrefix}{name}.md")!, released.TryGetValue(name, out var at) ? at : null))];
    }

    private static string? ReadResource(string name)
    {
        using var stream = typeof(NewsCatalog).Assembly.GetManifestResourceStream(name);
        if (stream is null)
        {
            return null;
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

/// <summary>
/// What a browser has seen: a version and the keys of that version's entries it was shown
/// (entries can be added to a version later on the same day).
/// </summary>
public sealed record SeenMarker(string Version, IReadOnlySet<string> Keys)
{
    /// <summary>Cookie value: <c>2026.12.07~a1b2c3.d4e5f6</c>.</summary>
    public string Serialize() => $"{Version}~{string.Join('.', Keys.Order(StringComparer.Ordinal))}";

    /// <summary>Reads a cookie value; null when missing or not understood (treated as a first visit).</summary>
    public static SeenMarker? Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var parts = value.Split('~', 2);
        if (!ChangelogParser.TryParseVersion(parts[0], out _))
        {
            return null;
        }

        var keys = parts.Length > 1
            ? parts[1].Split('.', StringSplitOptions.RemoveEmptyEntries).Where(k => k.Length == 6 && k.All(char.IsAsciiHexDigitLower))
            : [];
        return new SeenMarker(parts[0], keys.ToHashSet(StringComparer.Ordinal));
    }
}
