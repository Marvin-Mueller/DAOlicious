namespace DAOlicious.Domain;

/// <summary>
/// Measured histamine content of a food group from a published study (ADR 0075): detail next to
/// the SIGHI rating under "Why?", never part of the verdict. Values in mg per kg of the food as
/// sold (mg per litre for drinks); 0 means not detected.
/// </summary>
/// <param name="Group">Food group the values were measured for ("raw-milk-cheese").</param>
/// <param name="Source">Short source key (docs/knowledge-base/sources.md, "CB20").</param>
/// <param name="Samples">Number of samples analysed.</param>
/// <param name="Median">Median as published; null when the source gives none.</param>
/// <param name="Mean">Mean as published.</param>
/// <param name="Max">Highest value measured.</param>
public sealed record MeasuredHistamine(string Group, string Source, int Samples, decimal? Median, decimal Mean, decimal Max)
{
    /// <summary>The value a typical portion is estimated with: the median where published, else the mean.</summary>
    public decimal Typical => Median ?? Mean;

    /// <summary>
    /// Milligrams of histamine in <paramref name="grams"/> of the food at <paramref name="mgPerKg"/>;
    /// null when the amount is unknown, so nothing is estimated from a guess.
    /// </summary>
    public static decimal? Milligrams(decimal mgPerKg, decimal? grams) =>
        grams is > 0 ? mgPerKg * grams.Value / 1000m : null;
}

/// <summary>Measured histamine contents from the knowledge base (implemented in DAOlicious.Knowledge, ingest only).</summary>
public interface IMeasuredHistamineLookup
{
    /// <summary>The measured values for the food behind a canonical name, or null when none are known.</summary>
    MeasuredHistamine? Lookup(string canonicalName);
}
