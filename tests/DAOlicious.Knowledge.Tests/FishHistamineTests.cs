using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Fish goes by the fish, not by the cut: the SIGHI list files "Filet" under meat, so the
/// compound-head rule alone rated every fish fillet like a pork fillet. Small fixture, so the
/// tests run without the full list (ADR 0016).
/// </summary>
public class FishHistamineTests
{
    private const string SighiFixtureJson = """
        [
          { "name": "Filet", "canonical_name": "filet", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Thunfisch", "canonical_name": "thunfisch", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Makrele", "canonical_name": "makrele", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Mahi Mahi", "canonical_name": "mahi mahi", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Pflanzenöle", "canonical_name": "pflanzenöle", "category": "FatsOils", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Hering", "canonical_name": "hering", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Sardelle", "canonical_name": "sardelle", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Seelachs", "canonical_name": "seelachs", "category": "Fish", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Forelle", "canonical_name": "forelle", "category": "Fish", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Frischfisch (Ladenregal)", "canonical_name": "frischfisch ladenregal", "category": "Fish", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Tiefgekühlter Fisch", "canonical_name": "tiefgekühlter fisch", "category": "Fish", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Geräucherte Fische", "canonical_name": "geräucherte fische", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Gesalzene Fische", "canonical_name": "gesalzene fische", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Getrocknete Fische", "canonical_name": "getrocknete fische", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Senf", "canonical_name": "senf", "category": "Other", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Brühe", "canonical_name": "brühe", "category": "Spices", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Fischkonserven", "canonical_name": "fischkonserven", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Fische in Essig", "canonical_name": "fische in essig", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Marinierte Fische", "canonical_name": "marinierte fische", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false }
        ]
        """;

    private const string LactoseFixtureJson = "[]";

    private static readonly SighiProfileRepository Sighi =
        SighiProfileRepository.LoadFromJsonStrings(SighiFixtureJson, LactoseFixtureJson);

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(Sighi);

    private static HistamineProfile Histamine(string name) => Kb.LookupProfile(name, name)!.Histamine;

    [Theory]
    [InlineData("getrockneter kabeljau")]
    [InlineData("kabeljau getrocknet")]
    [InlineData("luftgetrocknete forelle")]
    [InlineData("frischer getrockneter lachs")]
    [InlineData("getrockneter kabeljau aus norwegen")]
    [InlineData("reis und getrocknete forelle")]
    [InlineData("getrocknete norwegische forelle")]
    [InlineData("getrockneter wilder kabeljau")]
    [InlineData("getrockneter bio-kabeljau")]
    public void DriedFish_RatesLikeDriedFish(string name) =>
        Assert.Equal(ToleranceClass.Avoid, Histamine(name).Class);

    [Theory]
    [InlineData("forelle und getrocknete aprikosen")]
    [InlineData("lachs mit getrockneten aprikosen")]
    [InlineData("lachs mit getrocknetem dill")]
    [InlineData("getrocknete tomaten und forelle")]
    [InlineData("getrocknete feine kräuter mit forelle")]
    public void SomethingDriedNextToTheFish_LeavesTheFishFresh(string name) =>
        Assert.NotEqual(ToleranceClass.Avoid, Histamine(name).Class);

    [Theory]
    [InlineData("Lachsfilet")]
    [InlineData("Lachsfilets")]
    [InlineData("Lachs")]
    [InlineData("Zanderfilet")]
    [InlineData("Fischfilet")]
    [InlineData("Lachssteak")]
    public void UnlistedFreshFish_TakesTheShopFreshFishEntry_NotTheMeatFillet(string name)
    {
        var histamine = Histamine(name);
        Assert.Equal(ToleranceClass.Uncertain, histamine.Class);
        Assert.True(histamine.FreshnessDependent);
    }

    [Theory]
    [InlineData("Thunfischsteak")]
    [InlineData("Thunfischfilet")]
    [InlineData("Makrelenfilets")]
    [InlineData("Heringsfilet")]
    [InlineData("Sardellenfilets in Öl")]
    [InlineData("Thunfisch in Öl")]
    [InlineData("Gelbflossenthunfisch")]
    public void ListedHighHistamineFish_StaysAvoid_WhateverTheCut(string name) =>
        Assert.Equal(ToleranceClass.Avoid, Histamine(name).Class);

    /// <summary>Recipes write tuna as "Thon", "Tuna" or "Tonno"; every form is the listed "Thunfisch".</summary>
    [Theory]
    [InlineData("Thon")]
    [InlineData("frischer Thon")]
    [InlineData("Thonfilet")]
    [InlineData("Thonfilets")]
    [InlineData("Thonsteak")]
    [InlineData("Thon-Steak")]
    [InlineData("Thon nature")]
    [InlineData("rosa Thon")]
    [InlineData("Gelbflossenthon")]
    [InlineData("Thon in Öl")]
    [InlineData("Thon im eigenen Saft")]
    [InlineData("Tunasteak")]
    [InlineData("Tuna-Filet")]
    [InlineData("Tonno")]
    [InlineData("Albacore")]
    [InlineData("Mahimahi")]
    [InlineData("Mahi-Mahi-Filet")]
    public void OtherNamesOfAListedFish_TakeItsEntry(string name)
    {
        Assert.Equal(ToleranceClass.Avoid, Histamine(name).Class);
        Assert.True(Kb.LookupProfile(name, name)!.Contains.HasFlag(FoodTraits.Fish));
    }

