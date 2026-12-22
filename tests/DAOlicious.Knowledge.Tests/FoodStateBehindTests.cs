using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// "Kichererbsen aus dem Glas" and "Pilze getrocknet" are rated like "1 Glas Kichererbsen" and
/// "getrocknete Pilze", and meat by how it is kept, wherever that stands.
/// </summary>
public class FoodStateBehindTests
{
    private const string SighiFixture = """
        [
          { "name": "Tomate", "canonical_name": "tomate", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Gurke", "canonical_name": "gurke", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Essiggurke", "canonical_name": "essiggurke", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Artischocke", "canonical_name": "artischocke", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Pflanzenöl", "canonical_name": "pflanzenöl", "category": "FatsOils", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Mandel", "canonical_name": "mandel", "category": "FruitsNutsSeeds", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Speck", "canonical_name": "speck", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Rindfleisch (frisch)", "canonical_name": "rindfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Geflügelfleisch (frisch)", "canonical_name": "geflügelfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Hackfleisch", "canonical_name": "hackfleisch vorverpackt", "category": "MeatEggs", "class": "Uncertain", "mechanisms": [], "freshness_dependent": true },
          { "name": "Getrocknetes Fleisch", "canonical_name": "getrocknetes fleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Geräuchertes Fleisch", "canonical_name": "geräuchertes fleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Mariniertes Fleisch", "canonical_name": "mariniertes fleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Rohschinken", "canonical_name": "rohschinken", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Fleischkonserven", "canonical_name": "fleischkonserven", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings(SighiFixture, "[]"));

    [Theory]
    [InlineData("tomaten aus der dose", "tomaten")]
    [InlineData("tomaten aus dem glas", "tomaten")]
    [InlineData("milch aus dem kühlregal", "milch")]
    [InlineData("pilze getrocknet", "getrocknete pilze")]
    [InlineData("erbsen tk", "tk erbsen")]
    [InlineData("eier hart gekocht", "gekochte eier")]
    [InlineData("erdnüsse geröstet gesalzen", "geröstete gesalzene erdnüsse")]
    [InlineData("mais geröstet aus dem glas", "geröstete mais")]
    public void Parts_ReadThePackOrStateBehindTheFood(string canonical, string food) =>
        Assert.Equal([food], FoodInMedium.Parts(canonical));

    [Theory]
    [InlineData("tomaten eingelegt")] // another food than the fresh one
    [InlineData("tofu geräuchert")]
    [InlineData("frisch gekocht")] // no food in front
    [InlineData("tomaten aus italien")]
    [InlineData("getrocknete pilze")]
    [InlineData("marinierte pilze tk")]
    [InlineData("peperoni aus dem glas")] // usually in vinegar
    [InlineData("artischockenherzen im glas")]
    public void Parts_KeepOtherNamesWhole(string canonical) =>
        Assert.Empty(FoodInMedium.Parts(canonical));

    [Theory]
    [InlineData("tomaten aus der dose", ToleranceClass.Avoid)]
    [InlineData("tomaten getrocknet", ToleranceClass.Avoid)]
    [InlineData("tomaten aus dem glas in öl", ToleranceClass.Avoid)]
    [InlineData("gurken aus dem glas", ToleranceClass.Avoid)] // pickled
    [InlineData("gurken im glas", ToleranceClass.Avoid)]
    [InlineData("gurken in scheiben aus dem glas", ToleranceClass.Avoid)]
    [InlineData("gurken in lake aus der dose", ToleranceClass.Avoid)]
    [InlineData("gurken tk", ToleranceClass.WellTolerated)]
    [InlineData("mandeln geröstet und gesalzen", ToleranceClass.Uncertain)]
    [InlineData("mandeln geröstet und in streifen geschnitten", ToleranceClass.Uncertain)]
    [InlineData("tomaten gekocht und geschält", ToleranceClass.Avoid)]
    [InlineData("gurken und tomaten getrocknet", ToleranceClass.Avoid)]
    [InlineData("tomaten aus der dose oder frisch", ToleranceClass.Avoid)]
    [InlineData("gurken getrocknet oder aus der dose", ToleranceClass.Avoid)]
    public void Histamine_IsTheFoods(string canonical, ToleranceClass expected)
    {
        Assert.Equal(expected, Kb.LookupProfile(canonical, canonical)?.Histamine.Class);
        Assert.False(Kb.GapOf(canonical, canonical) is KnowledgeGap.Histamine or KnowledgeGap.Unknown);
    }

    [Theory]
    [InlineData("gurken eingelegt aus blubber")]
    [InlineData("tomaten eingelegt")]
    [InlineData("blubber getrocknet")]
    [InlineData("blubber aus der dose")]
    [InlineData("artischocken aus dem glas")]
    [InlineData("artischocken in öl aus dem glas")]
    [InlineData("marinierte artischocken aus dem glas")]
    [InlineData("eingelegte gurken tk")]
    [InlineData("rindfleisch gekocht und mariniert")]
    public void Gap_StaysWhenTheFoodIsOpen(string canonical) =>
        Assert.True(Kb.GapOf(canonical, canonical) is KnowledgeGap.Histamine or KnowledgeGap.Unknown);

    [Theory]
    [InlineData("rindfleisch getrocknet", ToleranceClass.Avoid)]
    [InlineData("getrocknetes rindfleisch", ToleranceClass.Avoid)]
    [InlineData("geräucherte pouletbrust", ToleranceClass.Avoid)]
    [InlineData("pouletbrust mariniert", ToleranceClass.Avoid)]
    [InlineData("eingelegtes rindfleisch", ToleranceClass.Avoid)]
    [InlineData("gepökeltes rindfleisch", ToleranceClass.Avoid)]
    [InlineData("rindfleisch aus der dose", ToleranceClass.Avoid)]
    [InlineData("rindfleisch in der dose", ToleranceClass.Avoid)]
    [InlineData("rindfleisch aus der dose in öl", ToleranceClass.Avoid)]
    [InlineData("rindfleisch getrocknet in öl", ToleranceClass.Avoid)]
    [InlineData("gehacktes rindfleisch", ToleranceClass.Uncertain)]
    [InlineData("rindfleisch fein gehackt", ToleranceClass.Uncertain)]
    [InlineData("speck gehackt", ToleranceClass.Avoid)] // chopping makes bacon no milder
    [InlineData("mariniertes rindfleisch tk", ToleranceClass.Avoid)] // a second state hides none
    [InlineData("mariniertes rindfleisch gebraten", ToleranceClass.Avoid)]
    [InlineData("marinierte pouletbrust tk", ToleranceClass.Avoid)]
    [InlineData("geräuchertes rindfleisch gekocht", ToleranceClass.Avoid)]
    [InlineData("geräucherte pouletbrust tiefgekühlt", ToleranceClass.Avoid)]
    [InlineData("gepökeltes rindfleisch gekocht", ToleranceClass.Avoid)]
    [InlineData("mariniertes rindfleisch tk aus dem kühlregal", ToleranceClass.Avoid)]
    [InlineData("gehacktes rindfleisch tk", ToleranceClass.Uncertain)]
    [InlineData("gehacktes rindfleisch gebraten", ToleranceClass.Uncertain)]
    [InlineData("getrocknetes rindfleisch gehackt", ToleranceClass.Avoid)] // the worst state counts
    [InlineData("gehacktes rindfleisch getrocknet", ToleranceClass.Avoid)]
    [InlineData("geräuchertes rindfleisch fein gehackt", ToleranceClass.Avoid)]
    [InlineData("gehacktes mariniertes rindfleisch", ToleranceClass.Avoid)]
    [InlineData("rindfleisch gehackt aus der dose", ToleranceClass.Avoid)]
    [InlineData("rindfleisch aus der dose gehackt", ToleranceClass.Avoid)]
    [InlineData("gehacktes rindfleisch aus der dose", ToleranceClass.Avoid)]
    [InlineData("zartes mariniertes rindfleisch", ToleranceClass.Avoid)]
    [InlineData("kalt geräucherte pouletbrust", ToleranceClass.Avoid)]
    [InlineData("dünn geschnittenes geräuchertes rindfleisch", ToleranceClass.Avoid)]
    [InlineData("in öl mariniertes rindfleisch", ToleranceClass.Avoid)]
    [InlineData("rindfleisch in öl mariniert", ToleranceClass.Avoid)]
    [InlineData("rindfleisch in streifen mariniert", ToleranceClass.Avoid)]
    [InlineData("rindfleisch in öl aus der dose", ToleranceClass.Avoid)]
    [InlineData("rindfleisch in der dose gehackt", ToleranceClass.Avoid)]
    [InlineData("gurken mit mariniertem rindfleisch", ToleranceClass.Avoid)]
    [InlineData("gehacktes rindfleisch in tomaten", ToleranceClass.Avoid)] // the medium still counts
    [InlineData("rindfleisch in mariniertem gemüse", ToleranceClass.WellTolerated)] // not said of the meat
    [InlineData("rindfleisch gekocht", ToleranceClass.WellTolerated)]
    [InlineData("rindfleisch aus dem kühlregal", ToleranceClass.WellTolerated)]
    [InlineData("pouletbrust", ToleranceClass.WellTolerated)]
    public void Meat_GoesByHowItIsKept(string canonical, ToleranceClass expected) =>
        Assert.Equal(expected, Kb.LookupProfile(canonical, canonical)?.Histamine.Class);

    [Fact]
    public void Meat_WithoutTheEntryStaysOpen_BehindTheName()
    {
        var kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings("""
            [{ "name": "Rindfleisch (frisch)", "canonical_name": "rindfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true }]
            """, "[]"));

        Assert.Equal(KnowledgeGap.Histamine, kb.GapOf("rindfleisch mariniert", "rindfleisch mariniert"));
    }
}
