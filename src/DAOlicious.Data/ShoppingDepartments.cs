namespace DAOlicious.Data;

/// <summary>
/// Store departments of the shopping list (ADR 0023). The ingest sets one per ingredient line
/// and substitute (<c>ingest/daolicious_ingest/departments.json</c>); the runtime only reads the
/// stored key and sorts by the default walking order below, without matching names itself.
/// </summary>
public static class ShoppingDepartments
{
    /// <summary>Key for own entries, unknown ingredients and entries added before departments existed.</summary>
    public const string Other = "other";

    /// <summary>All keys in the default walking order; same list as <c>order</c> in departments.json.</summary>
    public static IReadOnlyList<string> Order { get; } =
        ["produce", "bakery", "meat-fish", "dairy", "chilled", "frozen", "pantry", "spices", "drinks", Other];

    /// <summary>A known key as it is, anything else (null, empty, unknown) as <see cref="Other"/>.</summary>
    public static string Normalize(string? key) =>
        key is not null && Order.Contains(key, StringComparer.Ordinal) ? key : Other;

    /// <summary>Position in the walking order (unknown keys sort with <see cref="Other"/>).</summary>
    public static int Rank(string? key)
    {
        var normalized = Normalize(key);
        for (var i = 0; i < Order.Count; i++)
        {
            if (string.Equals(Order[i], normalized, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return Order.Count - 1;
    }
}
