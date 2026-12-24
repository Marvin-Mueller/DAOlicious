using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Known foods under names the list does not have: frying fats, jellies, game birds, stews and medallions,
/// sausages in the plural (docs/knowledge-base/sources.md, NDE). The fixture uses the list's names; the
/// values are made up (the real list is not public).
/// </summary>
public sealed class OtherNamesOfKnownFoodsTests
{
    private const string SighiFixture = """
        [
          { "name": "Pflanzliche Fette", "canonical_name": "pflanzliche fette", "category": "FatsOils", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Pflanzenöl", "canonical_name": "pflanzenöl", "category": "FatsOils", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Konfitüre", "canonical_name": "konfitüre", "category": "Sweets", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Teigwaren", "canonical_name": "teigwaren", "category": "Grains", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Wildfleisch", "canonical_name": "wildfleisch", "category": "MeatEggs", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Hirsch", "canonical_name": "hirschfleisch", "category": "MeatEggs", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Reh", "canonical_name": "rehfleisch", "category": "MeatEggs", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Rindfleisch", "canonical_name": "rindfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Schweinefleisch", "canonical_name": "schweinefleisch frisch", "category": "MeatEggs", "class": "Uncertain", "mechanisms": [], "freshness_dependent": true },
          { "name": "Kalbfleisch", "canonical_name": "kalbfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Filet", "canonical_name": "filet", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Bratwurst", "canonical_name": "bratwurst", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Wurst", "canonical_name": "wurst", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Tomatenpüree", "canonical_name": "tomatenpüree", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Mandeln", "canonical_name": "mandeln", "category": "FruitsNutsSeeds", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiFixture, "[]"));

    [Theory]
    [InlineData("bratfett", ToleranceClass.WellTolerated)]
    [InlineData("neutrales bratfett", ToleranceClass.WellTolerated)]
    [InlineData("backfett", ToleranceClass.WellTolerated)]
    [InlineData("frittierfett", ToleranceClass.WellTolerated)]
    [InlineData("frittieröl", ToleranceClass.WellTolerated)]
    [InlineData("quittengelee", ToleranceClass.WellTolerated)]
    [InlineData("holundergelee", ToleranceClass.WellTolerated)]
    [InlineData("wildhase", ToleranceClass.Uncertain)]
    [InlineData("wildhasenkeule", ToleranceClass.Uncertain)]
    [InlineData("wildtaube", ToleranceClass.Uncertain)]
    [InlineData("wildtaubenbrust", ToleranceClass.Uncertain)]
    [InlineData("wildgans", ToleranceClass.Uncertain)]
    [InlineData("wildgänse", ToleranceClass.Uncertain)]
    [InlineData("rinderragout", ToleranceClass.WellTolerated)]
    [InlineData("kalbsragout", ToleranceClass.WellTolerated)]
    [InlineData("schweinemedaillons", ToleranceClass.Uncertain)]
    [InlineData("frisches rehgulasch", ToleranceClass.Uncertain)]
    [InlineData("bio-hirschfilet", ToleranceClass.Uncertain)] // not the milder "Filet"
    [InlineData("bratwürste", ToleranceClass.Avoid)]
    [InlineData("lammbratwürste", ToleranceClass.Avoid)]
    [InlineData("würste", ToleranceClass.Avoid)]
    [InlineData("tomaten-doppelkonzentrat", ToleranceClass.Avoid)]
    [InlineData("bio tomaten-doppelkonzentrat", ToleranceClass.Avoid)]
    [InlineData("tomatenextrakt", ToleranceClass.Avoid)]
    [InlineData("tomatenmark doppelt konzentriert", ToleranceClass.Avoid)]
    [InlineData("mandelkleie", ToleranceClass.Uncertain)]
    public void OtherName_TakesTheEntryOfItsFood(string canonical, ToleranceClass expected)
    {
        Assert.Equal(expected, Kb.LookupProfile(canonical, canonical)?.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
    }

    [Theory]
    [InlineData("rehgulasch nudeln")]
    [InlineData("veganes rehgulasch")]
    public void MeatInFrontOfAnotherFoodOrWithoutMeat_StaysOpen(string canonical) =>
        Assert.NotEqual(KnowledgeGap.None, Kb.GapOf(canonical, canonical));

    [Theory]
    [InlineData("bratfett", true)]
    [InlineData("frittierfett", true)]
    [InlineData("backfett", false)]
    public void CookingFat_MayBeAnimalAndForFryingPeanut(string canonical, bool peanut)
    {
        var profile = Kb.LookupProfile(canonical, canonical)!;
        Assert.Equal(FoodTraits.None, profile.Contains);
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Milk | FoodTraits.Meat | FoodTraits.Pork));
        Assert.Equal(peanut, profile.MayContain.HasFlag(FoodTraits.Peanut));
    }
}
