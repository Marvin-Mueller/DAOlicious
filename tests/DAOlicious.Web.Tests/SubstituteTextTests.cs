using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Tests;

/// <summary>Wording of the substitute sheet (docs/features/substitutes.md): only facts the stored candidate carries.</summary>
public sealed class SubstituteTextTests
{
    private static readonly Texts De = Texts.For(UiLanguage.German);
    private static readonly PersonProfile Kim = new("kim", "Kim", new IntoleranceSettings(false, true, true));
    private static readonly PersonProfile Lena = new("lena", "Lena", new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Milk));

    private static SubstitutionDto Sub(string to = "Hafersahne", string context = "Any", string quality = "Acceptable",
        double? ratio = null, string[]? contains = null, bool legacy = false) =>
        new(to, context, quality, "",
            legacy ? null : new LoadDto("WellTolerated", false, "None", contains ?? [], []), Ratio: ratio);

    private static FlaggedIngredientDto Cream(params SubstitutionDto[] candidates) =>
        new("Sahne", "Supporting", "WellTolerated", [], false, "High", candidates[0],
            Contains: ["Milk"], Alternatives: candidates, CanonicalName: "sahne");

    [Theory]
    [InlineData(null, "gleiche Menge")]
    [InlineData(1.0, "gleiche Menge")]
    [InlineData(0.5, "halb so viel")]
    [InlineData(0.33, "ein Drittel so viel")]
    [InlineData(0.4, "0,4-mal so viel")]
    [InlineData(2.0, "doppelt so viel")]
    [InlineData(1.5, "1,5-mal so viel")]
    public void Amount_InWords(double? ratio, string expected) =>
        Assert.Equal(expected, De.Amount(Sub(ratio: ratio)));

    [Fact]
    public void Amount_InItsOwnUnit_NamesBothUnits() =>
        Assert.Equal("¾ TL statt 6 Blatt", De.Amount(Sub("Agar-Agar") with { Units = [new UnitSwapDto(["Blatt"], 6, 0.75, "TL")] }));

    [Fact]
    public void StepNote_ForAUnitChange_OrARatio()
    {
        Assert.Equal("(¾ TL statt 6 Blatt)", De.StepNote(new AdaptedSegment("Gelatine", "Agar-Agar", 0.125, new UnitSwapDto(["Blatt"], 6, 0.75, "TL"))));
        Assert.Equal("(Menge × 0,5)", De.StepNote(new AdaptedSegment("Mehl", "Speisestärke", 0.5)));
        Assert.Null(De.StepNote(new AdaptedSegment("Sahne", "Hafersahne")));
        Assert.Null(De.StepNote(new AdaptedSegment("Salz")));
    }

    [Theory]
    [InlineData("Any", "überall")]
    [InlineData("Baking", "nur zum Backen")]
    [InlineData("Unknown", null)]
    public void Use_AnywhereOrOnly(string context, string? expected) =>
        Assert.Equal(expected, De.Use(Sub(context: context)));

    [Theory]
    [InlineData("Equivalent", "gleichwertig")]
    [InlineData("Acceptable", "kaum anders")]
    [InlineData("Noticeable", "schmeckt anders")]
    [InlineData("Unknown", null)]
    public void Taste_InWords(string quality, string? expected) =>
        Assert.Equal(expected, De.Taste(Sub(quality: quality)));

    [Fact]
    public void Fit_ChosenSubstituteFitsEveryone_BringsNothing()
    {
        var oat = Sub();

        Assert.Equal("nichts, was euch stört", De.Fit(Cream(oat), oat, [Kim, Lena], chosen: true));
    }

    [Fact]
    public void Fit_LegacyChosenSubstitute_LeavesTheRowOut()
    {
        var legacy = Sub(legacy: true);

        Assert.Null(De.Fit(Cream(legacy), legacy, [Kim, Lena], chosen: true));
    }

    [Fact]
    public void Fit_OtherCandidate_SaysForWhomItFitsAndWhy()
    {
        var oat = Sub();
        var lactoseFree = Sub("Laktosefreie Sahne", contains: ["Milk"]);
        var flag = Cream(oat, lactoseFree);

        Assert.Equal("Passt für alle.", De.Fit(flag, oat, [Kim, Lena], chosen: false));
        Assert.Equal("Passt für Kim.", De.Fit(flag, oat, [Kim], chosen: false));
        Assert.Equal("Passt nicht für Lena. Enthält Milcheiweiß.", De.Fit(flag, lactoseFree, [Kim, Lena], chosen: false));
    }

    [Fact]
    public void SheetId_StableAndDifferentPerSubstitute()
    {
        var oat = Sub();
        var soy = Sub("Sojasahne");
        var flag = Cream(oat, soy);

        Assert.Equal(SubstituteText.SheetId("swap", flag, oat), SubstituteText.SheetId("swap", flag, oat));
        Assert.NotEqual(SubstituteText.SheetId("swap", flag, oat), SubstituteText.SheetId("swap", flag, soy));
        Assert.Matches("^swap-[0-9a-f]{8}$", SubstituteText.SheetId("swap", flag, oat));
    }
}
