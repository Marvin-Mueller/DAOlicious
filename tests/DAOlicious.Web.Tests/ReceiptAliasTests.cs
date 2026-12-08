using DAOlicious.Web.Shopping.Receipts;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>Receipt lines to list items (wish 11b): alias memory, abbreviations, the picked lines of the check step.</summary>
public sealed class ReceiptAliasTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-aliases-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void AliasKey_IgnoresSizesPricesCaseAndUmlautSpelling()
    {
        Assert.Equal(ReceiptMatch.AliasKey("M-Budget Drink UHT 1l"), ReceiptMatch.AliasKey("M-BUDGET DRINK UHT 0.5L"));
        Assert.Equal(ReceiptMatch.AliasKey("Rüebli Bio"), ReceiptMatch.AliasKey("RUEBLI BIO 1kg"));
        Assert.Equal("", ReceiptMatch.AliasKey("1.5l 2x"));
    }

    [Fact]
    public void Match_TaughtLineGoesToItsItem_EvenWhereNoWordFits()
    {
        ReceiptLine[] lines = [new("M-Budget Drink UHT 1l", 1.40m), new("Brot hell 500g", 2.20m)];
        var aliases = new Dictionary<string, string> { [ReceiptMatch.AliasKey("M-Budget Drink UHT")] = "Milch" };

        var (byItem, unmatched) = ReceiptMatch.Match(["milch", "Brot"], lines, aliases);

        Assert.Equal(lines[0], byItem["milch"]);
        Assert.Equal(lines[1], byItem["Brot"]);
        Assert.Empty(unmatched);
    }

    [Fact]
    public void Match_TaughtItemNotOnTheList_LeavesTheLineForTheHeuristic()
    {
        ReceiptLine[] lines = [new("Vollmilch UHT 1l", 1.65m)];
        var aliases = new Dictionary<string, string> { [ReceiptMatch.AliasKey("Vollmilch UHT")] = "Hafermilch" };

        var (byItem, _) = ReceiptMatch.Match(["Milch"], lines, aliases);

        Assert.Equal(lines[0], byItem["Milch"]);
    }

    [Theory]
    [InlineData("Laktosefreie Milch", "LF Vollm. UHT 1l")]
    [InlineData("Laktosefreier Joghurt", "Jogh. laktosefr. Nature")]
    [InlineData("Zwiebeln", "Zwiebel gelb 1kg")]
    [InlineData("Karotten", "Karotte Bio")]
    public void Match_SpellsOutAbbreviations_AndIgnoresEndings(string item, string line)
    {
        var (byItem, _) = ReceiptMatch.Match([item], [new ReceiptLine(line, 1m)]);

        Assert.True(byItem.ContainsKey(item), $"{item} should match {line}");
    }

    [Fact]
    public void Match_ShortWordsKeepTheirEnding()
    {
        // "Butter" must not shrink to "Butt" and take any line starting with it.
        var (byItem, _) = ReceiptMatch.Match(["Butter"], [new ReceiptLine("Buttermilch 5dl", 1m)]);

        Assert.Equal("Buttermilch 5dl", byItem["Butter"].Name);
        Assert.Empty(ReceiptMatch.Match(["Butter"], [new ReceiptLine("Butt Filet", 1m)]).ByItem);
    }

    [Fact]
    public void SourceValue_RoundTrips_AndTamperedValuesAreIgnored()
    {
        var line = new ReceiptLine("M-Budget Drink | UHT", 1.4m);

        Assert.Equal(line with { Amount = 1.40m }, ReceiptCheck.ParseSource(ReceiptCheck.SourceValue(line)));
        Assert.Null(ReceiptCheck.ParseSource(""));
        Assert.Null(ReceiptCheck.ParseSource("abc|Milch"));
        Assert.Null(ReceiptCheck.ParseSource("0|Milch"));
        Assert.Null(ReceiptCheck.ParseSource("1.00|"));
        Assert.Null(ReceiptCheck.ParseSource("1.00|" + new string('x', 201)));
    }

    [Fact]
    public void Picked_FillsEmptyPriceFromThePickedLine_KeepsATypedOne_AndTeachesTheAlias()
    {
        var (prices, aliases) = ReceiptCheck.Picked(
        [
            ("Milch", "", "1.40|1000 ml|M-Budget Drink UHT 1l", null),
            ("Brot", "2.50", "2.20|Brot hell", null),
            ("Reis", "1.95", "", "1000 g"),
            ("Eier", "", null, "kaputt"),
        ]);

        Assert.Equal(
            [("Milch", "1.40", new PackSize(1000m, PackSize.Millilitres)), ("Brot", "2.50", null), ("Reis", "1.95", new PackSize(1000m, PackSize.Grams)), ("Eier", "", null)],
            prices);
        Assert.Equal([("M-Budget Drink UHT 1l", "Milch"), ("Brot hell", "Brot")], aliases);
    }

    [Fact]
    public void Store_RemembersByKey_NewerReplacesOlder_SkipsEmpty()
    {
        var store = new ReceiptAliasStore(Path.Combine(_dir, ReceiptAliasStore.FileName));

        Assert.Equal(2, store.Remember([("M-Budget Drink UHT 1l", "Milch"), ("Brot hell", "Brot"), ("1.5l", "Wasser"), ("Reis", " ")], Now));
        Assert.Equal(1, store.Remember([("M-BUDGET DRINK UHT 0.5l", "Laktosefreie Milch")], Now.AddDays(1)));

        var reread = new ReceiptAliasStore(store.FilePath).All();
        Assert.Equal(2, reread.Count);
        Assert.Equal("Laktosefreie Milch", reread[ReceiptMatch.AliasKey("M-Budget Drink UHT")]);
        Assert.Equal("Brot", reread[ReceiptMatch.AliasKey("Brot hell")]);
    }

    [Fact]
    public void Kept_TakesTheMatchedOrPickedLineOfTickedRowsOnly()
    {
        var kept = ReceiptCheck.Kept(
            [
                ("Milch", "Valflora Milch UHT 1l", ""),
                ("Butter", "Floralp 250g", ""),
                ("Rahm", "", "2.10|Vollrahm UHT 2.5dl"),
                ("Zucker", "", ""),
                ("Mehl", new string('x', ShoppingProductStore.MaxProductLength + 1), ""),
            ],
            ["0", "2", "2", "3", "4", "9", "-1", "x", null]);

        Assert.Equal([("Milch", "Valflora Milch UHT 1l"), ("Rahm", "Vollrahm UHT 2.5dl")], kept);
    }
}
