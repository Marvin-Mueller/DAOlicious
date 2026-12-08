namespace DAOlicious.Data.Tests;

/// <summary>Scan into the pantry (wish 20c): a scanned product goes in under its name and package size.</summary>
public sealed class PantryScanTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);
    private static readonly DateOnly Thursday = new(2026, 12, 10);

    [Fact]
    public void PutAwayProduct_AddsARow_WithThePackageSize()
    {
        var pantry = Pantry.PutAwayProduct([], "  Haferdrink   Barista ", "1 l", "dairy", Monday);

        var item = Assert.Single(pantry);
        Assert.Equal("Haferdrink Barista", item.Name);
        Assert.Equal(ShoppingList.KeyOf("Haferdrink Barista"), item.Key);
        Assert.Equal([new PantryAmount(1, "l")], item.Amounts);
        Assert.Equal("dairy", item.Department);
        Assert.Equal(Monday, item.Added);
        Assert.Null(item.Opened);
        Assert.Equal(Pantry.FromScan, item.Source);
    }

    [Fact]
    public void PutAwayProduct_Again_AddsTheAmount_KeepsTheOpenedDateAndSource()
    {
        var first = Pantry.PutAwayProduct([], "Reis", "500 g", "pantry", Monday);
        var opened = Pantry.Update(first, first[0].Key, new PantryAmount(200, "g"), Monday);

        var item = Assert.Single(Pantry.PutAwayProduct(opened, "reis", "500 G", "pantry", Thursday));

        Assert.Equal([new PantryAmount(700, "g")], item.Amounts);
        Assert.Equal(Thursday, item.Added);
        Assert.Equal(Monday, item.Opened);
        Assert.Equal("Reis", item.Name);
    }

    [Fact]
    public void PutAwayProduct_WithoutAName_ChangesNothing()
    {
        IReadOnlyList<PantryItem> pantry = [];

        Assert.Same(pantry, Pantry.PutAwayProduct(pantry, "   ", "1 l", "dairy", Monday));
    }

    [Theory]
    [InlineData("500 g", 500, "g")]
    [InlineData("1,5 l", 1.5, "l")]
    [InlineData("0.75L", 0.75, "L")]
    [InlineData("6 Stück", 6, "Stück")]
    [InlineData("4", 4, null)]
    public void ParseQuantity_ReadsSimplePackageSizes(string text, double amount, string? unit) =>
        Assert.Equal(new PantryAmount(amount, unit), Pantry.ParseQuantity(text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("6 x 0.5 l")]
    [InlineData("200-250 g")]
    [InlineData("0 g")]
    [InlineData("ca. 300 g")]
    [InlineData("9999999 g")]
    public void ParseQuantity_LeavesEverythingElseUnknown(string? text) =>
        Assert.Null(Pantry.ParseQuantity(text));
}
