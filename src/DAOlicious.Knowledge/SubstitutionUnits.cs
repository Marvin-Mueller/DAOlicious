using System.Text.Json.Serialization;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// The optional "perUnit" of a substitution in the knowledge base: the substitute in its own
/// unit for originals measured in given units ("6 Blatt" Gelatine → "0.75 TL" Agar-Agar).
/// Fail-fast on nonsense, so a typo never turns a recipe line into a wrong amount at runtime.
/// </summary>
internal static class SubstitutionUnits
{
    /// <summary>One "perUnit" entry as written in the knowledge base.</summary>
    internal sealed record Raw(
        [property: JsonPropertyName("from")] List<string>? From,
        [property: JsonPropertyName("per")] double? Per,
        [property: JsonPropertyName("amount")] double? Amount,
        [property: JsonPropertyName("unit")] string? Unit);

    /// <summary>The validated entries; null when there are none.</summary>
    public static IReadOnlyList<UnitSwap>? Parse(IReadOnlyList<Raw>? raw, string? from, string? to)
    {
        if (raw is null || raw.Count == 0)
        {
            return null;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return [.. raw.Select(r =>
        {
            var units = r.From?.Select(u => u.Trim()).Where(u => u.Length > 0).ToList() ?? [];
            var unnamed = units.Count == 0 || units.Any(u => !seen.Add(u));
            return r switch
            {
                _ when unnamed => throw Invalid(from, to, "needs \"from\" units, each named once"),
                { Per: > 0 and var per, Amount: > 0 and var amount, Unit: { } unit } when !string.IsNullOrWhiteSpace(unit)
                    => new UnitSwap(units, per, amount, unit.Trim()),
                _ => throw Invalid(from, to, "needs a positive \"per\" and \"amount\" and a \"unit\""),
            };
        })];
    }

    private static InvalidOperationException Invalid(string? from, string? to, string what) =>
        new($"Substitution '{from}' → '{to}' has a perUnit entry that {what}.");
}
