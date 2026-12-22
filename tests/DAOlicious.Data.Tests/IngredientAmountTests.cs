using DAOlicious.Data;

namespace DAOlicious.Data.Tests;

/// <summary>Cutting the leading amount off an ingredient line for the amount column.</summary>
public sealed class IngredientAmountTests
{
    [Theory]
    [InlineData("300 g Rahm", null, "300 g", "Rahm")]
    [InlineData("1 ½ EL Öl", "el", "1 ½ EL", "Öl")]
    [InlineData("1 1/2 TL Salz", null, "1 1/2 TL", "Salz")]
    [InlineData("1 ⅕ kg Kalbsbrust", "kg", "1 ⅕ kg", "Kalbsbrust")]
    [InlineData("2 Schnitze Zitrone", null, "2 Schnitze", "Zitrone")]
    [InlineData("4 - 6 Zwiebeln", null, "4 - 6", "Zwiebeln")]
    [InlineData("4–6 Zwiebeln", null, "4–6", "Zwiebeln")]
    [InlineData("2 bis 3 Karotten", null, "2 bis 3", "Karotten")]
    [InlineData("2 große Zwiebeln", null, "2", "große Zwiebeln")]
    [InlineData("1 Dose (400 g) Tomaten", null, "1 Dose", "(400 g) Tomaten")]
    [InlineData("1 Schale einer Zitrone", null, "1", "Schale einer Zitrone")]
    [InlineData("1 Pack Blätterteig", "packung", "1 Pack", "Blätterteig")]
    [InlineData("1 Pack Choi", null, "1", "Pack Choi")]
    [InlineData("200g Mehl", null, "200g", "Mehl")]
    [InlineData("0,5 l Milch", null, "0,5 l", "Milch")]
    [InlineData("1 Prise Salz", null, "1 Prise", "Salz")]
    [InlineData("2 cups flour", null, "2 cups", "flour")]
    [InlineData("2 tazas de harina", null, "2 tazas", "de harina")]
    [InlineData("3 Bl. Gelatine", "bl", "3 Bl.", "Gelatine")]
    [InlineData("300  g Rahm", null, "300 g", "Rahm")]
    [InlineData("200\u00a0g Mehl", null, "200 g", "Mehl")]
    [InlineData("1 EL, gehackte Petersilie", null, "1 EL", "gehackte Petersilie")]
    [InlineData("2 TL; fein gerieben", null, "2 TL", "fein gerieben")]
    [InlineData("1 1/2EL Öl", null, "1 1/2EL", "Öl")]
    [InlineData("200g, gewürfelt", null, "200g", "gewürfelt")]
    [InlineData("1 ½–3 EL Öl", "el", "1 ½–3 EL", "Öl")]
    [InlineData("1 ½-2 TL Salz", "tl", "1 ½-2 TL", "Salz")]
    [InlineData("¼–½ TL Salz", "tl", "¼–½ TL", "Salz")]
    [InlineData("2 x 200 g Mehl", "g", "2 x 200 g", "Mehl")]
    [InlineData("2 Gläser Oliven", null, "2 Gläser", "Oliven")]
    [InlineData("3 Zweige Thymian", null, "3 Zweige", "Thymian")]
    [InlineData("2Rispen Tomaten", "Rispen", "2Rispen", "Tomaten")]
    public void Split_TakesNumberRangeAndUnit(string line, string? unit, string amount, string rest) =>
        Assert.Equal((amount, rest), IngredientAmount.Split(line, unit));

    [Theory]
    [InlineData("Salz und Pfeffer")]
    [InlineData("Saft von 1 Zitrone")]
    [InlineData("200 g")]
    [InlineData("")]
    [InlineData("1 ½ - 2 ½ EL Olivenöl")]
    public void Split_KeepsLineWhole_WithoutLeadingAmountOrWhenTooLong(string line) =>
        Assert.Equal((null, line), IngredientAmount.Split(line));

    [Fact]
    public void Split_AStoredUnitCountsEvenWhenUnlisted() =>
        Assert.Equal(("2 Rispen", "Tomaten"), IngredientAmount.Split("2 Rispen Tomaten", "Rispen"));

    [Fact]
    public void Split_FirstPartOfAnAdaptedLine_MayEndAfterTheAmount() =>
        Assert.Equal(("300 g", ""), IngredientAmount.Split("300 g ", restMayBeEmpty: true));

    [Fact]
    public void Split_FirstPartOfAnAdaptedLine_KeepsTheSpaceBeforeTheSubstitute() =>
        Assert.Equal(("1 Becher", "saure "), IngredientAmount.Split("1 Becher saure ", restMayBeEmpty: true));
}
