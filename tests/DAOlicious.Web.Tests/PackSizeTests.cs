using DAOlicious.Web.Shopping;
using DAOlicious.Web.Shopping.Receipts;

namespace DAOlicious.Web.Tests;

/// <summary>Pack sizes read from receipt lines (wish 27c).</summary>
public sealed class PackSizeTests
{
    [Theory]
    [InlineData("M-Budget Vollmilch UHT 1l", 1, 1000, PackSize.Millilitres)]
    [InlineData("Hafer Drink 0,5 L", 1, 500, PackSize.Millilitres)]
    [InlineData("Rahm 2.5dl", 1, 250, PackSize.Millilitres)]
    [InlineData("Bio Rüebli 1kg", 1, 1000, PackSize.Grams)]
    [InlineData("Butter 250 g", 2, 500, PackSize.Grams)]
    [InlineData("Joghurt Nature 4x125g", 1, 500, PackSize.Grams)]
    [InlineData("Eier Freiland 6er", 1, 6, PackSize.Pieces)]
    [InlineData("Zitronen 3 Stk", 1, 3, PackSize.Pieces)]
    [InlineData("Eier 10 Stück", 1, 10, PackSize.Pieces)]
    [InlineData("Mineral 6 x 1.5l", 1, 9000, PackSize.Millilitres)]
    public void InName_ReadsTheSize_TimesThePacks(string name, int count, double amount, string unit) =>
        Assert.Equal(new PackSize((decimal)amount, unit), PackSize.InName(name, count));

    [Theory]
    [InlineData("Brot hell")]
    [InlineData("M-Budget2 Drink")]
    [InlineData("Cola Zero")]
    [InlineData("Ding 5000kg")]
    [InlineData("")]
    public void InName_WithoutASize_IsUnknown(string name) => Assert.Null(PackSize.InName(name));

    [Theory]
    [InlineData(200, "g", 200, PackSize.Grams)]
    [InlineData(2, "dl", 200, PackSize.Millilitres)]
    [InlineData(0.5, "l", 500, PackSize.Millilitres)]
    [InlineData(3, null, 3, PackSize.Pieces)]
    [InlineData(2, "stück", 2, PackSize.Pieces)]
    public void OfLine_ConvertsToBaseUnits(double amount, string? unit, double expected, string baseUnit) =>
        Assert.Equal(new PackSize((decimal)expected, baseUnit), PackSize.OfLine(amount, unit));

    [Theory]
    [InlineData(2.0, "el")]
    [InlineData(1.0, "bund")]
    [InlineData(null, "g")]
    public void OfLine_OtherUnits_DoNotConvert(double? amount, string? unit) => Assert.Null(PackSize.OfLine(amount, unit));

    [Fact]
    public void Invariant_RoundTrips_AndShareNeedsTheSameUnit()
    {
        var litre = new PackSize(1000m, PackSize.Millilitres);

        Assert.Equal(litre, PackSize.Parse(litre.Invariant()));
        Assert.Null(PackSize.Parse("viel"));
        Assert.Null(PackSize.Parse("0 ml"));
        Assert.Equal(0.25m, litre.Share(new PackSize(250m, PackSize.Millilitres)));
        Assert.Null(litre.Share(new PackSize(250m, PackSize.Grams)));
    }

    [Fact]
    public void Receipt_ReadsPacks_FromName_QuantityAndWeighedRows()
    {
        var reading = ReceiptText.Read("""
            MIGROS
            M-Budget Vollmilch UHT 1l   2   1.65   3.30 A
            Brot hell                        3.20 A
            Rüebli
            0.512 kg x 2.90                  1.48
            Butter 250g
            2 Stk x 3.10                     6.20
            TOTAL                           14.18
            """);

        Assert.Equal(
            [
                new PackSize(2000m, PackSize.Millilitres), null, new PackSize(512m, PackSize.Grams), new PackSize(500m, PackSize.Grams),
            ],
            reading.Lines.Select(l => l.Pack));
    }

    [Fact]
    public void SourceValue_CarriesThePack_AndOldValuesStillRead()
    {
        var line = new ReceiptLine("M-Budget Drink | UHT 1l", 1.4m, new PackSize(1000m, PackSize.Millilitres));

        Assert.Equal(line with { Amount = 1.40m }, ReceiptCheck.ParseSource(ReceiptCheck.SourceValue(line)));
        Assert.Equal(new ReceiptLine("Milch", 1.40m), ReceiptCheck.ParseSource("1.40|Milch"));
        Assert.Equal(new ReceiptLine("Drink | UHT", 1.40m), ReceiptCheck.ParseSource("1.40|Drink | UHT"));
    }

    [Fact]
    public void SourceValue_WithoutAPack_KeepsTheOldValue()
    {
        var line = new ReceiptLine("Ware … Spezial", 2.4m);

        Assert.Equal("2.40|Ware … Spezial", ReceiptCheck.SourceValue(line));
        Assert.Equal(line with { Amount = 2.40m }, ReceiptCheck.ParseSource(ReceiptCheck.SourceValue(line)));
        Assert.Equal("1.40|1000 ml|Milch 1l", ReceiptCheck.SourceValue(new ReceiptLine("Milch 1l", 1.4m, new PackSize(1000m, PackSize.Millilitres))));
    }
}
