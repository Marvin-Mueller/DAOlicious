using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// "Fett für die Form", soba and chili oil take the entry of what they are made of. The fixture uses
/// the list's names; the values are made up (the real list is not public).
/// </summary>
public class FatSobaChiliOilTests
{
    private const string SighiFixture = """
        [
          { "name": "Pflanzliche Fette", "canonical_name": "pflanzliche fette", "category": "FatsOils", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Tierische Fette", "canonical_name": "tierische fette", "category": "FatsOils", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Pflanzenöl", "canonical_name": "pflanzenöl", "category": "FatsOils", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Teigwaren", "canonical_name": "teigwaren", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Reis", "canonical_name": "reis", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Weizen", "canonical_name": "weizen", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Buchweizen (ungeschält)", "canonical_name": "buchweizen ungeschält", "category": "Grains", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Echter Buchweizen", "canonical_name": "echter buchweizen", "category": "Grains", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Scharfe Gewürze", "canonical_name": "scharfe gewürze", "category": "Spices", "class": "Avoid", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb =
        KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiFixture, "[]"));

    [Theory]
    [InlineData("fett", ToleranceClass.WellTolerated)]
    [InlineData("pflanzenfett", ToleranceClass.WellTolerated)]
    [InlineData("tierisches fett", ToleranceClass.WellTolerated)]
    [InlineData("soba", ToleranceClass.Avoid)]
    [InlineData("sobanudeln", ToleranceClass.Avoid)]
    [InlineData("soba-nudeln", ToleranceClass.Avoid)] // not the milder "Teigwaren"
    [InlineData("soba nudeln", ToleranceClass.Avoid)]
    [InlineData("buchweizennudeln", ToleranceClass.Avoid)]
    [InlineData("buchweizen", ToleranceClass.Avoid)] // not "Weizen"
    [InlineData("buchweizen ungeschält", ToleranceClass.Uncertain)]
    [InlineData("vollkorn-buchweizenmehl", ToleranceClass.Avoid)]
    [InlineData("kasha", ToleranceClass.Avoid)]
    [InlineData("chiliöl", ToleranceClass.Avoid)]
    [InlineData("chili-öl", ToleranceClass.Avoid)]
    [InlineData("scharfes chiliöl", ToleranceClass.Avoid)]
    public void Food_TakesTheEntryOfWhatItIsMadeOf(string canonical, ToleranceClass expected)
    {
        Assert.Equal(expected, Kb.LookupProfile(canonical, canonical)?.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
    }

    [Theory]
    [InlineData("frischkäsezubereitung 5% fett")]
    [InlineData("zubereitung 20 % fett")]
    [InlineData("fisch mit fett")]
    public void FatBehindAnotherFood_DoesNotRateIt(string canonical) =>
        Assert.NotEqual(KnowledgeGap.None, Kb.GapOf(canonical, canonical));

    [Theory]
    [InlineData("grüntee-sobanudeln")]
    [InlineData("knoblauchöl")]
    public void AnotherFoodInTheName_StaysOpen(string canonical) =>
        Assert.Null(SighiProfileRepository.LoadFromJsonStrings(SighiFixture, "[]").StapleKey(canonical));

    [Theory]
    [InlineData("sobanudeln", CookingContext.Any, "Reisnudeln")]
    [InlineData("soba", CookingContext.Any, "Reisnudeln")]
    [InlineData("buchweizennudeln", CookingContext.Any, "Reisnudeln")]
    [InlineData("buchweizen", CookingContext.Any, "Weisser Reis")]
    [InlineData("buchweizenmehl", CookingContext.Baking, "Reismehl")]
    public void Swap_SettlesTheHistamineToo(string canonical, CookingContext context, string expected)
    {
        var swap = Assert.Single(Kb.FindAll(canonical, canonical, context), s => s.ToDisplay == expected);

        Assert.NotNull(swap.Fixes);
        Assert.True(swap.Fixes.Histamine);
        Assert.True(swap.Fixes.Traits.HasFlag(FoodTraits.Buckwheat));
    }

    [Fact]
    public void SobaNoodles_KeepTheWheatWarning()
    {
        var contains = TraitMatcher.LoadEmbedded().Match("sobanudeln", "200 g Sobanudeln").Contains;

        Assert.Equal(FoodTraits.Wheat | FoodTraits.Gluten | FoodTraits.Buckwheat,
            contains & (FoodTraits.Wheat | FoodTraits.Gluten | FoodTraits.Buckwheat));
    }
}
