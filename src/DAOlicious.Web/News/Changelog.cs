using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DAOlicious.Web.News;

/// <summary>Kind of change as grouped in the changelogs. "Technical" changes are never shown in the app.</summary>
public enum ChangeKind
{
    /// <summary>"New" ("Neu"): a new feature.</summary>
    New = 0,

    /// <summary>"Improved" ("Verbessert"): an existing feature got better.</summary>
    Improved = 1,

    /// <summary>"Fixed" ("Behoben"): a bug fix.</summary>
    Fixed = 2,
}

/// <summary>
/// One user-facing changelog line. <see cref="Key"/> is the same in every language (it is
/// taken from the German line at the same position in Locales/changelog/de.md), so "seen"
/// works across languages.
/// </summary>
public sealed record ChangeEntry(string Key, ChangeKind Kind, string? Title, string Text, string? Tour, ChangeSpot? Spot = null);

/// <summary>
/// Where a change lives in the app, from <c>&lt;!-- spot:/path target --&gt;</c>: the page and
/// optionally the <c>data-tour</c> element. "What's new" turns it into a one-step tour with
/// the entry's own title and text. A path ending in <c>/*</c> means "any page below", e.g.
/// <c>/recipe/*</c> for the first recipe on the list.
/// </summary>
public sealed record ChangeSpot(string Path, string? Target);

/// <summary>One released version (<c>YYYY.MM.DD</c> or <c>YYYY.MM.DD.n</c>) with its user-facing entries.</summary>
public sealed record ChangeVersion(string Version, DateOnly Date, IReadOnlyList<ChangeEntry> Entries)
{
    /// <summary>Entries of one kind, in file order.</summary>
    public IEnumerable<ChangeEntry> Of(ChangeKind kind) => Entries.Where(e => e.Kind == kind);
}

/// <summary>
/// Reads the "News" markdown format of the changelogs (CHANGELOG.md in English,
/// Locales/changelog/de.md and es.md): <c>## 2026.12.07</c>, then
/// <c>### New|Improved|Fixed|Technical</c> (or the German/Spanish group names), then
/// <c>- **Title**: Text &lt;!-- tour:id --&gt;</c> (or <c>&lt;!-- spot:/path target --&gt;</c>) with
/// indented continuation lines.
/// Everything outside a version heading (intro, rules) is ignored, and so is "Technical".
/// Pure and deterministic: parsed once at startup.
/// </summary>
public static partial class ChangelogParser
{
    /// <summary>Parses a changelog; newest version first, as in the file.</summary>
    public static IReadOnlyList<ChangeVersion> Parse(string? markdown)
    {
        var versions = new List<ChangeVersion>();
        string? version = null;
        DateOnly date = default;
        ChangeKind? kind = null;
        var entries = new List<ChangeEntry>();
        StringBuilder? item = null;

        void FlushItem()
        {
            if (item is not null && kind is { } k)
            {
                entries.Add(ToEntry(k, item.ToString()));
            }

            item = null;
        }

        void FlushVersion()
        {
            FlushItem();
            if (version is not null && entries.Count > 0)
            {
                versions.Add(new ChangeVersion(version, date, [.. entries]));
            }

            entries.Clear();
            version = null;
            kind = null;
        }

        foreach (var raw in (markdown ?? "").Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                FlushVersion();
                var head = line[3..].Trim();
                if (TryParseVersion(head, out date))
                {
                    version = head;
                }
            }
            else if (line.StartsWith("### ", StringComparison.Ordinal))
            {
                FlushItem();
                kind = version is null ? null : KindOf(line[4..].Trim());
            }
            else if (line.StartsWith("- ", StringComparison.Ordinal))
            {
                FlushItem();
                if (version is not null && kind is not null)
                {
                    item = new StringBuilder(line[2..].Trim());
                }
            }
            else if (item is not null && line.Length > 0 && char.IsWhiteSpace(line[0]))
            {
                _ = item.Append(' ').Append(line.Trim());
            }
            else
            {
                FlushItem();
            }
        }