    [Theory]
    [InlineData("Thonsalat")]
    [InlineData("Thunfischsalat")]
    [InlineData("Thon-Sandwich")]
    [InlineData("Thontatar")]
    [InlineData("Heringssalat")]
    [InlineData("Makrelensalat")]
    [InlineData("Sardellenbutter")]
    [InlineData("Seelachs-Heringssalat")]
    public void DishOfAFishToAvoid_IsRatedByTheFish(string name) =>
        Assert.Equal(ToleranceClass.Avoid, Histamine(name).Class);

    [Theory]
    [InlineData("Heringskönig")]
    [InlineData("Forellenmousse")]
    [InlineData("Lachssalat")]
    public void OtherFishDish_StaysFreshFishFromTheShop(string name) =>
        Assert.Equal(ToleranceClass.Uncertain, Histamine(name).Class);

    [Theory]
    [InlineData("Seelachsfilet")]
    [InlineData("Forellenfilets")]
    public void ListedWellToleratedFish_KeepsItsOwnEntry(string name)
    {
        var histamine = Histamine(name);
        Assert.Equal(ToleranceClass.WellTolerated, histamine.Class);
        Assert.True(histamine.FreshnessDependent);
    }

    [Theory]
    [InlineData("Räucherlachs")]
    [InlineData("Räucherforelle")]
    [InlineData("geräucherter Lachs")]
    [InlineData("Rauchforelle")]
    [InlineData("Rauchfelchen")]
    [InlineData("heissgeräucherte Forelle")]
    [InlineData("Matjesfilet")]
    [InlineData("Rollmops")]
    [InlineData("Anchovis")]
    [InlineData("Bottarga")]
    public void PreservedFish_IsAvoid_AndNotRescuedByFreshness(string name) =>
        Assert.Equal(ToleranceClass.Avoid, Histamine(name).Class);

    [Theory]
    [InlineData("Graved Lachs")]
    [InlineData("Graved-Lachs-Scheiben")]
    [InlineData("Gravlachs")]
    [InlineData("Gravlax")]
    [InlineData("Gravad Lax")]
    [InlineData("Graved Makrele")]
    [InlineData("gebeizter Lachs")]
    [InlineData("hausgebeizter Lachs")]
    [InlineData("Beizlachs")]
    [InlineData("gebeizte Forelle")]
    [InlineData("gebeiztes Zanderfilet")]
    [InlineData("gebeizter Kabeljau")]
    [InlineData("Graved Lachs gewürzt")]
    [InlineData("Gravlax gewürzt mit Dill")]
    [InlineData("Graved Lachs mit Graved-Lachs-Sauce")]
    [InlineData("Graved Lachs - Senfsauce")]
    [InlineData("Graved Lachs Honig-Senf-Sauce")]
    [InlineData("Gravlax Dillsauce")]
    public void CuredFish_IsRatedLikeSaltedFish_EvenWhenTheFishItselfIsWellTolerated(string name)
    {
        var histamine = Histamine(name);
        Assert.Equal(ToleranceClass.Avoid, histamine.Class);
        Assert.False(histamine.FreshnessDependent);
    }

    [Theory]
    [InlineData("gesalzener Lachs")]
    [InlineData("gesalzener norwegischer Lachs")]
    [InlineData("Lachs gesalzen")]
    [InlineData("gesalzene Forelle")]
    [InlineData("gesalzener Kabeljau")]
    [InlineData("leicht gesalzener Lachs")]
    [InlineData("gesalzener Lachs und gewürzte Gurken")]
    [InlineData("gepfefferte Gurken und gesalzener Lachs")]
    [InlineData("Salzlachs")]
    [InlineData("Salz-Lachs")]
    [InlineData("Salzheringe")]
    [InlineData("Salzdorschfilet")]
    [InlineData("Kartoffeln mit gesalzenem Lachs")]
    [InlineData("gesalzener Seelachs")]
    [InlineData("Lachs gesalzen und gebratene Kartoffeln")]
    public void SaltedFish_IsRatedLikeTheListedOne(string name) =>
        Assert.Equal(ToleranceClass.Avoid, Histamine(name).Class);

