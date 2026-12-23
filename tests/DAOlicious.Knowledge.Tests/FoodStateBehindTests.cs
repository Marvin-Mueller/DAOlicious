using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// "Kichererbsen aus dem Glas" and "Pilze getrocknet" are rated like "1 Glas Kichererbsen" and
/// "getrocknete Pilze", and meat by how it is kept, wherever that stands.
/// </summary>
public partial class FoodStateBehindTests
{
    private const string SighiFixture = """
        [
          { "name": "Tomate", "canonical_name": "tomate", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Gurke", "canonical_name": "gurke", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Essiggurke", "canonical_name": "essiggurke", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Artischocke", "canonical_name": "artischocke", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Knoblauch", "canonical_name": "knoblauch", "category": "VegetablesMushrooms", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Zucchini", "canonical_name": "zucchini", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Pflanzenöl", "canonical_name": "pflanzenöl", "category": "FatsOils", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Mandel", "canonical_name": "mandel", "category": "FruitsNutsSeeds", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Speck", "canonical_name": "speck", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Rindfleisch (frisch)", "canonical_name": "rindfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Schnitzel", "canonical_name": "schnitzel", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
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
    [InlineData("erdnüsse geröstet gesalzen", "geröstete erdnüsse")] // salt behind the name is seasoning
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
    [InlineData("peperoni aus einem grossen glas")]
    [InlineData("artischocken vom glas")]
    [InlineData("rotkohl aus dem glas")]
    [InlineData("rotkohl aus der dose")]
    [InlineData("radieschen aus dem glas")]
    [InlineData("blumenkohl aus dem glas")]
    [InlineData("tomaten mit gurken aus dem glas")] // the last word alone would hide the tomatoes
    public void Parts_KeepOtherNamesWhole(string canonical) =>
        Assert.Empty(FoodInMedium.Parts(canonical));

    [Theory]
    [InlineData("kartoffeln in der schale gekocht", "kartoffeln")]
    [InlineData("pouletbrust in streifen gebraten", "pouletbrust")]
    [InlineData("kartoffeln in würfeln geröstet", "kartoffeln")]
    public void Parts_ReadNoStateInFrontOfACut(string canonical, string food) =>
        Assert.Equal([food], FoodInMedium.Parts(canonical));

    [Theory]
    [InlineData("salami gebraten und frisch gehackte petersilie", "salami gebraten und frisch gehackte petersilie")]
    [InlineData("tomaten gekocht und frisch gehacktes basilikum", "tomaten gekocht und frisch gehacktes basilikum")]
    [InlineData("mandeln geröstet und gesalzen", "mandeln geröstet gesalzen")]
    [InlineData("mandeln geröstet und gesalzen aus dem glas", "mandeln geröstet gesalzen aus dem glas")]
    [InlineData("mandeln geröstet und gesalzen und tomaten", "mandeln geröstet gesalzen und tomaten")]
    public void JoinedStates_LeaveASecondFoodAlone(string canonical, string expected) =>
        Assert.Equal(expected, FoodInMedium.WithoutJoinedStates(canonical));

    [Theory]
    [InlineData("tomaten aus der dose", ToleranceClass.Avoid)]
    [InlineData("tomaten getrocknet", ToleranceClass.Avoid)]
    [InlineData("tomaten aus dem glas in öl", ToleranceClass.Avoid)]
    [InlineData("gurken aus dem glas", ToleranceClass.Avoid)] // pickled
    [InlineData("gurken im glas", ToleranceClass.Avoid)]
    [InlineData("gurken in scheiben aus dem glas", ToleranceClass.Avoid)]
    [InlineData("gurken in lake aus der dose", ToleranceClass.Avoid)]
    [InlineData("gurken aus einem grossen glas", ToleranceClass.Avoid)]
    [InlineData("gurken vom glas", ToleranceClass.Avoid)]
    [InlineData("gurken in einem grossen glas", ToleranceClass.Avoid)]
    [InlineData("gurken im glas ohne zucker", ToleranceClass.Avoid)]
    [InlineData("gurken in tomaten getrocknet", ToleranceClass.Avoid)] // a state behind the medium hides none
    [InlineData("gurken in tomaten tk", ToleranceClass.Avoid)]
    [InlineData("tomaten gekocht und frisch gehackte gurken", ToleranceClass.Avoid)]
    [InlineData("gurken tk", ToleranceClass.WellTolerated)]
    [InlineData("mandeln geröstet und gesalzen", ToleranceClass.Uncertain)]
    [InlineData("mandeln geröstet und in streifen geschnitten", ToleranceClass.Uncertain)]
    [InlineData("tomaten gekocht und geschält", ToleranceClass.Avoid)]
    [InlineData("tomaten gekocht und geschält aus der dose", ToleranceClass.Avoid)]
    [InlineData("gurken und tomaten getrocknet", ToleranceClass.Avoid)]
    [InlineData("tomaten aus der dose oder frisch", ToleranceClass.Avoid)]
    [InlineData("gurken getrocknet oder aus der dose", ToleranceClass.Avoid)]
    [InlineData("knoblauch im glas", ToleranceClass.Uncertain)] // flagged fresh, so the jar opens no gap
    [InlineData("knoblauch aus dem glas", ToleranceClass.Uncertain)]
    [InlineData("knoblauch in scheiben aus dem glas", ToleranceClass.Uncertain)]
    [InlineData("knoblauch in öl aus dem glas", ToleranceClass.Uncertain)]
    [InlineData("knoblauch geröstet im glas", ToleranceClass.Uncertain)]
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
    [InlineData("zucchini aus dem glas")]
    [InlineData("marinierte artischocken aus dem glas")]
    [InlineData("artischocken in öl aus grossen gläsern")]
    [InlineData("rindfleisch in artischocken aus dem glas")]
    [InlineData("blubber mit gurken aus dem glas")]
    [InlineData("tomaten mit basilikum aus der dose")]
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
    [InlineData("rindshuft mariniert", ToleranceClass.Avoid)] // a cut that is only known by its animal
    [InlineData("rindfleisch aus der dose", ToleranceClass.Avoid)]
    [InlineData("rindfleisch in der dose", ToleranceClass.Avoid)]
    [InlineData("rindfleisch in dosen", ToleranceClass.Avoid)]
    [InlineData("rindfleisch von der dose", ToleranceClass.Avoid)]
    [InlineData("rindfleisch aus einer großen dose", ToleranceClass.Avoid)]
    [InlineData("rindfleisch in einer gut verschlossenen dose", ToleranceClass.Avoid)]
    [InlineData("rindfleisch in streifen im glas", ToleranceClass.Avoid)]
    [InlineData("rindfleisch tk oder dose", ToleranceClass.Avoid)]
    [InlineData("speck in artischocken aus dem glas", ToleranceClass.Avoid)] // the food in front stays
    [InlineData("speck gebraten und frisch gehackte gurken", ToleranceClass.Avoid)]
    [InlineData("gesalzenes rindfleisch", ToleranceClass.Avoid)]
    [InlineData("rindfleisch gesalzen", ToleranceClass.WellTolerated)] // seasoned, not cured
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
    [InlineData("pouletbrust in petersilie gehackt", ToleranceClass.WellTolerated)]
    [InlineData("rindfleisch in kräutern getrocknet", ToleranceClass.WellTolerated)]
    [InlineData("rindfleisch in kräutern mariniert", ToleranceClass.Avoid)]
    [InlineData("rindfleisch in streifen gehackt", ToleranceClass.Uncertain)]
    [InlineData("rindfleisch in öl getrocknet", ToleranceClass.Avoid)]
    [InlineData("gehacktes mariniertes rindfleisch tk", ToleranceClass.Avoid)]
    [InlineData("rindfleisch gekocht", ToleranceClass.WellTolerated)]
    [InlineData("rindfleisch aus dem kühlregal", ToleranceClass.WellTolerated)]
    [InlineData("pouletbrust", ToleranceClass.WellTolerated)]
    public void Meat_GoesByHowItIsKept(string canonical, ToleranceClass expected) =>
        Assert.Equal(expected, Kb.LookupProfile(canonical, canonical)?.Histamine.Class);

    [Theory]
    [InlineData("nudeln getrocknet in sahne frisch", "Nudeln getrocknet (vegan) in Sahne frisch")]
    [InlineData("pasta gekocht in rahm frisch", "Pasta gekocht (vegan) in Rahm frisch")]
    [InlineData("spinat tk in milch roh", "Spinat TK (vegan) in Milch roh")]
    [InlineData("nudeln geröstet und gesalzen in sahne frisch", "Nudeln geröstet und gesalzen (vegan) in Sahne frisch")]
    [InlineData("nudeln getrocknet und sahne frisch", "Nudeln getrocknet (vegan) und Sahne frisch")]
    [InlineData("nudeln gekocht in sahne frisch", "Nudeln gekocht (laktosefrei) in Sahne frisch")]
    public void Note_OfTheFirstFoodDoesNotClearTheMilkOfTheSecond(string canonical, string line)
    {
        var profile = Kb.LookupProfile(canonical, line);

        Assert.True(profile?.Contains.HasFlag(FoodTraits.Milk));
        Assert.Equal(LactoseLoad.High, profile?.Lactose.Load);
    }

    [Theory]
    [InlineData("speck getrocknet in milch", "Speck getrocknet (vegan) in Milch")]
    [InlineData("speck getrocknet in nudeln", "Speck getrocknet in Nudeln (vegan)")]
    [InlineData("speck in der dose", "Speck (vegan) in der Dose")]
    [InlineData("gurken + speck in der dose", "Gurken (vegan) + Speck in der Dose")]
    public void Note_LeavesNoFoodWithoutItsRating(string canonical, string line) =>
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, line)?.Histamine.Class);

    [Theory]
    [InlineData("wurst im glas und spaghetti in salzwasser", "Wurst im Glas (glutenfrei) und Spaghetti in Salzwasser", FoodTraits.Gluten | FoodTraits.Meat)]
    [InlineData("würstchen im glas und nudeln in salzwasser", "Würstchen im Glas (glutenfrei) und Nudeln in Salzwasser", FoodTraits.Gluten | FoodTraits.Meat)]
    [InlineData("rindfleisch in der dose und nudeln in salzwasser", "Rindfleisch in der Dose (glutenfrei) und Nudeln in Salzwasser", FoodTraits.Gluten | FoodTraits.Meat)]
    [InlineData("poulet in der dose und nudeln", "Poulet in der Dose (glutenfrei) und Nudeln", FoodTraits.Gluten | FoodTraits.Meat)]
    [InlineData("rindfleisch mariniert und nudeln in salzwasser", "Rindfleisch mariniert (glutenfrei) und Nudeln in Salzwasser", FoodTraits.Gluten | FoodTraits.Meat)]
    [InlineData("speck im glas und feta in öl", "Speck im Glas (vegan) und Feta in Öl", FoodTraits.Milk)]
    [InlineData("tofu in würfeln und speck im glas", "Tofu in Würfeln (vegan) und Speck im Glas", FoodTraits.Meat)]
    [InlineData("tofu in wasser und rindfleisch in dosen", "Tofu in Wasser (vegan) und Rindfleisch in Dosen", FoodTraits.Meat)]
    [InlineData("pasta in salzwasser und wurst im glas", "Pasta in Salzwasser (vegan) und Wurst im Glas", FoodTraits.Meat)]
    [InlineData("nudeln im glas ohne zucker und wurst in der dose", "Nudeln (vegan) im Glas ohne Zucker und Wurst in der Dose", FoodTraits.Meat)]
    [InlineData("thunfisch im glas ohne zucker und rindfleisch im glas", "Thunfisch im Glas ohne Zucker und Rindfleisch im Glas", FoodTraits.Fish | FoodTraits.Meat)]
    [InlineData("tofu und speck im glas", "Tofu (vegan) und Speck im Glas", FoodTraits.Meat)]
    public void Note_NextToAKeptMeatClearsOnlyItsOwnFood(string canonical, string line, FoodTraits expected) =>
        Assert.Equal(expected, Kb.LookupProfile(canonical, line)?.Contains & expected);

    /// <summary>
    /// The kept meat behind "mit" is only the last food: the ones in front count too, and their
    /// note clears neither the medium nor the meat.
    /// </summary>
    [Theory]
    [InlineData("nudeln in sojasauce mit mariniertem rindfleisch", "Nudeln (glutenfrei) in Sojasauce mit mariniertem Rindfleisch", FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Meat, LactoseLoad.None)]
    [InlineData("nudeln in sojasauce mit geräuchertem speck", "Nudeln (glutenfrei) in Sojasauce mit geräuchertem Speck", FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Meat, LactoseLoad.None)]
    [InlineData("nudeln in weizenbier mit gehacktem rindfleisch", "Nudeln (glutenfrei) in Weizenbier mit gehacktem Rindfleisch", FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Meat, LactoseLoad.None)]
    [InlineData("tofu in sahnesauce mit gehacktem rindfleisch", "Tofu (vegan) in Sahnesauce mit gehacktem Rindfleisch", FoodTraits.Milk | FoodTraits.Meat, LactoseLoad.High)]
    [InlineData("nudeln in rahmsauce mit geräuchertem speck", "Nudeln (vegan) in Rahmsauce mit geräuchertem Speck", FoodTraits.Milk | FoodTraits.Meat, LactoseLoad.High)]
    [InlineData("nudeln in rahmsauce mit zartem mariniertem rindfleisch", "Nudeln (vegan) in Rahmsauce mit zartem mariniertem Rindfleisch", FoodTraits.Milk | FoodTraits.Meat, LactoseLoad.High)]
    [InlineData("kartoffeln in sahne mit gehacktem rindfleisch", "Kartoffeln (laktosefrei) in Sahne mit gehacktem Rindfleisch", FoodTraits.Milk | FoodTraits.Meat, LactoseLoad.High)]
    [InlineData("kichererbsen in der dose mit mariniertem poulet", "Kichererbsen in der Dose (vegan) mit mariniertem Poulet", FoodTraits.Meat, LactoseLoad.None)]
    [InlineData("nudeln in tomatensauce mit gehacktem rindfleisch", "Nudeln in Tomatensauce (vegan) mit gehacktem Rindfleisch", FoodTraits.Meat, LactoseLoad.None)]
    public void Note_InFrontOfAKeptMeatClearsOnlyItsOwnFood(string canonical, string line, FoodTraits expected, LactoseLoad lactose)
    {
        var profile = Kb.LookupProfile(canonical, line);

        Assert.Equal(expected, profile?.Contains & expected);
        Assert.Equal(lactose, profile?.Lactose.Load);
    }

    [Theory]
    [InlineData("nudeln in tomaten mit gehacktem rindfleisch", "Nudeln in Tomaten mit gehacktem Rindfleisch", ToleranceClass.Avoid)] // the tomatoes
    [InlineData("nudeln in tomaten mit gehacktem rindfleisch", "Nudeln in Tomaten (vegan) mit gehacktem Rindfleisch", ToleranceClass.Avoid)]
    [InlineData("nudeln in tomaten mit rindfleisch", "Nudeln in Tomaten mit Rindfleisch", ToleranceClass.Avoid)]
    [InlineData("gurken in öl mit gehacktem rindfleisch", "Gurken in Öl mit gehacktem Rindfleisch", ToleranceClass.Uncertain)] // the minced meat
    [InlineData("gurken in öl mit rindfleisch mariniert", "Gurken in Öl mit Rindfleisch mariniert", ToleranceClass.Avoid)]
    [InlineData("gurken in öl mit rindfleisch mariniert", "Gurken in Öl (vegan) mit Rindfleisch mariniert", ToleranceClass.Avoid)]
    [InlineData("gurken in öl mit rindfleisch aus der dose", "Gurken (vegan) in Öl mit Rindfleisch aus der Dose", ToleranceClass.Avoid)]
    [InlineData("rindfleisch in der dose mit gehacktem rindfleisch", "Rindfleisch in der Dose mit gehacktem Rindfleisch", ToleranceClass.Avoid)] // the canned meat
    public void Line_WithAKeptMeatCountsEveryFood(string canonical, string line, ToleranceClass expected) =>
        Assert.Equal(expected, Kb.LookupProfile(canonical, line)?.Histamine.Class);

    /// <summary>
    /// The pack of the food in front of "+", "/", "plus" or "sowie" is not the can of the meat behind
    /// it, so the food in front still counts and its note does not clear the meat.
    /// </summary>
    [Theory]
    [InlineData("Kichererbsen (vegan) im Glas + Rindfleisch", FoodTraits.Meat)]
    [InlineData("Kichererbsen (vegan) in der Dose + Speck", FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("Kichererbsen (vegan) in der Dose / Speck", FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("Kichererbsen (vegan) in der Dose plus Speck", FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("Linsen (vegan) in der Dose + Speck", FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("Linsen (vegan) in der Dose + Speck im Glas", FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("Ravioli (vegan) in der Dose sowie Speck", FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("Mais (glutenfrei) in der Dose + paniertes Schnitzel", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("Nudeln (glutenfrei) im Glas + paniertes Schnitzel", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("Wurst (glutenfrei) im Glas + paniertes Schnitzel", FoodTraits.Gluten | FoodTraits.Wheat)]
    public void Note_OfAPackedFoodDoesNotClearTheMeatBehindIt(string line, FoodTraits expected) =>
        Assert.Equal(expected, Kb.LookupProfile(WithoutNote(line), line)?.Contains & expected);

    [Theory]
    [InlineData("Gemüse im Glas + Speck")]
    [InlineData("Gemüse in der Dose + Hackfleisch")]
    [InlineData("Gemüse im Glas + Speck im Glas")]
    public void PackedFood_InFrontOfAMeatKeepsWhatItMayContain(string line)
    {
        const FoodTraits Expected = FoodTraits.Celery | FoodTraits.Soy | FoodTraits.Legumes | FoodTraits.Nightshades;

        Assert.Equal(Expected, Kb.LookupProfile(WithoutNote(line), line)?.MayContain & Expected);
        Assert.NotEqual(KnowledgeGap.None, Kb.GapOf(WithoutNote(line), line));
    }

    [Theory]
    [InlineData("Blubber im Glas + Rindfleisch")]
    [InlineData("Suppe in der Dose + Speck")]
    [InlineData("Sauce im Glas + Hackfleisch")]
    [InlineData("Tomaten aus der Dose + Rindfleisch TK")]
    [InlineData("Tomaten sowie Rindfleisch TK")]
    public void Food_InFrontOfAMeatStaysReported(string line) =>
        Assert.NotEqual(KnowledgeGap.None, Kb.GapOf(WithoutNote(line), line));

    [Theory]
    [InlineData("Tomaten (vegan) im Glas + Rindfleisch", ToleranceClass.Avoid)] // the tomatoes
    [InlineData("rindfleisch in der dose ohne zucker", ToleranceClass.Avoid)] // the canned meat
    [InlineData("rindfleisch in der dose fein gehackt", ToleranceClass.Avoid)]
    public void Pack_CountsForTheFoodInFrontOfIt(string line, ToleranceClass expected) =>
        Assert.Equal(expected, Kb.LookupProfile(WithoutNote(line), line)?.Histamine.Class);

    /// <summary>The meat rule reads such a name as one food; the joiner is not one the lists know.</summary>
    [Theory]
    [InlineData("Linsen (glutenfrei) bzw. paniertes Schnitzel im Glas", FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Meat, LactoseLoad.None)]
    [InlineData("Linsen (glutenfrei) und/oder paniertes Schnitzel in der Dose", FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Meat, LactoseLoad.None)]
    [InlineData("Linsen (vegan) bzw. Rindfleisch in der Dose", FoodTraits.Meat, LactoseLoad.None)]
    [InlineData("Nudeln (vegan) bzw. Rindfleisch in der Dose", FoodTraits.Meat | FoodTraits.Gluten, LactoseLoad.None)]
    [InlineData("Linsen (vegan) und/oder Rindfleisch im Glas", FoodTraits.Meat, LactoseLoad.None)]
    [InlineData("Tofu (vegan) alternativ Rindfleisch in der Dose", FoodTraits.Meat | FoodTraits.Soy, LactoseLoad.None)]
    [InlineData("Tofu (vegan) ersatzweise Rindfleisch im Glas", FoodTraits.Meat | FoodTraits.Soy, LactoseLoad.None)]
    [InlineData("Milch (vegan) und/oder Rindfleisch im Glas", FoodTraits.Meat | FoodTraits.Milk, LactoseLoad.High)]
    [InlineData("Linsen (vegan) bzw. Rindfleisch aus der Dose", FoodTraits.Meat, LactoseLoad.None)]
    [InlineData("Tofu (vegan) ersatzweise Rindfleisch mariniert", FoodTraits.Meat, LactoseLoad.None)]
    [InlineData("Brot (vegan) dazu Speck aus der Dose", FoodTraits.Meat | FoodTraits.Gluten, LactoseLoad.None)]
    [InlineData("Mais (glutenfrei) respektive paniertes Schnitzel geräuchert", FoodTraits.Gluten | FoodTraits.Meat, LactoseLoad.None)]
    [InlineData("Linsen (vegan) bzw. Rindfleisch im Glas und Reis", FoodTraits.Meat, LactoseLoad.None)]
    public void Note_InFrontOfAnyJoinerDoesNotClearTheKeptMeat(string line, FoodTraits expected, LactoseLoad lactose)
    {
        var profile = Kb.LookupProfile(WithoutNote(line), line);

        Assert.Equal(expected, profile?.Contains & expected);
        Assert.Equal(lactose, profile?.Lactose.Load);
        Assert.Equal(ToleranceClass.Avoid, profile?.Histamine.Class);
    }

    [Theory]
    [InlineData("Wurst (vegan) im Glas")]
    [InlineData("Wurst im Glas (vegan)")]
    [InlineData("Vegane Wurst (500 g) mariniert")]
    public void Note_OfTheKeptFoodItselfStillCounts(string line) =>
        Assert.False(Kb.LookupProfile(WithoutNote(line), line)?.Contains.HasFlag(FoodTraits.Meat));

    /// <summary>The canonical name as the parser writes it: lower case, no bracket.</summary>
    private static string WithoutNote(string line) => string.Concat(NoteInBrackets().Replace(line, string.Empty).Select(char.ToLowerInvariant));

    [GeneratedRegex(@"\s*\([^)]*\)")]
    private static partial Regex NoteInBrackets();

    [Theory]
    [InlineData("wurst im glas ohne eier und milch", FoodTraits.Milk | FoodTraits.Egg)]
    [InlineData("kartoffeln in öl ohne nüsse und käse", FoodTraits.Milk)]
    public void JoinedLine_ListsNothingLeftOut(string canonical, FoodTraits missing) =>
        Assert.Equal(FoodTraits.None, Kb.LookupProfile(canonical, canonical)?.Contains & missing);

    [Theory]
    [InlineData("kartoffeln gekocht und geschält aus dem glas oder milch", "Kartoffeln gekocht und geschält aus dem Glas (vegan) oder Milch", FoodTraits.Milk)]
    [InlineData("kartoffeln gekocht und geschält aus dem glas oder nudeln", "Kartoffeln gekocht und geschält aus dem Glas (glutenfrei) oder Nudeln", FoodTraits.Gluten)]
    [InlineData("tofu gekocht und geschält aus der dose oder rindfleisch", "Tofu gekocht und geschält aus der Dose (vegan) oder Rindfleisch", FoodTraits.Meat)]
    [InlineData("reis mariniert aus der dose oder milch", "Reis mariniert aus der Dose (vegan) oder Milch", FoodTraits.Milk)]
    [InlineData("reis mariniert aus der dose oder sahne", "Reis mariniert aus der Dose (vegan) oder Sahne", FoodTraits.Milk)]
    [InlineData("reis mariniert oder milch", "Reis mariniert (vegan) oder Milch", FoodTraits.Milk)]
    [InlineData("suppe aus der dose oder paniertes schnitzel", "Suppe aus der Dose (glutenfrei) oder paniertes Schnitzel", FoodTraits.Gluten)]
    [InlineData("suppe mariniert oder poulet mariniert", "Suppe (vegan) mariniert oder Poulet mariniert", FoodTraits.Meat)]
    [InlineData("suppe oder rindfleisch im glas", "Suppe (vegan) oder Rindfleisch im Glas", FoodTraits.Meat)]
    public void Note_OfOneChoiceClearsNoOther(string canonical, string line, FoodTraits expected) =>
        Assert.Equal(expected, Kb.LookupProfile(canonical, line)?.Contains & expected);

    [Theory]
    [InlineData("reis mariniert aus der dose oder milch")]
    [InlineData("reis geräuchert und mariniert oder milch")]
    public void Gap_OfOneChoiceStays(string canonical) =>
        Assert.True(Kb.GapOf(canonical, canonical) is KnowledgeGap.Unknown);

    [Fact]
    public void Note_OfTheSecondFoodClearsOnlyThat() =>
        Assert.False(Kb.LookupProfile("nudeln getrocknet in sahne frisch", "Nudeln getrocknet in Sahne (vegan) frisch")?.Contains.HasFlag(FoodTraits.Milk));

    /// <summary>
    /// No medium is read here and no pattern drops "im Glas", so looking up the food without its
    /// jar would look up the same name for ever.
    /// </summary>
    [Theory]
    [InlineData("milde in öl eingelegte peperoni im glas")]
    [InlineData("rote in streifen geschnittene paprika im glas")]
    [InlineData("scharfe in essig eingelegte peperoni in gläsern")]
    [InlineData("milde in öl eingelegter knoblauch im glas")]
    [InlineData("bio in essig gekochter rotkohl in der dose")]
    public void Jar_ThatCannotBeDroppedKeepsTheGap(string canonical)
    {
        _ = Kb.LookupProfile(canonical, canonical);

        Assert.True(Kb.GapOf(canonical, canonical) is KnowledgeGap.Histamine or KnowledgeGap.Unknown);
    }

    /// <summary>Names come from imported pages, so none may take a pattern exponentially long.</summary>
    [Theory]
    [InlineData("tomaten", " frisch", " y")]
    [InlineData("tomaten gekocht und", " frisch", " y")]
    [InlineData("artischocken", " frisch", " y")]
    [InlineData("tomaten", " fein frisch gekocht", " y")]
    [InlineData("rindfleisch in öl", " frisch gehackt", " y")]
    public void RepeatedStates_AreReadAtOnce(string food, string state, string end)
    {
        var name = food + string.Concat(Enumerable.Repeat(state, 60)) + end;

        // The first use of the patterns costs seconds on a busy runner; the limit is only there to
        // tell an exponential pattern, which would not end at all.
        _ = Kb.GapOf(food + state + end, food + state + end);
        var clock = System.Diagnostics.Stopwatch.StartNew();

        _ = Kb.LookupProfile(name, name);
        _ = Kb.GapOf(name, name);

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(60), $"{clock.Elapsed}");
    }

    [Theory]
    [InlineData("rindfleisch mariniert")]
    [InlineData("rindfleisch in öl mariniert")]
    public void Meat_WithoutTheEntryStaysOpen_BehindTheName(string canonical)
    {
        var kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings("""
            [{ "name": "Rindfleisch (frisch)", "canonical_name": "rindfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true }]
            """, "[]"));

        Assert.True(kb.GapOf(canonical, canonical) is KnowledgeGap.Histamine or KnowledgeGap.Unknown);
    }
}
