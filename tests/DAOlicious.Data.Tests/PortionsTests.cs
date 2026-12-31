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
    [InlineData(2.5, 3)]
    [InlineData(2.0, 2)]
    [InlineData(2.0000001, 2)]
    [InlineData(0.5, 1)]
    [InlineData(0, 0)]
    public void ToBuy_RoundsPortionsUp(double portions, int expected) =>
        Assert.Equal(expected, Portions.ToBuy(portions));

    /// <summary>
    /// Amounts and units as the ingest parser stores them (lower-case units; "1 ½" = 1.5,
    /// "2 - 3" = 2); older rows stored only the whole number of "1 ½" (1.0).
    /// </summary>
    [Theory]
    [InlineData("200 g Rahm", 200.0, "g", 1.5, "300 g Rahm")]
    [InlineData("1 ½ EL Öl", 1.5, "el", 2.0, "3 EL Öl")]
    [InlineData("1 ½ EL Öl", 1.0, "el", 2.0, "3 EL Öl")]
    [InlineData("1 ½ EL Öl", 1.5, "el", 0.5, "¾ EL Öl")]
    [InlineData("1 1/2 TL Salz", 1.5, "tl", 0.5, "¾ TL Salz")]
    [InlineData("2 - 3 Zwiebeln", 2.0, null, 2.0, "4 - 6 Zwiebeln")]
    [InlineData("2-3 Zwiebeln", 2.0, null, 2.0, "4–6 Zwiebeln")]
    [InlineData("4 Eier", 4.0, null, 0.75, "3 Eier")]
    [InlineData("3 Eier", 3.0, null, 0.5, "2 Eier")]
    [InlineData("1 Zehe Knoblauch", 1.0, "zehe", 0.75, "1 Zehe Knoblauch")]
    [InlineData("200g Mehl", 200.0, "g", 0.5, "100g Mehl")]
    [InlineData("Mehl, 500 g", 500.0, "g", 0.5, "Mehl, 250 g")]
    [InlineData("1 Dose (400 g) Tomaten", 1.0, "dose", 2.0, "2 Dose (400 g) Tomaten")]
    [InlineData("800 g Kartoffeln", 800.0, "g", 1.0 / 3, "265 g Kartoffeln")]
    [InlineData("0,3 l Milch", 0.3, "l", 0.5, "150 ml Milch")]
    [InlineData("1,2 kg Mehl", 1.2, "kg", 0.5, "600 g Mehl")]
    [InlineData("1 ⅕ kg Kalbsbrust", 1.2, "kg", 0.5, "600 g Kalbsbrust")]
    [InlineData("1⅖ dl Milch", 1.4, "dl", 2.0, "2.8 dl Milch")]
    [InlineData("1½ EL Öl", 1.5, "el", 2.0, "3 EL Öl")]
    [InlineData("je 1 gelbe und rote Peperoni", 2.0, null, 2.0, "je 2 gelbe und rote Peperoni")]
    [InlineData("ca. je 1 EL Petersilie und Dill", 2.0, "el", 2.0, "ca. je 2 EL Petersilie und Dill")]
    [InlineData("2 Dosen Bohnen, je 400 g", 2.0, "dose", 2.0, "4 Dosen Bohnen, je 400 g")]
    [InlineData("2 Schnitze Zitrone", 2.0, "schnitz", 0.75, "2 Schnitze Zitrone")]
    public void ScaleLine_ReplacesTheAmount_KeepsTheWording(string raw, double amount, string? unit, double factor, string expected) =>
        Assert.Equal(expected, Portions.ScaleLine(raw, amount, unit, factor));

    /// <summary>
    /// Lines written in a larger unit than the stored amount ("1 kg" kept as 1000 g by the
    /// demo data and older rows) still scale, and keep the unit as written (#372).
    /// </summary>
    [Theory]
    [InlineData("1 kg Kartoffeln", 1000.0, "g", 0.25, "250 g Kartoffeln")]
    [InlineData("1 kg Kartoffeln", 1000.0, "g", 2.0, "2 kg Kartoffeln")]
    [InlineData("1,5 l Milch", 1500.0, "ml", 0.25, "380 ml Milch")]
    [InlineData("1,5 l Milch", 1500.0, "ml", 2.0, "3 l Milch")]
    [InlineData("0.5 kg Mehl", 500.0, "g", 0.25, "130 g Mehl")]
    [InlineData("0.5 kg Mehl", 500.0, "g", 2.0, "1 kg Mehl")]
    [InlineData("2 dl Rahm", 200.0, "ml", 0.25, "0.5 dl Rahm")]
    [InlineData("2 dl Rahm", 200.0, "ml", 2.0, "4 dl Rahm")]
    [InlineData("5 cl Weisswein", 50.0, "ml", 2.0, "10 cl Weisswein")]
    [InlineData("1kg Kartoffeln", 1000.0, "g", 0.5, "500g Kartoffeln")]
    [InlineData("1 ½ kg Kartoffeln", 1500.0, "g", 2.0, "3 kg Kartoffeln")]
    [InlineData("1-1,5 kg Kartoffeln", 1000.0, "g", 2.0, "2–3 kg Kartoffeln")]
    [InlineData("1 - 2 l Wasser", 1000.0, "ml", 0.5, "0.5 - 1 l Wasser")]
    [InlineData("Kartoffeln, 1 kg.", 1000.0, "g", 0.5, "Kartoffeln, 500 g.")]
    public void ScaleLine_ScalesLargerWrittenUnits_KeepsTheWrittenUnit(string raw, double amount, string unit, double factor, string expected) =>
        Assert.Equal(expected, Portions.ScaleLine(raw, amount, unit, factor));

    /// <summary>The dot of "1.000 g" groups thousands, as the ingest stores it; in front of kg and l it stays a decimal point.</summary>
    [Theory]
    [InlineData("1.000 g Mehl", 1000.0, "g", 2.0, "2000 g Mehl")]
    [InlineData("1.000 g Mehl", 1000.0, "g", 0.5, "500 g Mehl")]
    [InlineData("2.500 ml Milch", 2500.0, "ml", 2.0, "5000 ml Milch")]
    [InlineData("1.000g Mehl", 1000.0, "g", 0.5, "500g Mehl")]
    [InlineData("1.000 Gramm Mehl", 1000.0, "g", 0.5, "500 Gramm Mehl")]
    [InlineData("1.000-1.500 g Kartoffeln", 1000.0, "g", 2.0, "2000–3000 g Kartoffeln")]
    [InlineData("1.000 - 1.500 g Kartoffeln", 1000.0, "g", 2.0, "2000 - 3000 g Kartoffeln")]
    [InlineData("1.250 kg Mehl", 1.25, "kg", 2.0, "2.5 kg Mehl")]
    [InlineData("1.250 kg Mehl", 1250.0, "g", 2.0, "2.5 kg Mehl")]
    [InlineData("1.000 l Wasser", 1.0, "l", 2.0, "2 l Wasser")]
    public void ScaleLine_ReadsTheThousandsDot_OnlyBeforeGramsAndMillilitres(string raw, double amount, string unit, double factor, string expected) =>
        Assert.Equal(expected, Portions.ScaleLine(raw, amount, unit, factor));

    [Theory]
    [InlineData("1 Packung à 1000 g Kartoffeln", 1.0, "packung", 2.0, "2 Packung à 1000 g Kartoffeln")]
    [InlineData("1 kg Kartoffeln", 1.0, "kg", 0.5, "500 g Kartoffeln")]
    [InlineData("1 Zwiebel, 1 kg Kartoffeln", 1000.0, "g", 0.5, "1 Zwiebel, 500 g Kartoffeln")]
    public void ScaleLine_ConvertsOnlyLargerUnitsOfTheStoredOne(string raw, double amount, string unit, double factor, string expected) =>
        Assert.Equal(expected, Portions.ScaleLine(raw, amount, unit, factor));

    [Theory]
    [InlineData("Salz", null, 2.0)]
    [InlineData("1 Prise Muskat", null, 2.0)]
    [InlineData("200 g Rahm", 200.0, 1.0)]
    [InlineData("etwas Rahm", 200.0, 2.0)]
    public void ScaleLine_LeavesLinesWithoutAKnownAmount(string raw, double? amount, double factor) =>
        Assert.Equal(raw, Portions.ScaleLine(raw, amount, null, factor));

    [Theory]
    [InlineData(0.25, "el", "¼")]
    [InlineData(0.1, "tl", "¼")]
    [InlineData(2.5, "el", "2 ½")]
    [InlineData(1.5, null, "2")]
    [InlineData(0.75, "zehe", "1")]
    [InlineData(1.5, "schale", "2")]
    [InlineData(12.4, "g", "12")]
    [InlineData(333.3, "g", "335")]
    [InlineData(0.15, "l", "0.15")]
    [InlineData(1.25, "kg", "1.25")]
    [InlineData(37.0, "g", "35")]
    [InlineData(2.3, "g", "2.5")]
    [InlineData(0.25, "Prise", "1")]
    public void FormatAmount_RoundsTheWayItIsBought(double value, string? unit, string expected) =>
        Assert.Equal(expected, Portions.FormatAmount(value, unit));

    [Theory]
    [InlineData(0.75, "EL", "¾")]
    [InlineData(0.3, "EL", "0.3")]
    [InlineData(0.5, "Prise", "1")]
    [InlineData(0.5, "Prise.", "1")]
    [InlineData(37.0, "g", "37")]
    [InlineData(1.5, null, "1.5")]
    public void SumText_WritesQuartersAsFractions_AndRoundsNothingElse(double value, string? unit, string expected) =>
        Assert.Equal(expected, Portions.SumText(value, unit));

    [Fact]
    public void Scale_LeavesUnscaledAmountsExact() =>
        Assert.Equal(102.0, Portions.Scale(102.0, "g", 1.0));
}
