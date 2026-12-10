using DAOlicious.Data;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Shopping;

/// <summary>Localized hints and share text for shopping list lines (the data layer stays language-free).</summary>
public static class ShoppingText
{
    /// <summary>
    /// The hint next to a line: "instead of milk, for Robin" or "no substitute known, for Marvin";
    /// empty when the line has no swap or warning.
    /// </summary>
    public static string ShoppingHint(this Texts t, ShoppingLine line)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(line);

        var hint = line switch
        {
            { Replaces.Count: > 0 } => t["Shopping.Replaces", string.Join(", ", line.Replaces)],
            { NoSubstituteKnown: true } => t["Shopping.NoSubstitute"],
            _ => null,
        };
        return (hint, line.ForPeople.Count) switch
        {
            (null, _) => "",
            (_, 0) => hint,
            _ => t["Shopping.ForWhom", hint, TextRef.List(line.ForPeople)],
        };
    }

    /// <summary>
    /// An aisle written down for a line (ADR 0079): a bare number reads "Gang 4", anything else
    /// ("Kühlregal hinten") as written.
    /// </summary>
    public static string AisleName(this Texts t, string aisle)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(aisle);

        return aisle.Length > 0 && aisle.All(char.IsAsciiDigit) ? t["Shopping.Aisle.Number", aisle] : aisle;
    }

    /// <summary>Heading of a store department on the list ("Obst &amp; Gemüse"); unknown keys read as "Other".</summary>
    public static string DepartmentName(this Texts t, string department)
    {
        ArgumentNullException.ThrowIfNull(t);

        return ShoppingDepartments.Normalize(department) switch
        {
            "produce" => t["Shopping.Dept.Produce"],
            "bakery" => t["Shopping.Dept.Bakery"],
            "meat-fish" => t["Shopping.Dept.MeatFish"],
            "dairy" => t["Shopping.Dept.Dairy"],
            "chilled" => t["Shopping.Dept.Chilled"],
            "frozen" => t["Shopping.Dept.Frozen"],
            "pantry" => t["Shopping.Dept.Pantry"],
            "spices" => t["Shopping.Dept.Spices"],
            "drinks" => t["Shopping.Dept.Drinks"],
            _ => t["Shopping.Dept.Other"],
        };
    }

    /// <summary>
    /// Plain text for sharing (open lines only), with the same hints as the page:
    /// "- Oat milk 200 ml (instead of milk, for Robin)".
    /// </summary>
    public static string ShoppingShareText(this Texts t, IEnumerable<ShoppingLine> lines)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(lines);

        var rows = lines
            .Where(l => !l.Done)
            .Select(l =>
            {
                var text = string.IsNullOrEmpty(l.Quantity) ? l.Name : $"{l.Name} {l.Quantity}";
                var hint = t.ShoppingHint(l);
                return hint.Length == 0 ? $"- {text}" : $"- {text} ({hint})";
            });
        return string.Join('\n', rows);
    }

    /// <summary>
    /// Share text by market (48b, docs/features/multi-market-trip.md point 6): with one section the
    /// plain list as before; with several, each market's name as a heading over its lines.
    /// <paramref name="name"/> gives a market's name (null for lines bought anywhere).
    /// </summary>
    public static string ShoppingShareText(this Texts t, IReadOnlyList<ShoppingSection> sections, Func<string?, string?> name)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(name);

        return sections.Count == 1
            ? t.ShoppingShareText(sections[0].Lines)
            : string.Join("\n\n", sections.Select(s => (name(s.MarketId) ?? t["Shopping.Where.Anywhere"]) + ":\n" + t.ShoppingShareText(s.Lines)));
    }
}
