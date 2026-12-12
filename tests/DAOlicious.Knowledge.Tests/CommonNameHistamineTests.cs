using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Everyday recipe names the SIGHI list covers through one of its own entries (accuracy audit 2026-12-09).</summary>
public sealed class CommonNameHistamineTests
{
    private const string SighiJson = """
        [
          { "name": "Pflanzenöle", "canonical_name": "pflanzenöl", "category": "FatsOils", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Zitrusfrüchte", "canonical_name": "zitrusfrucht", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Gemüse (alle übrigen)", "canonical_name": "gemüse allgemein", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Sahne (Rahm)", "canonical_name": "sahne", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Sauerrahm", "canonical_name": "sauerrahm", "category": "Dairy", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Milch, pasteurisiert", "canonical_name": "pasteurisierte milch", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Sojamilch", "canonical_name": "sojamilch", "category": "Other", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Joghurt", "canonical_name": "joghurt", "category": "Dairy", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Eier (Huhn)", "canonical_name": "ei", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Speck", "canonical_name": "speck", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Tomate", "canonical_name": "tomate", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent", "HistamineLiberator"], "freshness_dependent": false },
          { "name": "Mango", "canonical_name": "mango", "category": "FruitsNutsSeeds", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Sojasauce", "canonical_name": "sojasauce", "category": "Other", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false }
        ]
        """;

    private readonly SighiProfileRepository _sut = SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]");

    [Theory]
    [InlineData("olivenöl", "pflanzenöl")]
    [InlineData("rapsöl oder olivenöl", "pflanzenöl")]
    [InlineData("zitronensaft", "zitrusfrucht")]
    [InlineData("bio-zitrone", "zitrusfrucht")]
    [InlineData("limetten", "zitrusfrucht")]
    [InlineData("rote zwiebeln", "gemüse allgemein")]
    [InlineData("rüebli", "gemüse allgemein")]
    [InlineData("vollrahm", "sahne")]
    [InlineData("saurer halbrahm", "sauerrahm")]
    [InlineData("joghurt nature", "joghurt")]
    [InlineData("griechischer jogurt nature", "joghurt")]
    [InlineData("frische eier", "ei")]
    [InlineData("vollmilch", "pasteurisierte milch")]
    [InlineData("soja-milch", "sojamilch")]
    [InlineData("soja milch", "sojamilch")]
    [InlineData("eigelbe", "ei")]
    [InlineData("speckwürfeli", "speck")]
    [InlineData("teriyaki-sauce", "sojasauce")]
    [InlineData("salsa", "tomate")]
    [InlineData("salsa-dip", "tomate")]
    [InlineData("salsa dip", "tomate")]
    [InlineData("tomatensalsa", "tomate")]
    [InlineData("tomaten-salsa", "tomate")]
    [InlineData("scharfe salsa", "tomate")]
    [InlineData("pico de gallo", "tomate")]
    public void EverydayName_FindsTheListEntry(string name, string key) =>
        Assert.Equal(key, _sut.CommonNameKey(name));

    [Theory]
    [InlineData("eingelegte zwiebeln")] // pickles, not fresh vegetables
    [InlineData("pfeffer")] // not named by the list
    [InlineData("zitronengras")]
    [InlineData("kondensmilch")] // only whole words count
    [InlineData("eiweiss")] // the full list rates raw egg white apart from whole egg
    [InlineData("eiklar")]
    [InlineData("mandel-milch")] // plant drinks are not cow's milk
    [InlineData("mandel milch")]
    [InlineData("hafer milch")]
    [InlineData("kokos-milch")]
    [InlineData("soja joghurt")]
    [InlineData("kokos-joghurt")]
    [InlineData("pfefferminze")] // the full list rates mint on its own, never as a kitchen herb
    [InlineData("minze")]
    [InlineData("salsa verde")] // herbs, no tomato
    [InlineData("mango-salsa")] // a fruit salsa is its fruit, not tomato
    [InlineData("mango salsa")]
    public void OtherNames_StayUnknown(string name) => Assert.Null(_sut.CommonNameKey(name));

    [Fact]
    public void Salsa_CarriesTheTomatoRating() =>
        Assert.Equal(ToleranceClass.Avoid, _sut.HistamineOfCommonName("salsa")?.Class);

    [Fact]
    public void CitrusJuice_CarriesTheListRating() =>
        Assert.Equal(ToleranceClass.Avoid, _sut.HistamineOfCommonName("zitronensaft")?.Class);
}