    [Theory]
    [InlineData("ungesalzener Lachs")]
    [InlineData("nicht gesalzener Lachs")]
    [InlineData("Lachs nicht gesalzen")]
    [InlineData("Lachs wenig gesalzen")]
    [InlineData("Forelle gesalzen und gebraten")]
    [InlineData("Forelle gesalzen und in Mehl gewendet")]
    [InlineData("Lachs mit gesalzener Butter")]
    [InlineData("Lachs in gesalzenem Wasser")]
    [InlineData("Lachs gesalzen und gepfeffert")]
    [InlineData("gesalzener und gepfefferter Lachs")]
    [InlineData("gepfefferter und gesalzener Lachs")]
    [InlineData("Kartoffeln mit leicht gepfeffertem und gesalzenem Lachs")]
    [InlineData("Kartoffeln mit gepfeffertem und gesalzenen Lachs")]
    [InlineData("Kartoffeln mit einem gepfefferten und gesalzenen Lachs")]
    [InlineData("Kartoffeln mit gepfeffertem und leicht gesalzenem Lachs")]
    [InlineData("Salat auf gepfeffertem und gesalzenem Lachs")]
    [InlineData("frischer gepfefferter und gesalzener Lachs")]
    [InlineData("stark gepfefferter und gesalzener Lachs")]
    [InlineData("mit Pfeffer gewürzter und gesalzener Lachs")]
    [InlineData("Lachs gewürzt und gesalzen")]
    [InlineData("Lachs gesalzen und mit Pfeffer gewürzt")]
    [InlineData("Lachs leicht gesalzen")]
    [InlineData("Salzwasserfisch")]
    [InlineData("Salzwasserfische")]
    [InlineData("Salzkrustenfisch")]
    [InlineData("Salzburger Forelle")]
    [InlineData("Salzburger Saibling")]
    [InlineData("Salzkammergut-Forelle")]
    [InlineData("Salzkammergut Saibling")]
    [InlineData("Salzarmer Lachs")]
    [InlineData("Salzfreier Lachs")]
    [InlineData("Salzreduzierter Lachs")]
    [InlineData("Lachs Salzkartoffeln")]
    [InlineData("Salzmandeln Fisch")]
    [InlineData("Salzzitronen Lachs")]
    [InlineData("Salzteig Fisch")]
    [InlineData("Fisch Salzgebäck")]
    public void SaltOfAnotherFoodOrOfTheCook_LeavesTheFishFresh(string name) =>
        Assert.NotEqual(ToleranceClass.Avoid, Histamine(name).Class);

    [Theory]
    [InlineData("Lachs mit Gravad-Gewürz")]
    [InlineData("Lachs mit Gravlax Dill-Gewürz")]
    public void FreshFishWithTheSpicesOfCuredFish_StaysFresh(string name) =>
        Assert.Equal(ToleranceClass.Uncertain, Histamine(name).Class);

    /// <summary>The fish is not read as cured, but the mustard of the sauce is eaten with it.</summary>
    [Theory]
    [InlineData("Gravlaxsauce")]
    [InlineData("Graved-Lachs-Sauce")]
    [InlineData("Graved Lachssauce")]
    [InlineData("Gravlax-Senf-Dill-Sauce")]
    public void FreshFishWithTheSauceOfCuredFish_IsRatedByTheSauce(string sauce) =>
        Assert.Equal(Histamine(sauce).Class, Histamine($"Lachs mit {sauce}").Class);

    /// <summary>The space in the name of the sauce does not make a second, cured fish of it.</summary>
    [Theory]
    [InlineData("Lachs mit Gravlax Senfsauce", "Lachs mit Gravlax-Senfsauce")]
    [InlineData("Forelle mit Graved Lachs Dillsauce", "Forelle mit Graved-Lachs-Dillsauce")]
    [InlineData("Lachs in hausgemachter Gravlax Dillsauce", "Lachs in hausgemachter Gravlax-Dillsauce")]
    public void FreshFishWithTheSauceOfCuredFish_IsReadAlikeInEverySpelling(string spaced, string hyphenated)
    {
        var (one, other) = (Histamine(spaced), Histamine(hyphenated));
        Assert.Equal((other.Class, other.FreshnessDependent), (one.Class, one.FreshnessDependent));
    }

    [Theory]
    [InlineData("Nudeln mit Gravlax Dillsauce")]
    [InlineData("Graved Lachs Honig-Senf-Sauce")]
    [InlineData("Lachs graved Dillsauce")]
    [InlineData("Lachs graved Senfsauce")]
    [InlineData("Lachs frisch graved Dillsauce")]
    [InlineData("Forelle gravad Dillsauce")]
    [InlineData("Saibling graved Honig-Senf-Sauce")]
    [InlineData("Forelle graved Dill-Gewürz")]
    [InlineData("Lachs - graved Dillsauce")]
    [InlineData("Lachs – graved Dillsauce")]
    [InlineData("Lachs - graved Dill-Gewürz")]
    [InlineData("Lachs - gravad Senf-Dill-Sauce")]
    [InlineData("Forelle - gravad Dillsauce")]
    [InlineData("Lachs: graved Dillsauce")]
    [InlineData("Lachs; graved Dillsauce")]
    [InlineData("Lachs, graved Dillsauce")]
    [InlineData("Lachs (graved Dillsauce)")]
    [InlineData("Lachs (200 g) graved Dillsauce")]
    [InlineData("Lachs-graved Dillsauce")]
    [InlineData("Nudeln mit frischem Lachs graved Dillsauce")]
    public void CuredFishThatMayBeTheOnlyOne_CountsNextToItsSauce(string name) =>
        Assert.Equal(ToleranceClass.Avoid, Sighi.HistamineOfFish(name)?.Class);

    [Theory]
    [InlineData("Lachs mit graved Dillsauce", "Lachs mit Gravlax-Dillsauce")]
    [InlineData("Lachs mit einer graved Dillsauce", "Lachs mit einer Gravlax-Dillsauce")]
    [InlineData("Lachs mit frischem Graved Gewürz", "Lachs mit frischem Gravad-Gewürz")]
    [InlineData("Lachs in frischer graved Gewürzmischung", "Lachs in frischer Gravad-Gewürzmischung")]
    [InlineData("Lachs mit viel graved Gewürz", "Lachs mit viel Gravad-Gewürz")]
    [InlineData("Lachs mit 2 EL graved Dillsauce", "Lachs mit 2 EL Gravlax-Dillsauce")]
    public void SauceNamedOnlyGraved_DoesNotCureTheFishInFront(string name, string sauce) =>
        Assert.Equal(Sighi.HistamineOfFish(sauce)?.Class, Sighi.HistamineOfFish(name)?.Class);

