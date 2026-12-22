namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Names the 4-page list rates through one of its entries although the full SIGHI food list
/// names them too (the 4-page list wins, DAOlicious-data README), and spices called pepper that
/// are none.
/// </summary>
public sealed class FullListAliasTests
{
    private const string SighiJson = """
        [
          { "name": "Pfeffer", "canonical_name": "pfeffer", "category": "Spices", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Schweinefleisch frisch", "canonical_name": "schweinefleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Hackfleisch vorverpackt", "canonical_name": "hackfleisch vorverpackt", "category": "MeatEggs", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Getreide (alle Arten)", "canonical_name": "getreide", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Teigwaren", "canonical_name": "teigwaren", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Backwaren", "canonical_name": "backwaren", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Tierische Fette", "canonical_name": "tierische fette", "category": "FatsOils", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Pilze (allgemein)", "canonical_name": "pilze", "category": "VegetablesMushrooms", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Nüsse (allgemein)", "canonical_name": "nüsse", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Mandeln", "canonical_name": "mandeln", "category": "FruitsNutsSeeds", "class": "Uncertain", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Schwarztee", "canonical_name": "schwarztee", "category": "Beverages", "class": "Uncertain", "mechanisms": ["DaoInhibitor"], "freshness_dependent": false }
        ]
        """;

    private readonly SighiProfileRepository _sut = SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]");

    [Theory]
    [InlineData("schweinsbraten", "schweinefleisch frisch")]
    [InlineData("schweinehackfleisch", "hackfleisch vorverpackt")]
    [InlineData("rindshackfleisch", "hackfleisch vorverpackt")]
    [InlineData("weizenmehl type 405", "getreide")]
    [InlineData("hartweizengriess", "getreide")]
    [InlineData("bandnudeln", "teigwaren")]
    [InlineData("mie-nudeln", "teigwaren")]
    [InlineData("butterkeks", "backwaren")]
    [InlineData("butterschmalz", "tierische fette")]
    [InlineData("eierschwämmli", "pilze")]
    [InlineData("geröstete pistazien", "nüsse")]
    [InlineData("mandel", "mandeln")]
    [InlineData("earl grey", "schwarztee")]
    [InlineData("schwarzer pfeffer", "pfeffer")]
    public void Name_FindsTheEntryThatRatesIt(string name, string key) =>
        Assert.Equal(key, _sut.CommonNameKey(name));

    [Theory]
    [InlineData("rosa pfeffer")]
    [InlineData("jamaikapfeffer")]
    [InlineData("szechuanpfeffer")]
    public void SpiceCalledPepper_StaysAGap(string name)
    {
        Assert.Null(_sut.CommonNameKey(name));
        Assert.Null(_sut.CompoundHeadKey(name));
    }

    [Fact]
    public void CayennePepper_TakesThePepperEntry() => Assert.Equal("pfeffer", _sut.CompoundHeadKey("cayennepfeffer"));
}
