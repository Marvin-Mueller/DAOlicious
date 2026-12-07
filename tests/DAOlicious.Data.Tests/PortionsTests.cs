using DAOlicious.Data;

namespace DAOlicious.Data.Tests;

/// <summary>Scaling amounts to the people cooked for: factor, line text, kitchen rounding.</summary>
public sealed class PortionsTests
{
    [Theory]
    [InlineData(4, 2, 0.5)]
    [InlineData(2, 3, 1.5)]
    [InlineData(null, 3, 1.0)]
    [InlineData(0, 3, 1.0)]
    [InlineData(4, 0, 1.0)]
    public void Factor_IsPeopleOverPortions_OrOneWhenUnknown(int? servings, int people, double expected) =>
        Assert.Equal(expected, Portions.Factor(servings, people), 3);

    [Theory]
    [InlineData("200 g Rahm", 200.0, 1.5, "300 g Rahm")]
    [InlineData("1 ½ EL Öl", 1.5, 2.0, "3 EL Öl")]
    [InlineData("1 1/2 EL Öl", 1.5, 0.5, "¾ EL Öl")]
    [InlineData("4 Eier", 4.0, 0.75, "3 Eier")]
    [InlineData("3 Zwiebeln", 3.0, 0.5, "1 ½ Zwiebeln")]
    [InlineData("2-3 Zwiebeln", 2.0, 2.0, "4–6 Zwiebeln")]
    [InlineData("200g Mehl", 200.0, 0.5, "100g Mehl")]
    [InlineData("Mehl, 500 g", 500.0, 0.5, "Mehl, 250 g")]
    [InlineData("1 Dose (400 g) Tomaten", 1.0, 2.0, "2 Dose (400 g) Tomaten")]
    [InlineData("800 g Kartoffeln", 800.0, 1.0 / 3, "265 g Kartoffeln")]
    public void ScaleLine_ReplacesTheAmount_KeepsTheWording(string raw, double amount, double factor, string expected) =>
        Assert.Equal(expected, Portions.ScaleLine(raw, amount, factor));

    [Theory]
    [InlineData("Salz", null, 2.0)]
    [InlineData("1 Prise Muskat", null, 2.0)]
    [InlineData("200 g Rahm", 200.0, 1.0)]
    [InlineData("etwas Rahm", 200.0, 2.0)]
    public void ScaleLine_LeavesLinesWithoutAKnownAmount(string raw, double? amount, double factor) =>
        Assert.Equal(raw, Portions.ScaleLine(raw, amount, factor));

    [Theory]
    [InlineData(0.25, "¼")]
    [InlineData(0.1, "¼")]
    [InlineData(2.5, "2 ½")]
    [InlineData(3.0, "3")]
    [InlineData(12.4, "12")]
    [InlineData(333.3, "335")]
    [InlineData(1000.0, "1000")]
    public void FormatAmount_RoundsLikeAKitchen(double value, string expected) =>
        Assert.Equal(expected, Portions.FormatAmount(value));

    [Theory]
    [InlineData(0.5, "0.5")]
    [InlineData(1.0 / 3, "0.33")]
    [InlineData(333.3, "335")]
    public void FormatDecimal_KeepsDecimalsForTheList(double value, string expected) =>
        Assert.Equal(expected, Portions.FormatDecimal(value));
}
