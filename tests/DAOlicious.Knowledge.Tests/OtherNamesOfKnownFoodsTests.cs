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
          { "name": "Geflügel", "canonical_name": "geflügelfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Gelatine", "canonical_name": "gelatine", "category": "Other", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Schweineschmalz", "canonical_name": "schweineschmalz", "category": "FatsOils", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Filet", "canonical_name": "filet", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Dry aged", "canonical_name": "dry aged fleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Geräuchert", "canonical_name": "geräuchertes fleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Konserven", "canonical_name": "fleischkonserven", "category": "MeatEggs", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Zwiebel", "canonical_name": "gemüse allgemein", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Hefe", "canonical_name": "hefe", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Alkohol", "canonical_name": "alkohol", "category": "Other", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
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
    [InlineData("dry aged rindersteak")]
    [InlineData("dry-aged-rindersteak")]
    [InlineData("dry aged rinderfilet")]
    [InlineData("dry aged schweinesteak")]
    [InlineData("gereiftes rindersteak")]
    [InlineData("lang gereiftes rindersteak")]
    [InlineData("gut gereiftes rinderhuftsteak")]
    [InlineData("gereifte rinderhuft")]
    [InlineData("gereiftes rindfleisch")]
    [InlineData("gereiftes kalbssteak")]
    [InlineData("abgehangenes rindersteak")]
    [InlineData("rindersteak dry aged")]
    public void AgedMeat_IsNotRatedAsFresh(string canonical) =>
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, canonical)?.Histamine.Class);

    [Theory]
    [InlineData("reifes rindersteak")]
    [InlineData("gebeiztes rindersteak")]
    [InlineData("aufgewärmtes rinderragout")]
    public void CutWithAnUnknownWordInFront_StaysOpen(string canonical) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, canonical));

    [Theory]
    [InlineData("frisches rindersteak")]
    [InlineData("bio-rindersteak")]
    [InlineData("mageres rinderragout")]
    public void CutWithAHarmlessWordInFront_IsRatedAsFresh(string canonical)
    {
        Assert.Equal(ToleranceClass.WellTolerated, Kb.LookupProfile(canonical, canonical)?.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
    }

    [Theory]
    [InlineData("rinderragout", "Rinderragout (Rotwein)")]
    [InlineData("rinderragout", "Rinderragout (mit Rotwein)")]
    [InlineData("rinderragout oder zucchini", "Rinderragout (mit Rotwein) oder Zucchini")]
    [InlineData("schweinemedaillons", "Schweinemedaillons (Rotwein)")]
    [InlineData("rindergulasch", "Rindergulasch (Rotwein)")]
    [InlineData("quittengelee", "Quittengelee (Rotwein)")]
    [InlineData("rinderragout", "Rinderragout (Rotweinsauce)")]
    [InlineData("rinderragout", "Rinderragout, in Weißwein-Soße")]
    public void WineInTheRestOfTheLine_CountsNextToTheKnownFood(string canonical, string raw) =>
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, raw)?.Histamine.Class);

    [Fact]
    public void WineLeftOut_ChangesNothing() =>
        Assert.Equal(ToleranceClass.WellTolerated, Kb.LookupProfile("rinderragout", "Rinderragout (ohne Rotwein)")?.Histamine.Class);

    [Theory]
    [InlineData("bratfett", true)]
    [InlineData("bratfette", true)]
    [InlineData("brat-fett", true)]
    [InlineData("fritier-fett", true)]
    [InlineData("koch-fett", false)]
    [InlineData("brat fett", true)]
    [InlineData("frittier fett", true)]
    [InlineData("koch fett", false)]
    [InlineData("backfette", false)]
    [InlineData("frittierfette", true)]
    [InlineData("frittierfett", true)]
    [InlineData("backfett", false)]
    public void CookingFat_MayBeAnimalAndForFryingPeanut(string canonical, bool peanut)
    {
        var profile = Kb.LookupProfile(canonical, canonical)!;
        Assert.Equal(FoodTraits.None, profile.Contains);
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Milk | FoodTraits.Meat | FoodTraits.Pork));
        Assert.Equal(peanut, profile.MayContain.HasFlag(FoodTraits.Peanut));
    }

    [Theory]
    [InlineData("rindermedaillons", "Rindermedaillons, dry aged")]
    [InlineData("rindermedaillons", "4 Rindermedaillons (dry-aged)")]
    [InlineData("rindermedaillons", "Rindermedaillons, 21 Tage gereift")]
    [InlineData("bio-rindersteak", "Bio-Rindersteak (gereift)")]
    [InlineData("rindersteak", "Rindersteak (à 200 g), gut abgehangen")]
    [InlineData("rindfleisch", "Rindfleisch, gut abgehangen")]
    [InlineData("schweinemedaillons", "Schweinemedaillons, geräuchert")]
    [InlineData("rinderragout", "Rinderragout (aus der Dose)")]
    [InlineData("rinderragout", "Rinderragout (Dose)")]
    [InlineData("rinderragout", "1 Dose (400 g) Rinderragout")]
    [InlineData("rindersteaks und zwiebeln", "Rindersteaks (gereift) und Zwiebeln")]
    [InlineData("rindermedaillons mit knochen", "Rindermedaillons mit Knochen, dry aged")]
    [InlineData("rinderragout mit knochen", "Rinderragout mit Knochen, gut abgehangen")]
    [InlineData("rindermedaillons ohne fett", "Rindermedaillons ohne Fett, dry aged")]
    [InlineData("rindersteak mit knochen", "Rindersteak mit Knochen, dry aged")]
    [InlineData("rindersteak ohne knochen", "Rindersteak ohne Knochen, dry aged")]
    [InlineData("rinderragout ohne zwiebeln", "Rinderragout ohne Zwiebeln, aus der Dose")]
    public void KeptMeat_IsReadFromTheRestOfTheLine(string canonical, string raw)
    {
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, raw)?.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, raw));
    }

    [Theory]
    [InlineData("rinderragout", "Rinderragout, vom Vortag")]
    [InlineData("mageres rinderragout", "mageres Rinderragout, aufgewärmt")]
    [InlineData("rindersteak", "Rindersteak, gebeizt")]
    [InlineData("rindermedaillons", "Rindermedaillons, mariniert")] // no entry in this list
    [InlineData("schweinefilet", "Schweinefilet, vom Vortag")]
    [InlineData("rehrücken", "Rehrücken, gebeizt")]
    public void KeptMeatWithoutAnEntry_StaysOpen(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, raw));

    [Fact]
    public void KeptMeatWithoutAnEntry_KeepsTheRatingOfTheFreshCut() =>
        Assert.Equal(ToleranceClass.Uncertain, Kb.LookupProfile("schweinefilet", "Schweinefilet, vom Vortag")?.Histamine.Class);

    [Theory]
    [InlineData("rindermedaillons", "Rindermedaillons, schön abgehangen")]
    [InlineData("rindermedaillons", "Rindermedaillons, z. B. dry aged")]
    [InlineData("rindermedaillons", "Rindermedaillons, gewürzt und mariniert")]
    [InlineData("rindermedaillons", "Rindermedaillons, mit Kräutern mariniert")]
    [InlineData("rindermedaillons", "Rindermedaillons, irisch, dry aged")]
    [InlineData("rindermedaillons", "Rindermedaillons, ohne Fett, dry aged")]
    [InlineData("rindermedaillons", "Rindermedaillons, Zwiebeln, dry aged")] // no onion is
    [InlineData("rindermedaillons", "Rindermedaillons, trockengereift")]
    [InlineData("rindermedaillons", "Rindermedaillons, wet aged")]
    [InlineData("rindermedaillons", "Rindermedaillons (gut abgehangenes Fleisch)")]
    [InlineData("rindermedaillons", "Rindermedaillons (dry-aged-Qualität)")]
    [InlineData("rinderragout", "Rinderragout, Schulter, schön abgehangen")]
    [InlineData("rinderragout", "Rinderragout (Rest vom Vortag)")]
    [InlineData("rinderragout", "Rinderragout, am Vortag gekocht")]
    [InlineData("rinderragout", "Rinderragout (eine Dose)")]
    [InlineData("rinderragout", "Rinderragout (400-g-Dose)")]
    [InlineData("rinderragout", "Rinderragout (Dosenware)")]
    [InlineData("rinderragout", "Rinderragout, frisch oder aus der Dose")]
    [InlineData("rindersteak", "Rindersteak (Entrecôte, dry aged)")]
    [InlineData("rindersteak", "Rindersteak, nicht zu lange gereift")]
    [InlineData("rindermedaillons mit zwiebeln", "Rindermedaillons mit Zwiebeln, geräuchert")]
    [InlineData("rindermedaillons mit zwiebeln", "Rindermedaillons mit Zwiebeln, dry aged")]
    [InlineData("rindersteak mit zwiebeln", "Rindersteak mit Zwiebeln, geräuchert")]
    [InlineData("rinderragout mit nudeln", "Rinderragout mit Nudeln, vom Vortag")]
    [InlineData("rinderragout mit nudeln", "Rinderragout mit Nudeln (Dose)")]
    [InlineData("rinderragout und nudeln", "Rinderragout und Nudeln, aus der Dose")]
    [InlineData("rindermedaillons ohne haut und fett", "Rindermedaillons ohne Haut und Fett, dry aged")]
    [InlineData("rindersteak", "Rindersteak, evtl. geräuchert")]
    [InlineData("rindersteak", "Rindersteak, nach Belieben geräuchert")]
    [InlineData("rindersteak", "Rindersteak, frisch oder geräuchert")]
    [InlineData("rindersteak oder zwiebeln", "Rindersteak oder Zwiebeln, geräuchert")]
    [InlineData("rindermedaillons", "Rindermedaillons, in Marinade")]
    [InlineData("rindermedaillons", "Rindermedaillons (mit Marinade)")]
    [InlineData("rindermedaillons", "Rindermedaillons, fertig in Marinade")]
    [InlineData("rindermedaillons", "Rindermedaillons (BBQ-Marinade)")]
    [InlineData("rindermedaillons", "Rindermedaillons, Teriyaki-Marinade")]
    [InlineData("rindermedaillons", "Rindermedaillons, geraucht")]
    [InlineData("rindermedaillons", "Rindermedaillons, gesurt")]
    [InlineData("rindermedaillons", "Rindermedaillons, in Salzlake")]
    [InlineData("rindermedaillons", "Rindermedaillons, in der Marinade")]
    [InlineData("rindermedaillons", "Rindermedaillons, Dry-Aging")]
    [InlineData("rindermedaillons", "Rindermedaillons (dry age)")]
    [InlineData("rindermedaillons", "Rindermedaillons, aus dem Dry Ager")]
    [InlineData("rindermedaillons", "Rindermedaillons, Trockenreifung")]
    [InlineData("rindermedaillons", "Rindermedaillons, 4 Wochen Reifung")]
    [InlineData("rindermedaillons", "Rindermedaillons (Reifezeit 4 Wochen)")]
    [InlineData("rindermedaillons", "Rindermedaillons, aus Reifeschrank")]
    [InlineData("rindermedaillons", "Rindermedaillons, abgehängt")]
    [InlineData("rindermedaillons", "Rindermedaillons, 21 Tage gelagert")]
    [InlineData("rindermedaillons", "Rindermedaillons, gut abgelagert")]
    [InlineData("rindermedaillons", "Rindermedaillons, matured")]
    [InlineData("rindermedaillons", "Rindermedaillons (Räucherware)")]
    [InlineData("rindermedaillons", "Rindermedaillons, aus dem Rauch")]
    [InlineData("rinderragout", "Rinderragout, aus dem Einmachglas")]
    [InlineData("rinderragout", "Rinderragout, im Weckglas")]
    [InlineData("rinderragout", "Rinderragout, eingemacht")]
    [InlineData("rinderragout", "Rinderragout, eingekocht")]
    [InlineData("rinderragout", "Rinderragout, eingeweckt")]
    [InlineData("rinderragout", "Rinderragout (Eingemachtes)")]
    [InlineData("rinderragout", "Rinderragout, haltbar gemacht")]
    [InlineData("rinderragout", "Rinderragout (Reste)")]
    [InlineData("rinderragout", "Rinderragout, Reste vom Sonntag")]
    [InlineData("rinderragout", "Rinderragout (vom Vorabend)")]
    [InlineData("rinderragout", "Rinderragout, gestern gekocht")]
    [InlineData("rinderragout", "Rinderragout (vorgekocht)")]
    [InlineData("rinderragout", "Rinderragout (Fertiggericht)")]
    [InlineData("rinderragout", "Rinderragout, aus der Konservendose")]
    [InlineData("rinderragout", "Rinderragout (Fleischkonserve)")]
    [InlineData("rinderragout", "Rinderragout, Halbkonserve")]
    [InlineData("rinderragout", "Rinderragout (Glaskonserve)")]
    [InlineData("rinderragout", "Rinderragout, im Schraubglas")]
    [InlineData("rinderragout", "Rinderragout, aus dem Vorratsglas")]
    [InlineData("rinderragout", "Rinderragout, in Kräuterbeize")]
    [InlineData("rinderragout", "Rinderragout, übrig geblieben")]
    [InlineData("rinderragout", "Rinderragout, übriggeblieben")]
    [InlineData("rinderragout", "Rinderragout (Überbleibsel)")]
    [InlineData("rinderragout", "Rinderragout, am Tag davor gekocht")]
    [InlineData("rinderragout", "Rinderragout, tags zuvor gekocht")]
    [InlineData("rindersteak", "Rindersteak, aus der Konservendose")]
    [InlineData("rindermedaillons", "Rindermedaillons, in Trockenreife")]
    [InlineData("rindermedaillons", "Rindermedaillons, Nassreife")]
    [InlineData("rindermedaillons", "Rindermedaillons, Reifedauer 28 Tage")]
    [InlineData("rindermedaillons", "Rindermedaillons, Reifegrad 4 Wochen")]
    [InlineData("rindermedaillons", "Rindermedaillons, dryager")]
    [InlineData("rindermedaillons", "Rindermedaillons, in Pökelsalz")]
    [InlineData("rindermedaillons", "Rindermedaillons, Pökelware")]
    public void KeptMeatInWordsNobodyListed_StaysOpenWithItsRating(string canonical, string raw)
    {
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, raw));
        Assert.Equal(ToleranceClass.WellTolerated, Kb.LookupProfile(canonical, raw)?.Histamine.Class);
    }

    [Theory]
    [InlineData("-rinderragout", "Dosen-Rinderragout")]
    [InlineData("-rindermedaillons", "Dosen-Rindermedaillons")]
    [InlineData("-schweinemedaillons", "Dosen-Schweinemedaillons")]
    [InlineData("-hähnchenragout", "Dosen-Hähnchenragout")]
    [InlineData("-wildhase", "Dosen-Wildhase")]
    [InlineData("-rinderragout", "Glas-Rinderragout")]
    [InlineData("-rindergulasch", "Dosen-Rindergulasch")]
    [InlineData("-rinderragout mit nudeln", "Dosen-Rinderragout mit Nudeln")]
    public void StateJoinedToTheName_StaysOpen(string canonical, string raw) => AssertRatedButOpen(canonical, raw);

    [Theory]
    [InlineData("rinderragout", "Rinderragout (Dosenfleisch)")]
    [InlineData("rinderragout", "Rinderragout (Dosen-Rindfleisch)")]
    [InlineData("rinderragout und -rindfleisch", "Rinderragout, Dosen-Rindfleisch")]
    [InlineData("rinderragout", "Rinderragout (Räucherfleisch)")]
    [InlineData("rinderragout", "Rinderragout (Pökelfleisch)")]
    [InlineData("rinderragout", "Rinderragout (Trockenfleisch)")]
    [InlineData("rinderragout", "Rinderragout (Selch-Rind)")]
    [InlineData("rindermedaillons", "Rindermedaillons (Dry-Aged-Beef)")]
    [InlineData("rindermedaillons", "Rindermedaillons (Dry-Aged-Rind)")]
    [InlineData("rindermedaillons", "Rindermedaillons (Dry-Aged-Fleisch)")]
    [InlineData("hähnchenragout", "Hähnchenragout (Dosenhuhn)")]
    [InlineData("wildhase", "Wildhase (Dosenfleisch)")]
    [InlineData("rindersteak", "Rindersteak (Dry-Aged-Beef)")]
    public void StateJoinedToAMeatWordBehindTheName_StaysOpen(string canonical, string raw) => AssertRatedButOpen(canonical, raw);

    [Theory]
    [InlineData("rindermedaillons", "Rindermedaillons (Beef, dry aged)")]
    [InlineData("rindermedaillons", "Rindermedaillons, Beef, dry aged")]
    [InlineData("hähnchenragout", "Hähnchenragout (Huhn aus der Dose)")]
    [InlineData("hähnchenragout", "Hähnchenragout (Geflügel aus der Dose)")]
    [InlineData("hähnchenragout", "Hähnchenragout, Geflügel geräuchert")]
    [InlineData("putenragout", "Putenragout (Truthahn, geräuchert)")]
    [InlineData("putenragout", "Putenragout, Truthahn geräuchert")]
    [InlineData("putenragout", "Putenragout (vom Geflügel, mariniert)")]
    [InlineData("rehragout", "Rehragout (Wildfleisch aus der Dose)")]
    public void StateOfTheSameMeatUnderAnotherName_StaysOpen(string canonical, string raw) => AssertRatedButOpen(canonical, raw);

    private static void AssertRatedButOpen(string canonical, string raw)
    {
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, raw));
        Assert.True(Kb.LookupProfile(canonical, raw)?.Histamine.Class is ToleranceClass.WellTolerated or ToleranceClass.Uncertain);
    }

    [Theory]
    [InlineData("gelatine", "Gelatine, in Wasser eingelegt")]
    [InlineData("schweineschmalz", "1 Glas Schweineschmalz")]
    public void FoodFromAnAnimalThatIsNoMeat_HasNoState(string canonical, string raw)
    {
        Assert.Equal(ToleranceClass.Uncertain, Kb.LookupProfile(canonical, raw)?.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, raw));
    }

    [Theory]
    [InlineData("Rindersteak, gereifter Käse")]
    [InlineData("Rindersteak, Lachs, geräuchert")]
    [InlineData("Rindersteak, Sardellen (Dose)")]
    [InlineData("Rindersteak, 1 Dose Tomaten")]
    [InlineData("Rindersteak, nicht gereift")]
    [InlineData("Rindersteak, nicht geräuchert oder gepökelt")]
    [InlineData("Rindersteak, ungeräuchert")]
    [InlineData("Rindersteak, gereifter, würziger Käse")]
    [InlineData("Rindersteak, 1 Dose (400 g) Tomaten")]
    [InlineData("Rindersteak, Dosentomaten")]
    [InlineData("Rindersteak, Räucherspeck")]
    [InlineData("Rindersteak (Räucherspeck)")]
    [InlineData("Rindersteak, Hähnchen, geräuchert")]
    [InlineData("Rindersteak (Dosentomaten)")]
    [InlineData("Rindersteak (kein Dosenfleisch)")]
    [InlineData("Rindersteak und Paprika (Glas)")]
    [InlineData("Rindersteak, Tomaten aus der Dose")]
    [InlineData("Rindersteak, gewaschen und getrocknet")]
    [InlineData("Rindersteak, in Streifen geschnitten")]
    [InlineData("Rindersteak, gewaschen, getrocknet")]
    [InlineData("Rindersteak, kalt abgespült, getrocknet")]
    [InlineData("Rindersteak, mit Küchenrolle getrocknet")]
    [InlineData("Rindersteak, 100 g Tomatenmark (Dose)")]
    [InlineData("Rindersteak, 200 g Zwiebeln, mariniert")]
    [InlineData("Rindersteak, 200 g Nudeln, vom Vortag")]
    [InlineData("Rindersteak ohne Marinade")]
    [InlineData("Rindersteak (Rest einfrieren)")]
    [InlineData("Rindersteak, gebraucht")]
    [InlineData("Rindersteak, beste Qualität")]
    [InlineData("Rindersteak, Tomatendose")]
    [InlineData("Rindersteak, Gurkenglas")]
    [InlineData("Rindersteak, 1 Konservendose Tomaten")]
    [InlineData("Rindersteak, Mais (Konservendose)")]
    [InlineData("Rindersteak, 1 Wasserglas Wasser")]
    [InlineData("Rindersteak, in Streifen")]
    [InlineData("Rindersteak, vollreife Tomaten")]
    [InlineData("Rindersteak, übriges Olivenöl")]
    [InlineData("Rindersteak, ungepökelt")]
    [InlineData("Rindersteak, 1 Stunde zuvor aus dem Kühlschrank nehmen")]
    public void StateOfAnotherFood_IsNotTheMeats(string raw)
    {
        Assert.Equal(ToleranceClass.WellTolerated, Kb.LookupProfile("rindersteak", raw)?.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf("rindersteak", raw));
    }

    /// <summary>
    /// A food behind "mit" is rated next to the meat. The fixture has no smoked ham or pickled onions, so they leave the
    /// line open, exactly as they do next to a food that has no states at all.
    /// </summary>
    [Theory]
    [InlineData("(mit Räucherspeck)")]
    [InlineData("(mit geräuchertem Schinken)")]
    [InlineData(", mit eingelegten Zwiebeln")]
    public void StateOfAnUnratedFoodBehindMit_LeavesOnlyThatFoodOpen(string rest)
    {
        Assert.Equal(ToleranceClass.WellTolerated, Kb.LookupProfile("rindersteak", $"Rindersteak {rest}")?.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf("nudel", "Nudeln"));
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf("nudel", $"Nudeln {rest}"));
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf("rindersteak", $"Rindersteak {rest}"));
    }

    [Theory]
    [InlineData("rinderragout und zwiebeln", "Rinderragout und Zwiebeln (Rotwein)")]
    [InlineData("rinderragout und zwiebeln", "Rinderragout (mit Rotwein) und Zwiebeln")]
    [InlineData("rinderragout und zwiebeln", "Rinderragout, Zwiebeln (Rotwein)")]
    [InlineData("rindergulasch und zwiebeln", "Rindergulasch und Zwiebeln (etwas Rotwein)")]
    public void WineInTheRestOfAJoinedLine_Counts(string canonical, string raw) =>
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, raw)?.Histamine.Class);

    [Theory]
    [InlineData("hefe", "Hefe (Bierhefe)")]
    [InlineData("hefeflocken", "Hefeflocken (Bierhefe)")]
    [InlineData("zwiebel", "Zwiebel (kein Wein)")]
    [InlineData("zwiebel", "Zwiebel (nicht in Alkohol)")]
    [InlineData("zwiebel", "Zwiebel (1 Bierglas voll)")]
    [InlineData("zwiebel", "Zwiebel (für Bierteig)")]
    [InlineData("zwiebel", "Zwiebel (für den Rotwein)")]
    [InlineData("zwiebel", "Zwiebel (für die Rotweinsauce)")]
    [InlineData("rinderfilet", "Rinderfilet (passt zu Rotwein)")]
    public void WordThatOnlyBorrowsADrink_IsNoWine(string canonical, string raw) =>
        Assert.Equal(ToleranceClass.WellTolerated, Kb.LookupProfile(canonical, raw)?.Histamine.Class);

    [Theory]
    [InlineData("veganes hirschfilet")]
    [InlineData("vegetarisches hirschfilet")]
    [InlineData("seitan-schweinefilet")]
    public void PlantVersionOfACut_IsNotRatedByTheAnimal(string canonical) =>
        Assert.Equal(ToleranceClass.WellTolerated, Kb.LookupProfile(canonical, canonical)?.Histamine.Class);

    [Theory]
    [InlineData("wildganseier")]
    [InlineData("wildgänseeier")]
    [InlineData("wildtaubeneier")]
    [InlineData("wildgansei")]
    [InlineData("wildgans-eier")]
    [InlineData("wildtauben eier")]
    [InlineData("eier von der wildgans")]
    [InlineData("ei einer wildtaube")]
    public void EggsOfWildBirds_AreEggsAndNoMeat(string canonical) =>
        Assert.Equal(FoodTraits.Egg, Kb.LookupProfile(canonical, canonical)!.Contains);

    [Theory]
    [InlineData("wildganspastete")]
    [InlineData("pastete von der wildgans")]
    [InlineData("pastete vom wildhasen")]
    [InlineData("wildgans-pastete")]
    [InlineData("wildhasen pastete")]
    [InlineData("wildhasenterrine")]
    [InlineData("wildgansrillettes")]
    [InlineData("wildhasensuppe")]
    [InlineData("wildgans-eintopf")]
    [InlineData("wildganseintopf")]
    [InlineData("wildtaubeneintopf")]
    [InlineData("wildhasenpfeffer")]
    [InlineData("wildhasen-pfeffer")]
    [InlineData("wildganseis")]
    public void OtherFoodNamedAfterAWildBird_KeepsItsAllergensOpen(string canonical) =>
        Assert.True(Kb.GapOf(canonical, canonical) is KnowledgeGap.Allergens or KnowledgeGap.Unknown);

    [Theory]
    [InlineData("wildhasen")]
    [InlineData("wildhasenkeule")]
    [InlineData("wildhasen-ragout")]
    [InlineData("wildgansbrust")]
    public void WildAnimalAndItsCuts_AreChecked(string canonical) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));

    [Theory]
    [InlineData("wildhasenblanquette", "Wildhasenblanquette")]
    [InlineData("wildhasen-blanquette", "Wildhasen-Blanquette")]
    [InlineData("wildgans blanquette", "Wildgans Blanquette")]
    [InlineData("blanquette vom wildhasen", "Blanquette vom Wildhasen")]
    [InlineData("blanquette von der wildtaube", "Blanquette von der Wildtaube")]
    [InlineData("blanquette mit wildhase", "Blanquette mit Wildhase")]
    [InlineData("wildhase mit blanquette", "Wildhase mit Blanquette")]
    [InlineData("wildhase", "Wildhase (Blanquette)")]
    [InlineData("wildhase", "Wildhase, als Blanquette")]
    [InlineData("salat mit wildgans", "Salat mit Wildgans")]
    [InlineData("gefüllte wildgans", "Gefüllte Wildgans")]
    [InlineData("wildtaube", "Wildtaube, gefüllt")]
    [InlineData("wildhase mit füllung", "Wildhase mit Füllung")]
    public void DishOfAWildAnimalNobodyListed_KeepsItsAllergensOpen(string canonical, string raw) =>
        Assert.True(Kb.GapOf(canonical, raw) is KnowledgeGap.Allergens or KnowledgeGap.Unknown);

    [Theory]
    [InlineData("wildhase", "1 Wildhase (ca. 1,5 kg), vom Metzger in 8 Teile zerlegt")]
    [InlineData("küchenfertige wildgans", "1 küchenfertige Wildgans")]
    [InlineData("keulen vom wildhasen", "4 Keulen vom Wildhasen")]
    [InlineData("wildhasen-keulen", "4 Wildhasen-Keulen, geschmort")]
    [InlineData("wildgans mit rotkohl", "Wildgans mit Rotkohl")]
    [InlineData("wildhase", "Wildhase, Zwiebeln, Salz")]
    public void WildAnimalWithHarmlessWordsOrACheckedFood_HasItsAllergensChecked(string canonical, string raw) =>
        Assert.True(Kb.GapOf(canonical, raw) is KnowledgeGap.None or KnowledgeGap.Histamine);

    [Theory]
    [InlineData("dosenwildhase", "Dosenwildhase")]
    [InlineData("dosenfeldhase", "Dosenfeldhase")]
    [InlineData("dosenwildhasenkeule", "Dosenwildhasenkeule")]
    [InlineData("räucherwildgansbrust", "Räucherwildgansbrust")]
    [InlineData("jungwildgans", "Jungwildgans")]
    [InlineData("hausringeltaube", "Hausringeltaube")]
    [InlineData("wildhase", "Wildhase, Räucherwildhase")]
    public void WildAnimalJoinedToHowItIsKeptOrSold_HasItsAllergensChecked(string canonical, string raw) =>
        Assert.True(Kb.GapOf(canonical, raw) is KnowledgeGap.None or KnowledgeGap.Histamine);

    [Theory]
    [InlineData("maiswildgans", "Maiswildgans")]
    [InlineData("edelwildgans-topf", "Edelwildgans-Topf")]
    [InlineData("salat mit jungwildgans", "Salat mit Jungwildgans")]
    [InlineData("rotkohl mit jungwildgans", "Rotkohl mit Jungwildgans")]
    [InlineData("jungwildtaube mit blanquette", "Jungwildtaube mit Blanquette")]
    public void DishOfAWildAnimalInsideAWord_KeepsItsAllergensOpen(string canonical, string raw) =>
        Assert.True(Kb.GapOf(canonical, raw) is KnowledgeGap.Allergens or KnowledgeGap.Unknown);

    [Theory]
    [InlineData("Rinderragout (Räucherrind)")]
    [InlineData("Rinderragout, Räucherrind")]
    [InlineData("Rinderragout (Pökelrind)")]
    [InlineData("Rinderragout, Pökelrind")]
    [InlineData("Rinderragout (Corned Beef)")]
    [InlineData("Rinderragout (Corned-Beef)")]
    public void KeptMeatOfTheSameAnimalInOneWord_LeavesTheHistamineOpen(string raw) =>
        Assert.True(Kb.GapOf("rinderragout", raw) is KnowledgeGap.Histamine or KnowledgeGap.Unknown);

    [Fact]
    public void StewOfAWildBird_HoldsNoEgg() =>
        Assert.Equal(FoodTraits.Meat, Kb.LookupProfile("wildganseintopf", "Wildganseintopf")!.Contains);

    [Fact]
    public void ArticleBehindAWildBird_IsNoEgg() =>
        Assert.Equal(FoodTraits.Meat, Kb.LookupProfile("wildgans ein stück", "1 Wildgans ein Stück")!.Contains);

    [Theory]
    [InlineData("wildgansleberwurst")]
    [InlineData("wildgans-leberwurst")]
    [InlineData("wildhasensalami")]
    public void SausageOfAWildAnimal_MayHoldPork(string canonical) =>
        Assert.True(Kb.LookupProfile(canonical, canonical)!.MayContain.HasFlag(FoodTraits.Pork));

    [Theory]
    [InlineData("frittieröl")]
    [InlineData("fritieröl")]
    [InlineData("frittier-öl")]
    [InlineData("frittieröle")]
    public void FryingOil_MayBePeanutOil(string canonical)
    {
        Assert.True(Kb.LookupProfile(canonical, canonical)!.MayContain.HasFlag(FoodTraits.Peanut));
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
    }

    [Theory]
    [InlineData("frittieröl", "Frittieröl (Rapsöl)")]
    [InlineData("frittieröl", "Frittieröl, z. B. Sonnenblumenöl")]
    [InlineData("frittieröl", "Frittieröl (z. B. Rapsöl oder Sonnenblumenöl)")]
    [InlineData("bratfett", "Bratfett (Rapsöl)")]
    [InlineData("frittier-fett", "Frittier-Fett (Kokosfett)")]
    public void PlantOilNamedNextToACookingFat_SettlesWhatItMayHold(string canonical, string raw)
    {
        Assert.Equal(FoodTraits.None, Kb.LookupProfile(canonical, raw)!.MayContain);
        Assert.Empty(Kb.FindAll(canonical, raw, CookingContext.Any));
    }

    [Theory]
    [InlineData("frittieröl", "Frittieröl (Pflanzenöl)")]
    [InlineData("frittieröl", "Frittieröl (kein Rapsöl)")]
    [InlineData("frittieröl", "Frittieröl (nicht Rapsöl)")]
    [InlineData("frittieröl", "Frittieröl (Rapsöl oder ein anderes)")]
    [InlineData("bratfett", "Bratfett, Rapsöl")]
    public void OilThatSettlesNothing_LeavesThePeanut(string canonical, string raw) =>
        Assert.True(Kb.LookupProfile(canonical, raw)!.MayContain.HasFlag(FoodTraits.Peanut));

    [Fact]
    public void PeanutOilNamedNextToACookingFat_Counts() =>
        Assert.True(Kb.LookupProfile("frittieröl", "Frittieröl (Rapsöl oder Erdnussöl)")!.Contains.HasFlag(FoodTraits.Peanut));

    [Fact]
    public void WineSauce_HoldsAlcoholAndLeavesItsOtherAllergensOpen()
    {
        Assert.True(Kb.LookupProfile("rotweinsauce", "Rotweinsauce")!.Contains.HasFlag(FoodTraits.Alcohol));
        Assert.Equal(KnowledgeGap.Allergens, Kb.GapOf("rotweinsauce", "Rotweinsauce"));
        Assert.False(Kb.LookupProfile("schweinsauce", "Schweinsauce")!.Contains.HasFlag(FoodTraits.Alcohol));
    }
}
