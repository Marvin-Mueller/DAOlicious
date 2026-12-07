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
}
