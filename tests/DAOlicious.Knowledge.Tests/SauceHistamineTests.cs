namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Sauces and spreads take the histamine of the ingredient that defines them: pesto its aged
/// cheese, tapenade its olives, hummus its chickpeas, chili sauce its chili (accuracy audit
/// 2026-12-09).
/// </summary>
public sealed class SauceHistamineTests
{
    private const string SighiJson = """
        [
          { "name": "Hartkäse", "canonical_name": "hartkäse", "category": "Dairy", "class": "Avoid", "mechanisms": ["HighHistamineContent", "OtherBiogenicAmines"], "freshness_dependent": false },
          { "name": "Oliven", "canonical_name": "olive", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Kichererbsen", "canonical_name": "kichererbse", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Scharfe Gewürze", "canonical_name": "scharfe gewürze", "category": "Spices", "class": "Avoid", "mechanisms": ["GutPermeability"], "freshness_dependent": false }
        ]
        """;

    private readonly SighiProfileRepository _sut = SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]");

    [Theory]
    [InlineData("pesto", "hartkäse")]
    [InlineData("pesto genovese", "hartkäse")]
    [InlineData("rotes pesto", "hartkäse")]
    [InlineData("nussfreies pesto", "hartkäse")]
    [InlineData("bärlauchpesto", "hartkäse")]
    [InlineData("tapenade", "olive")]
    [InlineData("schwarze tapenade", "olive")]
    [InlineData("hummus", "kichererbse")]
    [InlineData("sweet chili sauce", "scharfe gewürze")]
    [InlineData("süsse chilisauce", "scharfe gewürze")]
    [InlineData("thai chilisauce", "scharfe gewürze")]
    [InlineData("sambal oelek", "scharfe gewürze")]
    public void Sauce_TakesTheEntryOfItsDefiningIngredient(string name, string key) =>
        Assert.Equal(key, _sut.CommonNameKey(name));

    [Theory]
    [InlineData("veganes pesto")]
    [InlineData("vegan pesto")]
    public void VeganPesto_StaysAGap(string name) => Assert.Null(_sut.CommonNameKey(name));
}
