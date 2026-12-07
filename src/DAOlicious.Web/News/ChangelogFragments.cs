using System.Globalization;
using System.Text;

namespace DAOlicious.Web.News;

/// <summary>
/// One changelog entry written as its own file in <c>changelog.d/</c> (ADR 0023): every PR
/// adds a new file instead of editing the shared changelogs, so parallel PRs never conflict
/// there. Format:
/// <code>
/// ---
/// kind: new          (new | improved | fixed | technical)
/// tour: heute-fuer   (optional)
/// spot: /woche plan-fill   (optional, page and data-tour target, instead of a tour)
/// ---
///
/// ## en
/// **Title**: Text, may span lines.
///
/// ## de
/// **Titel**: Text.
///
/// ## es
/// **Título**: Texto.
/// </code>
/// "technical" only needs <c>en</c>. <see cref="Released"/> is the merge time on master
/// (written by the deploy from git); unmerged fragments (PRs, local runs) count as today.
/// </summary>
public sealed record ChangelogFragment(string Name, string Kind, string? Tour, IReadOnlyDictionary<string, string> Text, DateTimeOffset? Released, string? Spot = null)
{
    /// <summary>Kinds and their group heading per changelog language (en = CHANGELOG.md).</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Groups =
        new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
        {
            ["en"] = new Dictionary<string, string>(StringComparer.Ordinal) { ["new"] = "New", ["improved"] = "Improved", ["fixed"] = "Fixed", ["technical"] = "Technical" },
            ["de"] = new Dictionary<string, string>(StringComparer.Ordinal) { ["new"] = "Neu", ["improved"] = "Verbessert", ["fixed"] = "Behoben" },
            ["es"] = new Dictionary<string, string>(StringComparer.Ordinal) { ["new"] = "Nuevo", ["improved"] = "Mejorado", ["fixed"] = "Corregido" },
        };

    private static readonly string[] KindOrder = ["new", "improved", "fixed", "technical"];

    /// <summary>Reads a fragment; throws <see cref="FormatException"/> with the file name when it is malformed.</summary>
    public static ChangelogFragment Parse(string name, string text, DateTimeOffset? released = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = text.Replace("\r", "", StringComparison.Ordinal).Split('\n');
        var meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var bodies = new Dictionary<string, StringBuilder>(StringComparer.OrdinalIgnoreCase);
        StringBuilder? current = null;
        var i = 0;
        if (lines.Length > 0 && lines[0].Trim() == "---")
        {
            for (i = 1; i < lines.Length && lines[i].Trim() != "---"; i++)
            {
                var colon = lines[i].IndexOf(':', StringComparison.Ordinal);
                if (colon > 0)
                {
                    meta[lines[i][..colon].Trim()] = lines[i][(colon + 1)..].Trim();
                }
            }

            i++;
        }

        for (; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                current = bodies[line[3..].Trim()] = new StringBuilder();
            }
            else if (current is not null && line.Trim().Length > 0)
            {
                _ = current.Append(current.Length > 0 ? " " : "").Append(line.Trim().TrimStart('-').Trim());
            }
        }

        var raw = meta.GetValueOrDefault("kind", "");
        var kind = KindOrder.FirstOrDefault(k => k.Equals(raw, StringComparison.OrdinalIgnoreCase)) ?? "";
        if (kind.Length == 0)
        {
            throw new FormatException($"changelog.d/{name}.md: kind must be new, improved, fixed or technical, not \"{raw}\"");
        }

        var needed = kind == "technical" ? ["en"] : Groups.Keys.ToArray();
        var missing = needed.Where(code => !bodies.TryGetValue(code, out var b) || b.Length == 0).ToList();
        if (missing.Count > 0)
        {
            throw new FormatException($"changelog.d/{name}.md: missing text for {string.Join(", ", missing)}");
        }

        var tour = meta.GetValueOrDefault("tour");
        var spot = meta.GetValueOrDefault("spot");
        return new ChangelogFragment(
            name,
            kind,
            string.IsNullOrWhiteSpace(tour) ? null : tour,
            bodies.Where(b => b.Value.Length > 0).ToDictionary(b => b.Key, b => b.Value.ToString(), StringComparer.OrdinalIgnoreCase),
            released,
            string.IsNullOrWhiteSpace(spot) ? null : spot);
    }

    /// <summary>
    /// Adds the fragments to a changelog (<paramref name="code"/>: en, de or es) under the
    /// version of their release day (created when missing), newest on top of their group,
    /// above the entries already in the file. Pure: same input, same output.
    /// </summary>
    public static string Merge(string? markdown, string code, IEnumerable<ChangelogFragment> fragments, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(fragments);
        if (!Groups.TryGetValue(code, out var groups))
        {
            return markdown ?? "";
        }

        var lines = (markdown ?? "").Replace("\r", "", StringComparison.Ordinal).Split('\n').ToList();
        var ordered = fragments
            .Where(f => groups.ContainsKey(f.Kind) && f.Text.ContainsKey(code))
            .OrderBy(f => f.Released ?? DateTimeOffset.MaxValue)
            .ThenBy(f => f.Name, StringComparer.Ordinal);
        foreach (var f in ordered)
        {
            var date = f.Released is { } r ? DateOnly.FromDateTime(r.UtcDateTime) : today;
            Insert(lines, date.ToString("yyyy.MM.dd", CultureInfo.InvariantCulture), f.Kind, groups, Item(f, code));
        }

        return string.Join('\n', lines);
    }

    private static List<string> Item(ChangelogFragment f, string code)
    {
        var marker = f switch
        {
            { Tour: { } tour } => $" <!-- tour:{tour} -->",
            { Spot: { } spot } => $" <!-- spot:{spot} -->",
            _ => "",
        };
        var text = f.Text[code] + (code != "es" ? marker : "");
        return ["- " + text];
    }

    private static void Insert(List<string> lines, string version, string kind, IReadOnlyDictionary<string, string> groups, List<string> item)
    {
        var start = lines.FindIndex(l => l.Trim() == "## " + version);
        if (start < 0)
        {
            // New version: before the first older version heading, or at the end.
            var before = lines.FindIndex(l => l.StartsWith("## ", StringComparison.Ordinal)
                && ChangelogParser.TryParseVersion(l[3..].Trim(), out _)
                && ChangelogParser.Compare(l[3..].Trim(), version) < 0);
            start = before < 0 ? lines.Count : before;
            lines.InsertRange(start, ["## " + version, ""]);
        }

        var end = lines.FindIndex(start + 1, l => l.StartsWith("## ", StringComparison.Ordinal));
        end = end < 0 ? lines.Count : end;
        var heading = "### " + groups[kind];
        var at = lines.FindIndex(start, end - start, l => l.Trim() == heading);
        if (at < 0)
        {
            // New group: before the first later group of this version, else at the version's end.
            var rank = Array.IndexOf(KindOrder, kind);
            var later = groups.Where(g => Array.IndexOf(KindOrder, g.Key) > rank).Select(g => "### " + g.Value).ToHashSet(StringComparer.Ordinal);
            at = lines.FindIndex(start, end - start, l => later.Contains(l.Trim()));
            if (at < 0)
            {
                at = end;
                while (at > start + 1 && lines[at - 1].Trim().Length == 0)
                {
                    at--;
                }

                lines.Insert(at++, "");
            }

            lines.InsertRange(at, [heading, ""]);
        }

        lines.InsertRange(at + 1, item);
    }
}
