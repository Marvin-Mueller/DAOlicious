using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// A plant cream or milk is no dairy product, however its name is spelled (<see cref="PlantCreams"/>);
/// dairy cream next to a plant stays one. The traits per line are in Golden/traits-golden.txt.
/// </summary>
public class PlantCreamNamesTests
{
    private static readonly SighiProfileRepository Sighi = TestSighi.Load();
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(Sighi);

    public static TheoryData<string> PlantNames()
    {
        string[] plants = ["hafer", "soja", "reis", "mandel", "kokos", "kokosnuss", "cashew", "dinkel", "hanf", "pflanzen"];
        string[] dairy = ["sahne", "rahm", "obers", "schlagsahne", "schlagrahm", "schlagobers", "kochsahne", "milch"];
        return [.. plants.SelectMany(p => dairy.SelectMany(d => (string[])[p + d, $"{p}-{d}"]))];
    }

    [Theory]
    [MemberData(nameof(PlantNames))]
    public void PlantCream_HasNoMilkNoLactoseAndNoDairySwap(string name)
    {
        var match = TraitMatcher.LoadEmbedded().Match(name, name);
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.Milk));
        Assert.Null(match.Lactose);
        Assert.DoesNotContain(Kb.FindAll(name, name, CookingContext.Sauce), s => s.Fixes is { Lactose: true });
    }

    [Theory]
    [InlineData("sahne mit hafer")]
    [InlineData("hafer, sahne")]
    [InlineData("reis und sahne")]
    [InlineData("mandel-sahne-sauce")]
    [InlineData("mandelsahnetorte")]
    [InlineData("mandelsahne-torte")]
    [InlineData("vanille-mandel-sahne")]
    [InlineData("milchreis-sahne")]
    [InlineData("haferflocken-sahne")]
    [InlineData("haselnuss-sahne")]
    [InlineData("erbsen-rahm")]
    [InlineData("soja-sahne (enthält milch)")]
    [InlineData("hafersahne oder sahne")]
    public void DairyCreamNextToAPlant_KeepsMilkAndLactose(string name)
    {
        var profile = Kb.LookupProfile(name, name);
        Assert.NotNull(profile);
        Assert.True(profile.Contains.HasFlag(FoodTraits.Milk));
        Assert.Equal(LactoseLoad.High, profile.Lactose.Load);
    }

    [Theory]
    [InlineData("haferrahm")]
    [InlineData("hafer-schlagobers")]
    [InlineData("hafer-kochsahne")]
    public void PlantCream_TakesTheHistamineOfItsPlantDrink(string name) =>
        Assert.Equal(Sighi.HistamineOfAlias("haferdrink"), Sighi.HistamineOfAlias(name));
}
