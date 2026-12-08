namespace DAOlicious.Knowledge;

/// <summary>
/// The optional "ratio" of a substitution in the knowledge base: how much of the substitute
/// per amount of the original ("Speisestärke: halbe Menge" → 0.5). Fail-fast on nonsense, so a
/// typo never scales a recipe line at runtime.
/// </summary>
internal static class SubstitutionRatio
{
    /// <summary>Largest sensible ratio; anything above is a data error.</summary>
    private const double Max = 10;

    /// <summary>null and 1 mean "same amount" (stored as null); otherwise the validated ratio.</summary>
    public static double? Parse(double? ratio, string? from, string? to) => ratio switch
    {
        null => null,
        > 0 and <= Max when Math.Abs(ratio.Value - 1) < 1e-9 => null,
        > 0 and <= Max => ratio,
        _ => throw new InvalidOperationException(
            $"Substitution '{from}' → '{to}' has ratio {ratio}; allowed is more than 0 and at most {Max}."),
    };
}
