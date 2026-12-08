namespace DAOlicious.Web.News;

/// <summary>
/// The layout shared by the changelog fragments (ADR 0023) and the knowledge articles
/// (ADR 0041): an optional front matter between two <c>---</c> lines (<c>key: value</c>),
/// then one section per language, each starting with <c>## &lt;code&gt;</c>. Lines before
/// the first section are ignored. Pure.
/// </summary>
public sealed record SectionedFile(IReadOnlyDictionary<string, string> Meta, IReadOnlyDictionary<string, IReadOnlyList<string>> Sections)
{
    /// <summary>Splits <paramref name="text"/> into front matter and the raw lines of each section.</summary>
    public static SectionedFile Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = text.Replace("\r", "", StringComparison.Ordinal).Split('\n');
        var meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var sections = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        List<string>? current = null;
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
            if (lines[i].StartsWith("## ", StringComparison.Ordinal))
            {
                current = [];
                sections[lines[i][3..].Trim()] = current;
            }
            else
            {
                current?.Add(lines[i]);
            }
        }

        return new SectionedFile(meta, sections);
    }
}
