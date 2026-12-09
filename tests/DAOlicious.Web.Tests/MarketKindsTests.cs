using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>Kind of shop per market (wish 48e): stored kind, fallback by chain, chips grouped by kind.</summary>
public sealed class MarketKindsTests
{
    private static Market At(string id, string chain, string? kind = null) => new(id, chain, id, "", "", 47.37, 8.54, 100, Kind: kind);

    [Fact]
    public void Of_ReadsTheStoredKind_ElseTheChainsKind()
    {
        Assert.Equal(MarketKinds.Drugstore, MarketKinds.Of(At("a", "dm", "drugstore")));
        Assert.Equal(MarketKinds.Drugstore, MarketKinds.Of(At("a", "rossmann")));
        Assert.Equal(MarketKinds.Organic, MarketKinds.Of(At("a", "alnatura")));
        Assert.Equal(MarketKinds.Supermarket, MarketKinds.Of(At("a", "migros")));
        // An unknown stored value falls back to the chain.
        Assert.Equal(MarketKinds.Drugstore, MarketKinds.Of(At("a", "dm", "kiosk")));
    }

    [Fact]
    public void Group_KindsInOrder_ChainsKeepTheirOrder_EmptyKindsLeftOut()
    {
        Market[] markets = [At("1", "dm", "drugstore"), At("2", "migros"), At("3", "coop"), At("4", "denns")];

        var groups = MarketKinds.Group(["dm", "migros", "denns", "coop"], markets);

        Assert.Equal([MarketKinds.Supermarket, MarketKinds.Drugstore, MarketKinds.Organic], groups.Select(g => g.Kind));
        Assert.Equal(["migros", "coop"], groups[0].Chains);
        Assert.Equal(["dm"], groups[1].Chains);
        Assert.Equal(["denns"], groups[2].Chains);
    }

    [Fact]
    public void Group_OneKindGivesOneGroup()
    {
        var groups = MarketKinds.Group(["migros", "coop"], [At("1", "migros"), At("2", "coop")]);

        Assert.Equal(MarketKinds.Supermarket, Assert.Single(groups).Kind);
    }
}