    [Theory]
    [InlineData("Auberginen-Gravlax")]
    [InlineData("Karotten-Gravlax")]
    [InlineData("Möhrengravlax")]
    [InlineData("Rübli-Gravlax")]
    public void VegetableCuredLikeSalmon_LeavesItsHistamineOpen(string name) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(name, name));

    [Theory]
    [InlineData("Karotten-Gravlax - Senf")]
    [InlineData("Karotten-Gravlax mit Makrele")]
    [InlineData("Auberginen-Gravlax - Senf")]
    [InlineData("Auberginen-Gravlax mit Makrele")]
    public void PlantCuredLikeSalmon_DoesNotHideTheWarningOfTheRest(string name) =>
        Assert.Equal(ToleranceClass.Avoid, Histamine(name).Class);

    [Theory]
    [InlineData("ungebeizter Lachs")]
    [InlineData("ungebeizte Forelle")]
    public void FishThatIsNotCured_IsNotRatedAsCured(string name) =>
        Assert.NotEqual(ToleranceClass.Avoid, Histamine(name).Class);

    [Theory]
    [InlineData("Senfsauce")]
    [InlineData("Senfsoße")]
    [InlineData("Honig-Senf-Sauce")]
    [InlineData("Senfdressing")]
    [InlineData("Gravlaxsauce")]
    [InlineData("Graved-Lachs-Sauce")]
    [InlineData("Gravlax-Senfsauce")]
    [InlineData("Senfsauce für Gravlax")]
    public void MustardSauce_IsRatedLikeMustard(string name)
    {
        Assert.Equal(ToleranceClass.Avoid, Histamine(name).Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(name, name));
    }

    [Theory]
    [InlineData("Dillsauce")]
    [InlineData("Senfkohl")]
    [InlineData("Senfkohlsauce")]
    [InlineData("Senfkohl-Dip")]
    [InlineData("Senfspinat Creme")]
    [InlineData("Senfblätter-Sauce")]
    [InlineData("Senffreie Sauce")]
    [InlineData("Senffreies Dressing")]
    public void OtherSaucesAndPlants_DoNotTakeTheRatingOfMustard(string name) =>
        Assert.NotEqual(ToleranceClass.Avoid, Kb.LookupProfile(name, name)?.Histamine.Class);

    [Theory]
    [InlineData("Senfkohl mit Senfsauce")]
    [InlineData("Senf-Senfkohlsauce")]
    [InlineData("Senf und senffreie Sauce")]
    [InlineData("Senf-Spinat-Sauce")]
    [InlineData("Senf-Kohl-Sauce")]
    [InlineData("Senf-Kohlrabi-Sauce")]
    [InlineData("Senf-Kohlrabi-Dip")]
    [InlineData("Senf-Blattsalat-Dressing")]
    [InlineData("Senf-Blattspinat-Sauce")]
    [InlineData("Senfkohlrabi-Sauce")]
    [InlineData("Senfblätterteig-Sauce")]
    public void MustardNextToMustardGreensOrASauceWithout_KeepsItsRating(string name) =>
        Assert.Equal(ToleranceClass.Avoid, Histamine(name).Class);

    /// <summary>The parser drops this mustard from the name, so only the line still tells of it.</summary>
    [Theory]
    [InlineData("senfkohlsauce", "200 g Senfkohlsauce (mit Senf)")]
    [InlineData("senfspinat-dip", "Senfspinat-Dip (mit Senf)")]
    [InlineData("senfkohl-dressing", "Senfkohl-Dressing (Senf, Essig)")]
    [InlineData("senfblättersauce", "Senfblättersauce (enthält Senf)")]
    [InlineData("senfkohlsauce", "200 g Senfkohlsauce, mit Dijonsenf")]
    [InlineData("senfkohlsauce", "Senfkohlsauce zum Braten und Senf")]
    [InlineData("senfkohlsauce", "Senfkohlsauce zum Teil mit Senf")]
    [InlineData("senfkohlsauce", "Senfkohlsauce zum Beispiel mit Senf")]
    [InlineData("senfkohlsauce", "Senfkohlsauce zur Hälfte mit Senf")]
    [InlineData("senfkohlsauce und reis", "Senfkohlsauce und Reis (mit Senf)")]
    public void MustardOnlyTheLineNames_KeepsItsRating(string name, string line) =>
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(name, line)?.Histamine.Class);

    [Theory]
    [InlineData("Senfkohlsauce (ohne Senf)")]
    [InlineData("Senfkohlsauce (mit Senfkohl)")]
    [InlineData("Senfkohlsauce zum Braten und Grillen")]
    public void MustardGreensAlone_StayOpenWhateverTheLineAdds(string line) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf("senfkohlsauce", line));

    [Theory]
    [InlineData("Lachs gewürzt und gesalzene Butter", "Lachs und Butter")]
    [InlineData("Lachs mit Pfeffer gewürzt und gesalzene Butter", "Lachs und Butter")]
    [InlineData("Lachs gewürzte und gesalzene Butter", "Lachs und Butter")]
    [InlineData("Lachs gepfefferter und gesalzene Butter", "Lachs und Butter")]
    [InlineData("Forelle gepfeffert & gesalzene Mandeln", "Forelle und Mandeln")]
    [InlineData("Tofu gewürzt und gesalzene Butter", "Tofu und Butter")]
    [InlineData("Garnelen gewürzt und gesalzene Butter", "Garnelen und Butter")]
    [InlineData("Lachs mit gewürzter und gesalzener Butter", "Lachs und Butter")]
    [InlineData("Kabeljau zu gewürzten und gesalzenen Kartoffeln", "Kabeljau und Kartoffeln")]
    [InlineData("Forelle mit gewürztem und gesalzenem Lachs", "Forelle und Lachs")]
    [InlineData("Tintenfisch mit gewürzter und gesalzener Butter", "Tintenfisch und Butter")]
    public void SeasonedFoodBesideASaltedOne_KeepsItsRatingAndItsGap(string name, string plain)
    {
        Assert.Equal(Kb.LookupProfile(plain, plain)?.Histamine.Class, Kb.LookupProfile(name, name)?.Histamine.Class);
        Assert.Equal(Kb.GapOf(plain, plain), Kb.GapOf(name, name));
    }

    [Fact]
    public void SauceForCuredFish_KeepsTheFishItIsMadeOf() =>
        Assert.Equal(ToleranceClass.Avoid, Histamine("Sardellensauce für Gravlax").Class);

    [Theory]
    [InlineData("Fischbrühe")]
    [InlineData("Fischbouillon")]
    [InlineData("Fischfond")]
    [InlineData("Fischfumet")]
    public void FishStock_TakesTheBrothEntry_NotFreshFish(string name)
    {
        var histamine = Histamine(name);
        Assert.Equal(ToleranceClass.Avoid, histamine.Class);
        Assert.False(histamine.FreshnessDependent);
    }

    [Fact]
    public void FishStock_WithoutABrothEntry_IsNotRatedAsFreshFish()
    {
        var withoutBroth = SighiProfileRepository.LoadFromJsonStrings(
            """[{ "name": "Frischfisch (Ladenregal)", "canonical_name": "frischfisch ladenregal", "category": "Fish", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true }]""",
            LactoseFixtureJson);
        Assert.Null(withoutBroth.HistamineOfFish("Fischfond"));
        Assert.NotNull(withoutBroth.HistamineOfFish("Fischfilet"));
    }

    [Theory]
    [InlineData("Fischkonserve")]
    [InlineData("Lachs aus der Dose")]
    [InlineData("Heringe in Essig")]
    [InlineData("Lachs sauer eingelegt")]
    public void CannedAndPickledFish_TakeTheirGenericEntry(string name)
    {
        var histamine = Histamine(name);
        Assert.Equal(ToleranceClass.Avoid, histamine.Class);
        Assert.False(histamine.FreshnessDependent);
    }

    [Theory]
    [InlineData("forelle", "1 Dose Forelle")]
    [InlineData("forelle", "1 Büchse Forelle")]
    [InlineData("forelle", "1 Glas Forelle")]
    [InlineData("forelle", "1 Gl. Forelle")]
    [InlineData("forelle", "1 Dose (150 g) Forelle")]
    [InlineData("forelle", "1 Dose, ca. 150 g, Forelle")]
    [InlineData("forelle", "2 Dosen à 150 g Forelle")]
    [InlineData("forelle", "Forelle (Dose)")]
    [InlineData("forelle", "Forelle (400-g-Dose)")]
    [InlineData("forelle", "Forelle (1 kleine Dose, abgetropft)")]
    [InlineData("forelle", "Forelle, abgetropft, aus der Dose")]
    [InlineData("forelle", "Forelle (tiefgekühlt oder Dose)")]
    [InlineData("forelle", "Dose: Forelle")]
    [InlineData("-forelle", "Dosen-Forelle")]
    [InlineData("rosa forelle", "1 Dose rosa Forelle")]
    [InlineData("forelle in rapsöl", "Forelle in Rapsöl (Dose)")]
    [InlineData("in rapsöl eingelegte forelle", "1 Dose in Rapsöl eingelegte Forelle")]
    [InlineData("in rapsöl eingelegte forelle", "1 Glas (150 g) in Rapsöl und Kräutern eingelegte Forelle")]
    [InlineData("mit kräutern marinierte forelle", "1 Dose mit Kräutern marinierte Forelle")]
    [InlineData("forelle", "Forelle, 1 Dose in Rapsöl")]
    [InlineData("rapsöl und forelle", "Je 1 Dose Rapsöl (1,5 kg) und Forelle")]
    [InlineData("forelle mit rapsöl", "Forelle mit Rapsöl (Dose)")]
    [InlineData("rapsöl und forelle", "Rapsöl, 1 Dose Forelle")]
    [InlineData("forelle und rapsöl", "Forelle, Rapsöl (je 1 Dose)")]
    [InlineData("forelle aus der büchse", "Forelle aus der Büchse")]
    [InlineData("fischfilet", "1 Dose Fischfilet")]
    [InlineData("loup de mer", "1 Dose Loup de Mer")]
    [InlineData("loup de mer", "Loup de Mer (Dose)")]
    [InlineData("rapsöl und forelle", "Rapsöl, 1 Dose (150 g, abgetropft) Forelle")]
    [InlineData("filet von der forelle", "1 Dose Filet von der Forelle")]
    [InlineData("mit forelle, gehackte petersilie", "1 Dose mit Forelle, gehackte Petersilie")]
    [InlineData("mit forelle und gehackte petersilie", "1 Dose mit Forelle in Rapsöl und gehackte Petersilie")]
    [InlineData("mit filets forelle, gehackte petersilie", "1 Dose mit Filets Forelle, gehackte Petersilie")]
    [InlineData("in stücken forelle, gehackte petersilie", "1 Dose in Stücken Forelle, gehackte Petersilie")]
    [InlineData("im ganzen loup de mer und gehackte petersilie", "1 Dose im Ganzen Loup de Mer und gehackte Petersilie")]
    [InlineData("forelle", "Forelle, 1 Dose in Rapsöl, gehackte Petersilie")]
    [InlineData("forelle", "Forelle, 1 Dose in Rapsöl und gehackte Petersilie")]
    [InlineData("in rapsöl forelle", "1 Dose in Rapsöl Forelle, gehackte Petersilie")]
    [InlineData("in rapsöl haltbar gemachte forelle", "1 Dose in Rapsöl haltbar gemachte Forelle")]
    [InlineData("in rapsöl und gehackten kräutern eingelegte forelle", "1 Dose in Rapsöl und gehackten Kräutern eingelegte Forelle")]
    [InlineData("in rapsöl eingelegte forelle", "1 Dose in Rapsöl/Wasser eingelegte Forelle")]
    [InlineData("forelle", "1 Dose (in Rapsöl) Forelle")]
    [InlineData("forelle", "1 Dose (in Rapsöl und Kräutern eingelegt) Forelle")]
    [InlineData("rapsöl und forelle", "Je 1 Dose Rapsöl, 285 g, und Forelle")]
    [InlineData("rapsöl und forelle", "Je 1 Dose Rapsöl, 285 g, Forelle, 150 g")]
    [InlineData("rapsöl und forelle", "Je 1 kleine Dose Rapsöl - 140 g - und Forelle")]
    [InlineData("rapsöl und forelle", "Je 1 Dose Rapsöl, 1/2 abgetropft, und Forelle")]
    [InlineData("forelle und honig", "Forelle und Honig, je 1 Dose ohne Rapsöl")]
    [InlineData("honig und forelle", "Honig und Forelle (je 1 Dose ohne Rapsöl)")]
    [InlineData("forelle und honig", "Forelle und Honig, je 1 Dose ohne Honig und Rapsöl")]
    [InlineData("forelle und honig", "Forelle und Honig, je 1 Dose aus Rapsöl abgetropft")]
    [InlineData("forelle und honig", "Forelle und Honig aus je 1 Dose Rapsöl")]
    [InlineData("rapsöl und forelle", "Je 1 Dose ohne Honig Rapsöl und Forelle")]
    [InlineData("forelle", "Forelle, 1 Dose ohne Rapsöl")]
    [InlineData("forelle", "1 Dose ohne Rapsöl Forelle")]
    [InlineData("forelle und honig", "Forelle und Honig, je 1 Dose statt Rapsöl")]
    [InlineData("forelle und honig", "Forelle und Honig, je 1 Dose Rapsöl abgegossen")]
    [InlineData("forelle und honig", "Forelle und Honig, je 1 Dose ohne zugesetzten Honig und Rapsöl")]
    [InlineData("forelle und honig", "Forelle und Honig, je 1 Dose ohne Zusatz von Honig und Rapsöl")]
    [InlineData("forelle und honig", "Forelle und Honig, je 1 Dose im eigenen Saft ohne Honig und Rapsöl")]
    [InlineData("forelle und honig", "Forelle und Honig, je 1 Dose (Abtropfgewicht 150 g) ohne Honig und Rapsöl")]
    [InlineData("forelle und honig", "Forelle und Honig, je 1 Dose Rapsöl abgegossen und abgetropft")]
    [InlineData("forelle und honig", "Forelle und Honig, je 1 Dose Rapsöl auffangen, abgetropft")]
    [InlineData("forelle und honig", "Forelle und Honig, je 1 Dose aus dem Rapsöl genommen und abgetropft")]
    [InlineData("forelle und honig", "Forelle und Honig, je 1 Dose von Rapsöl befreit, abgetropft")]
    [InlineData("forelle und honig", "Forelle und Honig, je 1 Dose inklusive Rapsöl und Honig")]
    [InlineData("forelle und honig", "Forelle und Honig, je 1 Dose weder Rapsöl noch Honig und Petersilie")]
    [InlineData("forelle und honig", "Forelle und Honig, je 1 Dose auf Eis und Salat")]
    [InlineData("honig, forelle", "Honig, Forelle (je 1 Dose ohne zugesetzten Honig und Rapsöl)")]
    [InlineData("forelle und honig", "Forelle in Rapsöl und Honig, je 1 Dose Rapsöl abgegossen, abgetropft")]
    [InlineData("forelle und honig", "Forelle (in Rapsöl) und Honig, je 1 Dose Rapsöl abgegossen, abgetropft")]
    [InlineData("forelle und honig", "Forelle mit Petersilie und Honig, je 1 Dose Rapsöl abgegossen, abgetropft")]
    [InlineData("forelle und rapsöl", "Forelle in Rapsöl, je 1 Dose Rapsöl abgegossen, abgetropft")]
    [InlineData("honig und forelle", "Honig (285 g) und Forelle (150 g), je 1 Dose Rapsöl abgegossen, abgetropft")]
    [InlineData("honig und forelle", "Honig, 285 g, und Forelle, 150 g, je 1 Dose Rapsöl abgegossen, abgetropft")]
    [InlineData("honig und forelle", "Honig 285 g, Forelle 150 g, je 1 Dose Rapsöl abgegossen, abgetropft")]
    [InlineData("honig und forelle", "Honig 3 % und Forelle, je 1 Dose Rapsöl abgegossen, abgetropft")]
    [InlineData("forelle und honig", "Forelle mit Honig, je 1 Dose Rapsöl abgegossen, abgetropft")]
    [InlineData("forelle und honig", "Forelle plus Honig, je 1 Dose Rapsöl abgegossen, abgetropft")]
    [InlineData("forelle und honig", "Forelle bzw. Honig, je 1 Dose Rapsöl abgegossen, abgetropft")]
    [InlineData("forelle und honig", "Forelle - Honig, je 1 Dose Rapsöl abgegossen, abgetropft")]
    [InlineData("honig und forelle", "Honig, 285 g. Forelle, je 1 Dose Rapsöl abgegossen, abgetropft")]
    [InlineData("forelle und quarxel", "Forelle und Quarxel, je 1 Dose Rapsöl abgegossen, abgetropft")]
    [InlineData("forelle und honig", "Forelle; Honig; je 1 Dose Rapsöl abgegossen, abgetropft")]
    [InlineData("forelle", "200 g Forelle, 1 Dose à 150 g, je 1 Dose Rapsöl und Honig")]
    [InlineData("forelle", "200 g Forelle, 1 Dose Rapsöl abgegossen, je 1 Dose Honig und Petersilie")]
    [InlineData("forelle", "Je 1 Dose Honig und Petersilie, 200 g Forelle, 1 Dose Rapsöl abgegossen")]
    [InlineData("forelle", "200 g Forelle, 1 Dose ohne zugesetzten Honig, je 1 Dose Rapsöl und Petersilie")]
    [InlineData("forelle und honig", "Forelle und Honig, beides aus der Dose ohne Rapsöl")]
    [InlineData("forelle und honig", "Forelle und Honig, jeweils aus der Dose, ohne Rapsöl und Zucker")]
    [InlineData("forelle", "1 Dose in Rapsöl, Forelle")]
    [InlineData("in rapsöl eingelegte forelle", "1 Dose, in Rapsöl eingelegte Forelle")]
    [InlineData("in nativem rapsöl forelle", "1 dose in nativem rapsöl forelle")]
    [InlineData("rapsöl und forelle", "Je 1 Dose Rapsöl, 285 g ohne Honig, und Forelle")]
    [InlineData("rapsöl und forelle", "Je 1 Dose Rapsöl, 3 % Honig, und Forelle")]
    [InlineData("rapsöl und forelle", "Je 1 Dose Rapsöl, eine kleine, und Forelle")]
    [InlineData("rapsöl und forelle", "Je 1 Dose Rapsöl, eine große und Forelle")]
    [InlineData("rapsöl. forelle", "Je 1 Dose Rapsöl, 285 g. Forelle, 150 g")]
    [InlineData("rapsöl und forelle", "Je 1 Dose Rapsöl, einen Teil Honig, und Forelle")]
    [InlineData("rapsöl und forelle", "Je 1 Dose Rapsöl, frische Petersilie und Forelle")]
    [InlineData("rapsöl und forelle", "Je 1 Dose Rapsöl, 1 - 2 EL Honig und Forelle")]
    [InlineData("döschen forelle", "1 Döschen Forelle")]
    [InlineData("gläschen forelle", "1 Gläschen Forelle")]
    [InlineData("forelle", "Forelle (1 Büchsli)")]
    public void FishInACan_IsReadFromTheRestOfTheLine(string canonical, string raw)
    {
        var histamine = Kb.LookupProfile(canonical, raw)!.Histamine;
        Assert.Equal(ToleranceClass.Avoid, histamine.Class);
        Assert.False(histamine.FreshnessDependent);
    }

    [Theory]
    [InlineData("rapsöl oder forelle", "1 Dose Rapsöl oder Forelle")]
    [InlineData("rapsöl oder forelle", "1 Dose Rapsöl (oder Forelle)")]
    public void ACanOfOneOrTheOther_MayHoldTheFish(string canonical, string raw) =>
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, raw)!.Histamine.Class);

    [Theory]
    [InlineData("forelle", "Forelle (nicht aus der Dose)")]
    [InlineData("forelle", "Forelle, frisch, keine Dose")]
    [InlineData("forelle", "Forelle, frisch statt aus der Dose")]
    [InlineData("forelle", "Forelle für die Dose")]
    [InlineData("forelle", "Forelle, auf 4 Gläser verteilen")]
    [InlineData("forelle", "Forelle, in Gläser geschichtet")]
    [InlineData("rapsöl und forelle", "1 Dose Rapsöl, 200 g Forelle")]
    [InlineData("rapsöl und forelle", "Je 1 Dose Rapsöl und Honig, 200 g Forelle")]
    [InlineData("rapsöl und forelle", "Je 1 Dose Rapsöl und Honig, frische Forelle")]
    [InlineData("rapsöl und forelle", "Je 1 Dose Rapsöl, 285 g, und Honig, 1,5 kg Forelle")]
    [InlineData("rapsöl und forelle", "Je 1 Dose Rapsöl und Honig, 200 g (netto) Forelle")]
    [InlineData("rapsöl und forelle", "Je 1 Dose Rapsöl und Honig, 2 EL Petersilie, 200 g Forelle")]
    [InlineData("forelle und rapsöl", "200 g Forelle, je 1 Dose Rapsöl und Honig ohne Petersilie")]
    [InlineData("forelle", "200 g Forelle, 1 Dose Püree aus Honig")]
    [InlineData("forelle und honig", "200 g forelle, 1 dose in stücken honig")]
    [InlineData("forelle und honig", "200 g forelle, 1 dose in kleinen würfeln honig")]
    [InlineData("mit rapsöl, gewaschene forelle", "1 Dose mit Rapsöl, gewaschene Forelle")]
    [InlineData("mit rapsöl und gewaschene forelle", "1 Dose mit Rapsöl und gewaschene Forelle")]
    [InlineData("in stücken honig, gewaschene forelle", "1 Dose in Stücken Honig, gewaschene Forelle")]
    [InlineData("rapsöl und forelle", "200 g Forelle, 1 Dose (in Rapsöl) Honig")]
    [InlineData("forelle und rapsöl", "200 g Forelle, je 1 Dose Rapsöl und Honig")]
    [InlineData("forelle und rapsöl", "Forelle, je 1 Dose Rapsöl und Honig")]
    [InlineData("honig und forelle", "Honig und 200 g Forelle, je 1 Dose Rapsöl und Petersilie")]
    [InlineData("honig und forelle", "Honig, frische Forelle, je 1 Dose Rapsöl und Petersilie")]
    [InlineData("honig und forelle", "Honig und 1,5 kg Forelle, je 1 Dose Rapsöl und Petersilie")]
    [InlineData("forelle und honig", "200 g Forelle und 1 Dose in Rapsöl eingelegter Honig")]
    [InlineData("rapsöl und forelle", "1 Dose (425 ml) Rapsöl, 200 g Forelle")]
    [InlineData("forelle und rapsöl", "200 g Forelle, 1 Dose Rapsöl")]
    [InlineData("forelle und rapsöl", "Forelle und Rapsöl (Dose)")]
    [InlineData("forelle mit rapsöl", "Forelle mit Rapsöl (Glas)")]
    [InlineData("forelle und rote bete", "200 g Forelle, 1 Glas Rote Bete")]
    [InlineData("forelle und rote bete", "Forelle, Rote Bete (Glas)")]
    [InlineData("forelle mit rote bete", "Forelle mit Rote Bete (Glas)")]
    [InlineData("forelle und pak choi", "200 g Forelle, 1 Dose Pak Choi")]
    [InlineData("forelle und rapsöl", "200 g Forelle, 1 Dose (150 g, abgetropft) Rapsöl")]
    [InlineData("rapsöl oder forelle", "1 Dose Rapsöl oder 200 g Forelle")]
    [InlineData("rapsöl oder frische forelle", "1 Dose Rapsöl oder frische Forelle")]
    [InlineData("forelle", "Forelle (frisch, keine Dosenforelle)")]
    public void FreshFishNextToACan_StaysFresh(string canonical, string raw) =>
        Assert.Equal(ToleranceClass.WellTolerated, Kb.LookupProfile(canonical, raw)!.Histamine.Class);

    [Theory]
    [InlineData("fischölkapseln", "1 Dose Fischölkapseln")]
    [InlineData("karottenlachs", "1 Dose Karottenlachs")]
    public void CanOfSomethingWithoutFishFlesh_IsNoCannedFish(string canonical, string raw) =>
        Assert.NotEqual(ToleranceClass.Avoid, Kb.LookupProfile(canonical, raw)!.Histamine.Class);

    [Fact]
    public void FishFingers_AreFrozenFish() =>
        Assert.Equal(ToleranceClass.WellTolerated, Histamine("Fischstäbchen").Class);

    [Theory]
    [InlineData("Schweinefilet")]
    [InlineData("Rinderfilet")]
    [InlineData("Hähnchenbrustfilet")]
    public void MeatFillets_KeepTheFilletEntry(string name)
    {
        var histamine = Histamine(name);
        Assert.Equal(ToleranceClass.WellTolerated, histamine.Class);
        Assert.True(histamine.FreshnessDependent);
    }

    [Fact]
    public void WithoutFishEntries_FallsBackToTheCompoundHead() =>
        Assert.Null(SighiProfileRepository.LoadFromJsonStrings("[]", LactoseFixtureJson).HistamineOfFish("Lachsfilet"));

    [Fact]
    public void SalmonFillet_IsFineByDefault_ButFlaggedWithoutAssumingFreshness()
    {
        var salmon = new RecipeIngredient("2 Lachsfilets", "Lachsfilet", null, StructuralRole.Defining);
        var scorer = new RecipeScorer(Kb, Kb);
        Assert.Equal(Verdict.Green, scorer.Score([salmon], IntoleranceSettings.Default).Verdict);
        Assert.NotEqual(Verdict.Green, scorer.Score([salmon], IntoleranceSettings.Default with { AssumeFresh = false }).Verdict);
    }
}
