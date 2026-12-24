namespace DAOlicious.Domain;

/// <summary>
/// Month masks for "in season" (ADR 0039): bit 0 = January … bit 11 = December.
/// Pure helpers; the masks are computed at ingest and only tested at runtime.
/// </summary>
public static class SeasonMask
{
    /// <summary>Every month set.</summary>
    public const int AllYear = (1 << 12) - 1;

    /// <summary>Mask of the given months (1 to 12); fail-fast on anything else.</summary>
    public static int Of(IEnumerable<int> months)
    {
        ArgumentNullException.ThrowIfNull(months);
        var mask = 0;
        foreach (var month in months)
        {
            mask |= Bit(month);
        }

        return mask;
    }

    /// <summary>Whether the mask has the month (1 to 12).</summary>
    public static bool Has(int mask, int month) => (mask & Bit(month)) != 0;

    /// <summary>The months of a mask, January first.</summary>
    public static IReadOnlyList<int> Months(int mask) =>
        [.. Enumerable.Range(1, 12).Where(m => Has(mask, m))];

    /// <summary>
    /// The recipe's mask: the months in which <b>all</b> seasonal defining lines are fresh.
    /// Seasonal lines that are not defining neither make nor break it; no seasonal defining
    /// line = null (neutral, no mark). What the title names only as a side ("salmon with
    /// asparagus") is not defining and does not count, on purpose.
    /// 0 = the defining lines are never fresh together.
    /// </summary>
    public static int? ForRecipe(IEnumerable<(StructuralRole Role, int? Mask)> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        int? recipe = null;
        foreach (var (role, mask) in lines)
        {
            if (role == StructuralRole.Defining && mask is { } m)
            {
                recipe = (recipe ?? AllYear) & m;
            }
        }

        return recipe;
    }

    private static int Bit(int month) => month is >= 1 and <= 12
        ? 1 << (month - 1)
        : throw new ArgumentOutOfRangeException(nameof(month), month, "Month must be 1 to 12.");
}