        FlushVersion();
        return versions;
    }

    /// <summary>True for <c>YYYY.MM.DD</c> and <c>YYYY.MM.DD.n</c>; the date is the release day.</summary>
    public static bool TryParseVersion(string? text, out DateOnly date)
    {
        date = default;
        var m = VersionRegex().Match(text ?? "");
        return m.Success && DateOnly.TryParseExact(m.Groups["date"].Value, "yyyy.MM.dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    /// <summary>Orders versions: negative when <paramref name="a"/> is older than <paramref name="b"/>.</summary>
    public static int Compare(string a, string b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);

        static int[] Parts(string v)
        {
            return [.. v.Split('.').Select(p => int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0)];
        }

        var (x, y) = (Parts(a), Parts(b));
        for (var i = 0; i < Math.Max(x.Length, y.Length); i++)
        {
            var c = (i < x.Length ? x[i] : 0).CompareTo(i < y.Length ? y[i] : 0);
            if (c != 0)
            {
                return c;
            }
        }

        return 0;
    }

    /// <summary>
    /// Stable short id of a German entry (title, or text when it has none). Always computed
    /// from Locales/changelog/de.md, so existing "seen" cookies stay valid.
    /// </summary>
    public static string KeyOf(ChangeEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(entry.Title ?? entry.Text));
        return Convert.ToHexStringLower(hash)[..6];
    }

    private static ChangeEntry ToEntry(ChangeKind kind, string text)
    {
        string? tour = null;
        var marker = TourRegex().Match(text);
        if (marker.Success)
        {
            tour = marker.Groups["id"].Value;
            text = TourRegex().Replace(text, "");
        }

        ChangeSpot? spot = null;
        var place = SpotRegex().Match(text);
        if (place.Success)
        {
            spot = new ChangeSpot(place.Groups["path"].Value, place.Groups["target"].Success ? place.Groups["target"].Value : null);
            text = SpotRegex().Replace(text, "");
        }

        text = text.Replace("`", "", StringComparison.Ordinal).Trim();
        string? title = null;
        var titled = TitleRegex().Match(text);
        if (titled.Success)
        {
            title = titled.Groups["title"].Value.Trim();
            text = titled.Groups["rest"].Value.Trim();
        }

        text = text.Replace("**", "", StringComparison.Ordinal);
        return new ChangeEntry("", kind, title, text, tour, spot);
    }

    /// <summary>Group of a heading, in German (source), English and Spanish.</summary>
    private static ChangeKind? KindOf(string heading) => heading.ToUpperInvariant() switch
    {
        "NEU" or "NEW" or "NUEVO" => ChangeKind.New,
        "VERBESSERT" or "IMPROVED" or "MEJORADO" => ChangeKind.Improved,
        "BEHOBEN" or "FIXED" or "CORREGIDO" => ChangeKind.Fixed,
        _ => null, // "Technical", "Technik" and anything else stays out of the app
    };

    [GeneratedRegex(@"^(?<date>\d{4}\.\d{2}\.\d{2})(\.\d+)?$")]
    private static partial Regex VersionRegex();

    [GeneratedRegex(@"\s*<!--\s*tour:\s*(?<id>[a-z0-9-]+)\s*-->\s*")]
    private static partial Regex TourRegex();

    [GeneratedRegex(@"\s*<!--\s*spot:\s*(?<path>/[A-Za-z0-9/*_-]*)(?:\s+(?<target>[a-z0-9-]+))?\s*-->\s*")]
    private static partial Regex SpotRegex();

    [GeneratedRegex(@"^\*\*(?<title>[^*]+)\*\*[:.]?\s*(?<rest>.*)$", RegexOptions.Singleline)]
    private static partial Regex TitleRegex();
}
