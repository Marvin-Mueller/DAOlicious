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
        ArgumentNullException.ThrowIfNull(name);
        var match = TraitMatcher.LoadEmbedded().Match(name, name);
        Assert.False(match.Contains.HasFlag(FoodTraits.Milk));
        // Whipped dairy cream with almonds goes by the same name, so the label decides there.
        Assert.Equal(name.StartsWith("mandel", StringComparison.Ordinal) && !name.EndsWith("milch", StringComparison.Ordinal),
            match.MayContain.HasFlag(FoodTraits.Milk));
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
    [InlineData("mandelsahne torte")]
    [InlineData("mandel-sahne sauce")]
    [InlineData("reis-sahne füllung")]
    [InlineData("kokosrahm suppe")]
    [InlineData("hafer-sahne dessert")]
    [InlineData("hafer\u2011sahne\u2011sauce")]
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
    [InlineData("hafer-sahne zum kochen")]
    [InlineData("hafer-sahne glutenfrei")]
    [InlineData("hafer-sahne oder sojasahne")]
    [InlineData("reis-sahne (gekühlt)")]
    [InlineData("reisrahm, vegan")]
    [InlineData("hafer\u2011sahne")]
    public void WordsThatNameNoDish_LeaveThePlantCreamFreeOfMilk(string name) =>
        Assert.False(TraitMatcher.LoadEmbedded().Match(name, name).Contains.HasFlag(FoodTraits.Milk));

    [Theory]
    [InlineData("pflanzen-sahne")]
    [InlineData("pflanzenrahm")]
    [InlineData("pflanzen-milch")]
    public void UnnamedPlant_MayBeSoyOatOrNuts(string name) =>
        Assert.Equal(FoodTraits.Soy | FoodTraits.Gluten | FoodTraits.TreeNuts,
            TraitMatcher.LoadEmbedded().Match(name, name).MayContain & (FoodTraits.Soy | FoodTraits.Gluten | FoodTraits.TreeNuts));

    /// <summary>Made-up ratings, so the test does not depend on the list that is present.</summary>
    private const string RatedJson = """
        [
          {"name":"Sahne","canonical_name":"sahne","category":"Dairy","class":"WellTolerated","mechanisms":[],"freshness_dependent":false},
          {"name":"Rahm","canonical_name":"rahm","category":"Dairy","class":"WellTolerated","mechanisms":[],"freshness_dependent":false},
          {"name":"Milch","canonical_name":"milch","category":"Dairy","class":"WellTolerated","mechanisms":[],"freshness_dependent":false},
          {"name":"Hafermilch","canonical_name":"hafermilch","category":"Beverages","class":"Avoid","mechanisms":[],"freshness_dependent":false},
          {"name":"Sojamilch","canonical_name":"sojamilch","category":"Beverages","class":"Uncertain","mechanisms":[],"freshness_dependent":false},
          {"name":"Cashewnuss","canonical_name":"cashewnuss","category":"FruitsNutsSeeds","class":"Avoid","mechanisms":[],"freshness_dependent":false}
        ]
        """;

    private static readonly KnowledgeBase Rated = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(RatedJson, "[]"));

    [Theory]
    [InlineData("haferrahm", "hafermilch")]
    [InlineData("hafer-schlagobers", "hafermilch")]
    [InlineData("hafer-milch", "hafermilch")]
    [InlineData("ungesüsste hafer-milch", "hafermilch")]
    [InlineData("bio-hafer-sahne", "hafermilch")]
    [InlineData("soja-milch", "sojamilch")]
    [InlineData("bio-soja-sahne", "sojamilch")]
    [InlineData("vegane soja-kochsahne", "sojamilch")]
    [InlineData("cashew-sahne", "cashewnuss")]
    [InlineData("cashewrahm", "cashewnuss")]
    public void PlantCream_TakesTheHistamineOfItsPlant(string name, string plant) =>
        Assert.Equal(Rated.LookupProfile(plant, plant)!.Histamine, Rated.LookupProfile(name, name)!.Histamine);

    [Theory]
    [InlineData("pflanzen-sahne")]
    [InlineData("hanf-rahm")]
    public void PlantCreamWithoutARating_IsAGapAndNotRatedAsDairy(string name) =>
        Assert.NotEqual(KnowledgeGap.None, Rated.GapOf(name, name));
}
