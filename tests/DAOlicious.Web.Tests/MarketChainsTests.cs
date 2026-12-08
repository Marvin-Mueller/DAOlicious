using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>Unit tests for the chain choice on the markets page.</summary>
public sealed class MarketChainsTests
{
    private static Market At(string id, string chain) => new(id, chain, $"{chain} {id}", "", "", 47.4, 8.5, 100);

    private static readonly Market[] Nearby =
    [
        At("node/1", "coop"), At("node/2", "migros"), At("node/3", "migros"), At("node/4", "denner"), At("node/5", ""),
    ];

    [Fact]
    public void Available_ListsChainsWithMostMarketsFirst()
    {
        Assert.Equal(["migros", "coop", "denner"], MarketChains.Available(Nearby));
    }

    [Fact]
    public void Parse_KeepsOnlyPlainKeys()
    {
        var chosen = MarketChains.Parse(" migros,coop,,Coop,x\"y,migros,<b> ");
        Assert.Equal(["coop", "migros"], chosen.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Parse_NullOrEmpty_IsNothing()
    {
        Assert.Empty(MarketChains.Parse(null));
        Assert.Empty(MarketChains.Parse(""));
    }

    [Fact]
    public void Toggle_SwitchesOneChainOnAndOff()
    {
        var on = MarketChains.Toggle(new HashSet<string>(), "coop");
        Assert.Equal(["coop"], on);
        Assert.Empty(MarketChains.Toggle(on, "coop"));
        Assert.Equal(["coop"], MarketChains.Toggle(on, "<script>"));
    }

    [Fact]
    public void Format_SortsAndClearsToNull()
    {
        Assert.Equal("coop,migros", MarketChains.Format(["migros", "coop", "migros"]));
        Assert.Null(MarketChains.Format([]));
    }

    [Fact]
    public void Filter_ShowsOnlyActiveChains()
    {
        var active = MarketChains.Active(new HashSet<string> { "migros" }, MarketChains.Available(Nearby));
        Assert.Equal(["node/2", "node/3"], MarketChains.Filter(Nearby, active).Select(m => m.Id));
    }

    [Fact]
    public void Filter_ChoiceFromElsewhere_ShowsAll()
    {
        // Chosen somewhere else (Aldi), but no Aldi nearby: hiding every market would read as "no markets".
        var active = MarketChains.Active(new HashSet<string> { "aldi" }, MarketChains.Available(Nearby));
        Assert.Empty(active);
        Assert.Equal(Nearby.Length, MarketChains.Filter(Nearby, active).Count);
    }

    [Theory]
    [InlineData("migros", "Migros")]
    [InlineData("rewe", "REWE")]
    [InlineData("mpreis", "MPREIS")]
    [InlineData("dm", "dm")]
    [InlineData("mueller", "Müller")]
    [InlineData("rossmann", "Rossmann")]
    [InlineData("", "")]
    public void Name_UsesTheBrandSpelling(string chain, string expected)
    {
        Assert.Equal(expected, MarketChains.Name(chain));
    }
}
