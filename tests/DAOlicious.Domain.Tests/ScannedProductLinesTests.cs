using DAOlicious.Domain;

namespace DAOlicious.Domain.Tests;

/// <summary>Which open list lines a scanned product probably is (wish 13e).</summary>
public sealed class ScannedProductLinesTests
{
    private const string Barcode = "4006381333931";

    private static ScanListLine Line(string name, string? barcode = null) => new(name.ToUpperInvariant(), name, barcode);

    [Fact]
    public void LineWords_InTheProductName_Match_EvenInsideCompounds()
    {
        var lines = new[] { Line("Milch"), Line("Rahm"), Line("Brot") };

        var suggested = ScannedProductLines.Suggest("Valflora Vollmilch UHT 3,5 %", Barcode, lines);

        Assert.Equal(["Milch"], suggested.Select(l => l.Name));
    }

    [Fact]
    public void EveryWordOfTheLine_MustAppear()
    {
        var lines = new[] { Line("Laktosefreie Milch"), Line("Milch") };

        var suggested = ScannedProductLines.Suggest("Coop Milch UHT", Barcode, lines);

        Assert.Equal(["Milch"], suggested.Select(l => l.Name));
    }

    [Fact]
    public void TheKeptBarcode_ComesFirst_ThenLongerNames()
    {
        var lines = new[] { Line("Milch"), Line("Hafermilch"), Line("Haferdrink", Barcode) };

        var suggested = ScannedProductLines.Suggest("Bio Hafermilch", Barcode, lines);

        Assert.Equal(["Haferdrink", "Hafermilch", "Milch"], suggested.Select(l => l.Name));
    }

    [Fact]
    public void SharpS_AndCase_DoNotMatter_ShortWordsAreIgnored()
    {
        var suggested = ScannedProductLines.Suggest("WEISSMEHL Typ 405", Barcode, [Line("Weißmehl"), Line("à 1")]);

        Assert.Equal(["Weißmehl"], suggested.Select(l => l.Name));
    }

    [Fact]
    public void NoNameOrNoMatch_SuggestsNothing_AndAtMostThree()
    {
        Assert.Empty(ScannedProductLines.Suggest(null, null, [Line("Milch")]));
        Assert.Empty(ScannedProductLines.Suggest("Zucker", Barcode, [Line("Milch")]));
        Assert.Equal(ScannedProductLines.MaxSuggestions,
            ScannedProductLines.Suggest("Milch Rahm Butter Quark", Barcode, [Line("Milch"), Line("Rahm"), Line("Butter"), Line("Quark")]).Count);
    }

    [Theory]
    [InlineData("Weissbrot hell", "Eis")]
    [InlineData("Preiselbeeren Konfitüre", "Reis")]
    public void AWordInsideAnother_IsNoMatch_OnlyStartOrEndOfACompound(string product, string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        Assert.Empty(ScannedProductLines.Suggest(product, Barcode, [Line(line)]));
        _ = Assert.Single(ScannedProductLines.Suggest("Kartoffelstock Pulver", Barcode, [Line("Kartoffel")]));
    }
}
