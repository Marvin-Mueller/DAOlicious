namespace DAOlicious.Domain;

/// <summary>
/// The eight declared nutrients (EU 1169/2011 plus fibre, ADR 0031): energy in kcal, the rest
/// in grams. Used for values per 100 g of a food and for the amount of one recipe line. Pure.
/// </summary>
public sealed record Nutrients(
    decimal EnergyKcal,
    decimal Fat,
    decimal Saturates,
    decimal Carbohydrate,
    decimal Sugars,
    decimal Fibre,
    decimal Protein,
    decimal Salt)
{
    /// <summary>Number of values in <see cref="ToArray"/> (the stored vector).</summary>
    public const int Count = 8;

    /// <summary>All zero (a line counted as 0 g).</summary>
    public static readonly Nutrients Zero = new(0, 0, 0, 0, 0, 0, 0, 0);

    /// <summary>Every value times <paramref name="factor"/>.</summary>
    public Nutrients Scale(decimal factor) => new(
        EnergyKcal * factor, Fat * factor, Saturates * factor, Carbohydrate * factor,
        Sugars * factor, Fibre * factor, Protein * factor, Salt * factor);

    /// <summary>Values for <paramref name="grams"/> of a food whose values are per 100 g.</summary>
    public Nutrients ForGrams(decimal grams) => Scale(grams / 100m);

    /// <summary>Sum of two value sets.</summary>
    public static Nutrients operator +(Nutrients left, Nutrients right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new(
            left.EnergyKcal + right.EnergyKcal, left.Fat + right.Fat, left.Saturates + right.Saturates,
            left.Carbohydrate + right.Carbohydrate, left.Sugars + right.Sugars, left.Fibre + right.Fibre,
            left.Protein + right.Protein, left.Salt + right.Salt);
    }

    /// <summary>Named alternative to <c>+</c> (CA2225).</summary>
    public static Nutrients Add(Nutrients left, Nutrients right) => left + right;

    /// <summary>The stored vector, in contract order, rounded to one decimal.</summary>
    public IReadOnlyList<decimal> ToArray() =>
        [.. new[] { EnergyKcal, Fat, Saturates, Carbohydrate, Sugars, Fibre, Protein, Salt }
            .Select(v => Math.Round(v, 1, MidpointRounding.AwayFromZero))];

    /// <summary>Reads a stored vector (contract order); throws on a wrong length.</summary>
    public static Nutrients FromArray(IReadOnlyList<decimal> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return values.Count != Count
            ? throw new ArgumentException($"Expected {Count} nutrient values, got {values.Count}.", nameof(values))
            : new(values[0], values[1], values[2], values[3], values[4], values[5], values[6], values[7]);
    }
}
