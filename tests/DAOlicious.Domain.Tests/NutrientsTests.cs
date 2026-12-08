using DAOlicious.Domain;

namespace DAOlicious.Domain.Tests;

/// <summary>The eight-value nutrient set (ADR 0031).</summary>
public sealed class NutrientsTests
{
    private static readonly Nutrients Potato = new(70, 0.1m, 0, 15.6m, 0.8m, 2.1m, 2.0m, 0);

    [Fact]
    public void ForGrams_ScalesPer100G() =>
        Assert.Equal(new Nutrients(140, 0.2m, 0, 31.2m, 1.6m, 4.2m, 4.0m, 0), Potato.ForGrams(200));

    [Fact]
    public void Add_SumsEveryValue() =>
        Assert.Equal(Potato.Scale(2), Potato + Potato);

    [Fact]
    public void ToArray_IsInContractOrder_AndRounded()
    {
        var values = new Nutrients(10.04m, 1.05m, 0, 0, 0, 0, 0, 0.349m).ToArray();
        Assert.Equal([10.0m, 1.1m, 0, 0, 0, 0, 0, 0.3m], values);
    }

    [Fact]
    public void FromArray_RoundTrips() => Assert.Equal(Potato, Nutrients.FromArray(Potato.ToArray()));

    [Fact]
    public void FromArray_RejectsAWrongLength() =>
        Assert.Throws<ArgumentException>(() => Nutrients.FromArray([1, 2]));

    [Fact]
    public void Zero_IsTheNeutralElement() => Assert.Equal(Potato, Potato + Nutrients.Zero);
}
