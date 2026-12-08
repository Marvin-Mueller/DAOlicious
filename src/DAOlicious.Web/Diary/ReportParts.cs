using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Diary;

/// <summary>
/// The parts of the doctor report the person chose (docs/features/doctor-report.md): settings, overview with hints,
/// nutrition, entries and, inside the entries, the free-text notes. Carried in the query value
/// <c>teile</c> like the period, never stored. A missing value means <see cref="Default"/>;
/// unknown words are ignored; notes without entries are dropped.
/// </summary>
/// <param name="Settings">Intolerances, phase, tests, FODMAP groups, tolerated foods.</param>
/// <param name="Overview">Counts, complaint kinds and the counted hints.</param>
/// <param name="Nutrition">Nutrition per day and week (wish 12f).</param>
/// <param name="Entries">The table of all entries.</param>
/// <param name="Notes">The note of each entry (only with <paramref name="Entries"/>).</param>
public sealed record ReportParts(bool Settings, bool Overview, bool Nutrition, bool Entries, bool Notes)
{
    /// <summary>The query name.</summary>
    public const string QueryName = "teile";

    /// <summary>Settings, overview and entries; nutrition and notes stay out.</summary>
    public static readonly ReportParts Default = new(true, true, false, true, false);

    /// <summary>The query words, in report order.</summary>
    public static readonly IReadOnlyList<string> Words = ["einstellungen", "uebersicht", "naehrwerte", "eintraege", "notizen"];

    /// <summary>
    /// The parts of the query values (comma lists, possibly repeated as a form sends checked
    /// boxes). No value at all means <see cref="Default"/>; a value that names nothing known
    /// (the form's empty marker) means every part off.
    /// </summary>
    public static ReportParts Parse(IEnumerable<string?>? values)
    {
        var given = values?.ToList();
        if (given is null || given.Count == 0)
        {
            return Default;
        }

        var words = given
            .SelectMany(v => (v ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var entries = words.Contains("eintraege");
        return new(words.Contains("einstellungen"), words.Contains("uebersicht"), words.Contains("naehrwerte"),
            entries, entries && words.Contains("notizen"));
    }

    /// <summary>The query value of these parts (comma list, empty when every part is off).</summary>
    public string ToQuery() => string.Join(',', Words.Where(Has));

    /// <summary>The text naming the part of a query word.</summary>
    public static TextRef Label(string word) => word switch
    {
        "einstellungen" => new TextRef("Diary.Report.Parts.einstellungen"),
        "uebersicht" => new TextRef("Diary.Report.Parts.uebersicht"),
        "naehrwerte" => new TextRef("Diary.Report.Parts.naehrwerte"),
        "eintraege" => new TextRef("Diary.Report.Parts.eintraege"),
        "notizen" => new TextRef("Diary.Report.Parts.notizen"),
        _ => throw new ArgumentOutOfRangeException(nameof(word), word, "Unknown report part."),
    };

    /// <summary>Whether the part named by a query word is in.</summary>
    public bool Has(string word) => word switch
    {
        "einstellungen" => Settings,
        "uebersicht" => Overview,
        "naehrwerte" => Nutrition,
        "eintraege" => Entries,
        "notizen" => Notes,
        _ => false,
    };
}
