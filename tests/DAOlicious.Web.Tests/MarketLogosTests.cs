using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>The logos of the chains (docs/features/market-logos.md), with a made-up file.</summary>
public sealed class MarketLogosTests : IDisposable
{
    private const string Svg = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 40 10"><rect width="40" height="10"/></svg>""";

    private readonly TestDataDir _dir = new("dao-logos-");

    public MarketLogosTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    private void Write(string name, string content) => File.WriteAllText(Path.Combine(_dir, name), content);

    private static Market At(string chain, string name) => new("node/1", chain, name, "", "", 47.4, 8.5, 100);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/nowhere/at/all")]
    public void WithoutAFolder_ThereAreNone(string? folder)
    {
        var logos = new MarketLogos(folder);
        Assert.Null(logos.Folder);
        Assert.Null(logos.Of(At("migros", "Migros")));
    }

    [Theory]
    [InlineData("migros", "Migros Limmatplatz", true)]
    [InlineData("migros", "migrolino", false)]
    [InlineData("aldi", "ALDI SÜD", true)]
    [InlineData("aldi", "Aldi Nord", false)]
    [InlineData("netto", "Netto Marken-Discount", true)]
    [InlineData("netto", "Netto", false)]
    [InlineData("coop", "Coop City", false)] // no file
    [InlineData("", "Hofladen", false)]
    public void OnlyAMarketUnderTheChainsName_GetsItsLogo(string chain, string name, bool expected)
    {
        foreach (var key in new[] { "migros", "aldi", "netto" })
        {
            Write(key + ".svg", Svg);
        }

        Assert.Equal(expected, new MarketLogos(_dir).Of(At(chain, name)) is not null);
    }

    [Fact]
    public void TheAddressChangesWithTheFile_AndTheRatioComesFromIt()
    {
        Write("migros.svg", Svg);
        var before = new MarketLogos(_dir).Of(At("migros", "Migros"))!;
        Write("migros.svg", """<svg xmlns="http://www.w3.org/2000/svg" width="60px" height="20px"/>""");
        var after = new MarketLogos(_dir).Of(At("migros", "Migros"))!;

        Assert.Equal(4, before.Ratio);
        Assert.Equal(3, after.Ratio);
        Assert.NotEqual(before.Url, after.Url);
    }

    [Fact]
    public void ALogoTooDarkForADarkPage_SaysSoInItsName()
    {
        Write("migros.plate.svg", Svg);
        Write("coop.svg", Svg);

        var logos = new MarketLogos(_dir);
        Assert.True(logos.Of(At("migros", "Migros"))!.Plate);
        Assert.False(logos.Of(At("coop", "Coop"))!.Plate);
    }

    [Fact]
    public void APng_TellsItsRatioInTheHeader()
    {
        File.WriteAllBytes(Path.Combine(_dir, "coop.png"), Convert.FromHexString("89504E470D0A1A0A0000000D4948445200000050000000140802000000"));
        File.WriteAllText(Path.Combine(_dir, "migros.png"), "a page that says no");

        var logos = new MarketLogos(_dir);
        Assert.Equal(4, logos.Of(At("coop", "Coop"))!.Ratio);
        Assert.Null(logos.Of(At("migros", "Migros")));
    }

    [Theory]
    [InlineData("Migros Limmatplatz", "Migros City", "Limmatplatz")]
    [InlineData("Migros", "Migros City", "Demoweg 1")]
    [InlineData("Migros City", "MIGROS City", "Demoweg 1")]
    [InlineData("Migros Limmatplatz", null, "")]
    public void BesideTheLogo_StandsOnlyWhatTellsTwoMarketsApart(string name, string? other, string expected)
    {
        var market = At("migros", name) with { Address = "Demoweg 1, 8000 Z\u00fcrich" };
        Market[] household = other is null ? [market] : [market, At("migros", other) with { Id = "node/2" }];
        Assert.Equal(expected, MarketChains.Branch(market, household));
    }

    [Theory]
    [InlineData("<svg")]
    [InlineData("""<svg xmlns="http://www.w3.org/2000/svg"/>""")]
    [InlineData("""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 0 10"/>""")]
    public void AFileThatIsNoUsablePicture_IsLeftOut(string content)
    {
        Write("migros.svg", content);
        Assert.Null(new MarketLogos(_dir).Of(At("migros", "Migros")));
    }
}
