using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Dishes and foods whose name hides the allergen (unknown-dishes-allergens, sources.md UDA). The
/// names themselves are in the golden set; here is what a golden line cannot show.
/// </summary>
public class UnknownDishesTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private static readonly TraitMatcher Traits = TraitMatcher.LoadEmbedded();

    [Theory]
    [InlineData("quiche")]
    [InlineData("tarte")]
    [InlineData("strudel")]
    [InlineData("wähe")]
    [InlineData("cordon bleu")]
    [InlineData("foie gras")]
    [InlineData("reblochon")]
    [InlineData("tiramisu")]
    public void Dish_IsNoLongerUnknown(string name) =>
        Assert.NotEqual(KnowledgeGap.Unknown, Kb.GapOf(name, name));

    /// <summary>An occasion, a size or a named mixture in front leaves no filling open (unknown-dishes-rest).</summary>
    [Theory]
    [InlineData("christstollen")]
    [InlineData("weihnachtsstollen")]
    [InlineData("faschingskrapfen")]
    [InlineData("gemüsequiche")]
    [InlineData("gemüse-quiche")]
    [InlineData("baby-spareribs")]
    [InlineData("bourbon-vanillesauce")]
    [InlineData("bourbonvanillesauce")]
    [InlineData("schoko-berliner")]
    [InlineData("kokosecken")]
    [InlineData("pizzastangen")]
    [InlineData("mohnstangen")]
    [InlineData("apfel-weihnachtskuchen")]
    [InlineData("mini-gemüse-quiche")]
    [InlineData("low-carb-kuchen")]
    public void JoinedDish_HasItsAllergensChecked(string name) =>
        Assert.True(Kb.GapOf(name, name) is KnowledgeGap.None or KnowledgeGap.Histamine);

    /// <summary>A bake with a mixture is checked only because it passes on what that mixture may hold.</summary>
    [Theory]
    [InlineData("gemüsequiche", "gemüse")]
    [InlineData("gemüse-frühlingsrollen", "gemüse")]
    [InlineData("wurzelgemüsekuchen", "wurzelgemüse")]
    public void BakeWithAMixture_MayHoldWhatTheMixtureMayHold(string name, string mixture)
    {
        Assert.True(Kb.GapOf(name, name) is KnowledgeGap.None or KnowledgeGap.Histamine);
        var bake = Traits.Match(name);
        var may = Traits.Match(mixture).MayContain;
        Assert.NotEqual(FoodTraits.None, may);
        Assert.Equal(may, may & (bake.Contains | bake.MayContain));
    }

    /// <summary>Any other word in front may be a filling nobody named: whiskey in a cake, fruit on a tart.</summary>
    [Theory]
    [InlineData("bourbon-kuchen")]
    [InlineData("obsttarte")]
    [InlineData("blubberquiche")]
    [InlineData("maronen-kokos-ecken")]
    [InlineData("amarena-kokos-ecken")]
    [InlineData("obst-pizza-stangen")]
    [InlineData("obst-pizza stange")]
    [InlineData("obst-pizzastangen")]
    [InlineData("dubai-kokosecken")]
    [InlineData("blubber-mandel-hörnchen")]
    [InlineData("maronen-weihnachtskuchen")]
    [InlineData("maronen-christstollen")]
    [InlineData("amarena-faschingskrapfen")]
    [InlineData("maronen-geburtstagskuchen")]
    [InlineData("blubber-mini-quiche")]
    [InlineData("maronen-gemüse-quiche")]
    [InlineData("blubber-gemüsequiche")]
    [InlineData("blubber-mini-gemüse-quiche")]
    public void JoinedDish_WithAnOpenFilling_StaysUnchecked(string name) =>
        Assert.False(Kb.GapOf(name, name) is KnowledgeGap.None or KnowledgeGap.Histamine);

    /// <summary>
    /// A meat dish behind a separator is a second food. A cut or a breading there still describes the
    /// fish, and in one name the fish is what the dish is made of.
    /// </summary>
    [Theory]
    [InlineData("Lachs, Pulled Pork", true)]
    [InlineData("Lachs + Pulled Pork", true)]
    [InlineData("Lachs & Spareribs", true)]
    [InlineData("Tofu, Cordon bleu", true)]
    [InlineData("Lachs, Filet", false)]
    [InlineData("Lachs, Nuggets", false)]
    [InlineData("Lachs-Cordon-bleu", false)]
    [InlineData("Tofu Tonkatsu", false)]
    public void MeatDish_ListedNextToFishOrTofu_KeepsItsMeat(string line, bool meat) =>
        Assert.Equal(meat, Traits.Match(line).Contains.HasFlag(FoodTraits.Meat));

    /// <summary>
    /// A sauce at the end of the name holds none of the dish it is made for. With another dish or side behind
    /// it the line may be the dish with its sauce, so the meat stays.
    /// </summary>
    [Theory]
    [InlineData("Köttbullar-Rahmsauce-Pfanne", true)]
    [InlineData("Köttbullar Sauce Kartoffeln", true)]
    [InlineData("Köttbullarsaucenauflauf", true)]
    [InlineData("Pulled-Pork-Sauce-Burger", true)]
    [InlineData("BBQ-Rippchen-Marinade-Pfanne", true)]
    [InlineData("Tonkatsu-Panko-Auflauf", true)]
    [InlineData("Köttbullar-Rahmsauce", false)]
    [InlineData("Köttbullar-Saucen", false)]
    [InlineData("Köttbullarsaucenpulver", false)]
    [InlineData("Köttbullar-Sauce, laktosefrei", false)]
    [InlineData("Köttbullar-Sauce mit Kartoffeln", false)]
    [InlineData("Pulled Pork Sauce scharf", false)]
    [InlineData("Pulled Pork Sauce Flasche", false)]
    public void SauceOfADish_HoldsMeatOnlyWithAnotherDishBehind(string line, bool meat)
    {
        Assert.Equal(meat, Traits.Match(line).Contains.HasFlag(FoodTraits.Meat));
        Assert.Equal(meat, Traits.Match("Beilage", line).Contains.HasFlag(FoodTraits.Meat));
    }

    /// <summary>
    /// Behind an unknown word nobody can tell the jar from the meal. Written with a space, a sauce with
    /// something next to it may be the whole meal as well.
    /// </summary>
    [Theory]
    [InlineData("Tonkatsu Sauce Bulldog", true)]
    [InlineData("Pulled Pork Rub Smoky", true)]
    [InlineData("Spareribs Marinade Honig", true)]
    [InlineData("BBQ-Rippchen-Dip Smoky", true)]
    [InlineData("Köttbullar Rahmsauce mit Kartoffelpüree", true)]
    [InlineData("Köttbullar Rahmsauce, Kartoffelpüree", true)]
    [InlineData("Köttbullar Rahmsauce, 200 ml", false)]
    [InlineData("Köttbullar Rahmsauce (laktosefrei)", false)]
    [InlineData("Pulled Pork Sauce zum Servieren", false)]
    [InlineData("Köttbullar-Rahmsauce mit Kartoffelpüree", false)]
    [InlineData("Köttbullar Rahmsauce in der Pfanne mit Kartoffeln", true)]
    [InlineData("Köttbullar Rahmsauce nach Omas Art mit Püree", true)]
    [InlineData("Köttbullar Rahmsauce nach Omas Art auf Püree", true)]
    [InlineData("Köttbullar Rahmsauce in der Pfanne und Klöße", true)]
    [InlineData("Köttbullar Rahmsauce in der Pfanne, Kartoffeln", true)]
    [InlineData("Köttbullar Rahmsauce in der Pfanne Kartoffeln", true)]
    [InlineData("Köttbullar Rahmsauce zum Abendessen, dazu Püree", true)]
    [InlineData("Köttbullar Rahmsauce für 4 Personen und Kartoffeln", true)]
    [InlineData("Köttbullar Rahmsauce für 4 Personen auf Reis", true)]
    [InlineData("Köttbullar Rahmsauce, ca. 500 g Kartoffeln", true)]
    [InlineData("Köttbullar Rahmsauce, plus Kartoffeln", true)]
    [InlineData("Köttbullar Rahmsauce, siehe Rezept, mit Reis", true)]
    [InlineData("Köttbullar Rahmsauce im Brot", true)]
    [InlineData("Köttbullar Rahmsauce, etwa 300 ml", false)]
    [InlineData("Köttbullar Rahmsauce in der Pfanne", false)]
    [InlineData("Köttbullar Rahmsauce nach Omas Art, 200 ml", false)]
    [InlineData("Köttbullar Rahmsauce für 4 Personen", false)]
    [InlineData("Köttbullar Rahmsauce für die Nudeln", false)]
    [InlineData("2 EL Pulled Pork Rub, siehe Rezept", false)]
    [InlineData("2 EL Pulled Pork Rub, plus etwas mehr", false)]
    [InlineData("2 EL Pulled Pork Rub, plus etwas mehr zum Bestreuen", false)]
    [InlineData("Pulled Pork Sauce zum Braten und Servieren", false)]
    [InlineData("Pulled Pork Sauce für Burger und Sandwiches", false)]
    [InlineData("Pulled Pork Sauce zum Bestreichen von Brot", false)]
    [InlineData("Pulled Pork Sauce (Heinz)", false)]
    [InlineData("2 EL Tonkatsu Sauce (Asialaden)", false)]
    [InlineData("2 EL Tonkatsu Sauce (Bulldog)", false)]
    [InlineData("Pulled Pork Rub Gewürzmischung", false)]
    [InlineData("Pulled Pork Rub Gewürz", false)]
    [InlineData("Pulled Pork Rub BBQ", false)]
    [InlineData("Köttbullar Rahmsauce, siehe Rezept Gurkensalat", true)]
    [InlineData("Köttbullar Rahmsauce, siehe Rezept Salat", true)]
    [InlineData("Köttbullar Rahmsauce, siehe Rezept Preiselbeeren", true)]
    [InlineData("Köttbullar Rahmsauce, siehe Seite 12, Preiselbeeren", true)]
    [InlineData("Köttbullar Rahmsauce, bei Bedarf Preiselbeeren", true)]
    [InlineData("Köttbullar Rahmsauce, bei Bedarf", false)]
    [InlineData("Köttbullar Rahmsauce nach Rezept Gurkensalat", true)]
    [InlineData("Köttbullar Rahmsauce aus Sahne und Preiselbeeren", true)]
    [InlineData("Köttbullar Rahmsauce aus der Packung, Preiselbeeren", true)]
    [InlineData("Köttbullar Rahmsauce für die Pfanne und Kartoffeln", true)]
    [InlineData("Köttbullar Rahmsauce für Nudeln, Preiselbeeren", true)]
    [InlineData("Köttbullar Rahmsauce, siehe Seite 12", false)]
    [InlineData("Köttbullar Rahmsauce, s. o.", false)]
    [InlineData("Köttbullar Rahmsauce aus Sahne und Senf", false)]
    [InlineData("Pulled Pork Rub aus Paprika, Zucker und Salz", false)]
    [InlineData("2 EL Pulled Pork Rub (oder Paprika und Salz)", false)]
    [InlineData("Tonkatsu Sauce (oder Worcestersauce und Ketchup)", false)]
    [InlineData("Pulled Pork Rub für Grill und Smoker", false)]
    [InlineData("Köttbullar Rahmsauce für Nudeln und Reis", false)]
    [InlineData("Pulled Pork Sauce für Burger, Wraps und Sandwiches", false)]
    [InlineData("Pulled Pork Sauce für den Burger und das Sandwich", false)]
    [InlineData("Köttbullar Rahmsauce in einer großen Pfanne", false)]
    [InlineData("Köttbullar Rahmsauce, ca. 3 Esslöffel", false)]
    [InlineData("Köttbullar Rahmsauce, je Person 50 ml", false)]
    [InlineData("Köttbullar Rahmsauce (für 2 bis 3 Personen)", false)]
    [InlineData("Pulled Pork Rub, optional geräuchert", false)]
    [InlineData("Pulled Pork Sauce nach Rezept auf der Packung", false)]
    [InlineData("Köttbullar Rahmsauce, siehe Rezept, als Beilage Preiselbeeren", true)]
    [InlineData("Köttbullar Rahmsauce, etwa 300 ml, für 4 Personen Preiselbeeren", true)]
    [InlineData("Köttbullar Rahmsauce und in der Schale Preiselbeeren", true)]
    [InlineData("Köttbullar Rahmsauce, plus aus dem Glas Preiselbeeren", true)]
    [InlineData("Köttbullar Rahmsauce und nach Omas Art Gurken", true)]
    [InlineData("Köttbullar Rahmsauce als Beilage Preiselbeeren", true)]
    [InlineData("Köttbullar Rahmsauce und zum Dippen Pommes", true)]
    [InlineData("Köttbullar Rahmsauce und statt Reis Preiselbeeren", true)]
    [InlineData("Köttbullar Rahmsauce und etwas zum Dippen Pommes", true)]
    [InlineData("Köttbullar Rahmsauce, etwa 300 ml in Pita", true)]
    [InlineData("Köttbullar Rahmsauce, etwa 300 ml im Fladen", true)]
    [InlineData("Köttbullar Rahmsauce, etwa 300 ml in Tacoschalen", true)]
    [InlineData("Köttbullar Rahmsauce, etwa 300 ml in der Gemüsepfanne", true)]
    [InlineData("Pulled Pork Sauce aus Tomatenmark, Essig und Zucker", false)]
    [InlineData("Pulled Pork Sauce als Dip und Topping", false)]
    [InlineData("Pulled Pork Sauce für Salate und Dressings", false)]
    [InlineData("Köttbullar Rahmsauce im Ofen oder in der Pfanne erwärmt", false)]
    [InlineData("Köttbullar Rahmsauce, in der Pfanne erhitzt und abgekühlt", false)]
    [InlineData("Köttbullar Rahmsauce, ca. 2 Packungen", false)]
    [InlineData("Pulled Pork Sauce, je Burger 1 EL", false)]
    [InlineData("Köttbullar Rahmsauce, evtl. etwas Wasser", false)]
    [InlineData("Köttbullar Rahmsauce, siehe S. 12", false)]
    [InlineData("Köttbullar Rahmsauce (oder andere Sauce)", false)]
    [InlineData("Köttbullar Rahmsauce in Bio-Qualität", false)]
    [InlineData("Köttbullar Rahmsauce für die ganze Familie", false)]
    [InlineData("Köttbullar Rahmsauce, siehe Rezept, als Eintopf", true)]
    [InlineData("Köttbullar Rahmsauce, etwa 300 ml, als Hauptgericht", true)]
    [InlineData("Köttbullar Rahmsauce, etwa 300 ml, als schnelle Hauptspeise", true)]
    [InlineData("Tonkatsu Sauce aus dem Asia-Laden", false)]
    [InlineData("Tonkatsu Sauce aus dem Asia-Laden, Kartoffeln", true)]
    [InlineData("Tonkatsu Sauce im Asia-Markt", false)]
    [InlineData("Tonkatsu Sauce von Bull-Dog", false)]
    [InlineData("Tonkatsu Sauce von Bull-Dog Preiselbeeren", true)]
    [InlineData("Pulled Pork Rub in Asialäden", false)]
    [InlineData("Köttbullar Rahmsauce in Fladen", true)]
    [InlineData("Tonkatsu Sauce im Asialaden erhältlich", false)]
    [InlineData("Köttbullar Rahmsauce, im Kühlschrank aufbewahrt", false)]
    public void SauceOfADish_MayHoldMeatWhenTheLineLeavesItOpen(string line, bool meat)
    {
        foreach (var match in new[] { Traits.Match(line), Traits.Match(line, line) })
        {
            Assert.False(match.Contains.HasFlag(FoodTraits.Meat));
            Assert.Equal(meat, match.MayContain.HasFlag(FoodTraits.Meat));
        }
    }

    /// <summary>Imported pages may hold any text: many notes in a row must not make the matcher try every reading.</summary>
    [Theory]
    [InlineData("Pulled Pork Sauce, ", "oder mild ", "Quark")]
    [InlineData("Pulled Pork Sauce, ", "bzw mild ", "Quark")]
    [InlineData("Pulled Pork Sauce, ", "oder mild, ", "Quark")]
    [InlineData("Pulled Pork Sauce ", "gewürzmischung", "x")]
    public async Task ManyNotesInARow_AreReadInOneGo(string product, string note, string end)
    {
        var line = product + string.Concat(Enumerable.Repeat(note, 40)) + end;

        var match = await Task.Run(() => Traits.Match(line)).WaitAsync(TimeSpan.FromSeconds(20));

        Assert.True(match.MayContain.HasFlag(FoodTraits.Meat));
    }

    /// <summary>A Berliner is a doughnut behind a filling, not behind a part of the city.</summary>
    [Theory]
    [InlineData("Westberliner Bulette", false)]
    [InlineData("Neuberliner Currywurst", false)]
    [InlineData("Himbeerberliner", true)]
    public void Berliner_IsADoughnutOnlyBehindAFilling(string line, bool doughnut) =>
        Assert.Equal(doughnut, Traits.Match(line).Contains.HasFlag(FoodTraits.Wheat));

    /// <summary>A bread stick is bread, not a pastry with egg, whatever is in it.</summary>
    [Theory]
    [InlineData("Speck-Stangenbrot", false)]
    [InlineData("Käse-Stangenbrot", false)]
    [InlineData("Käse-Stangenweißbrot", false)]
    [InlineData("Käsestangen", true)]
    public void BreadStick_IsNoPastry(string line, bool egg)
    {
        var match = Traits.Match(line);
        Assert.True(match.Contains.HasFlag(FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Fructans));
        Assert.Equal(egg, match.MayContain.HasFlag(FoodTraits.Egg));
    }

    [Theory]
    [InlineData("1 TL Stangenbrotgewürz")]
    [InlineData("1 TL Stangenweißbrotgewürz")]
    public void BreadStickSpice_HoldsNoBread(string line) =>
        Assert.Equal(FoodTraits.None, Traits.Match(line).Contains);

    /// <summary>What is only named after the ribs holds no meat, a food listed next to them changes nothing.</summary>
    [Theory]
    [InlineData("BBQ-Rippchen-Glasur", false)]
    [InlineData("BBQ-Rippchen-Dip", false)]
    [InlineData("Barbecue-Rippchen-Chips", false)]
    [InlineData("Jackfruit-BBQ-Rippchen", false)]
    [InlineData("BBQ-Rippchen aus Jackfruit", false)]
    [InlineData("BBQ-Rippchen, Dip", true)]
    [InlineData("BBQ-Rippchen + Chips", true)]
    [InlineData("BBQ-Rippchen, Jackfruit", true)]
    [InlineData("BBQ-Rippchen gewürzt", true)]
    [InlineData("BBQ-Rippchen Salzkartoffeln", true)]
    [InlineData("BBQ-Rippchen Chipotle", true)]
    [InlineData("BBQ-Rippchen Ölmarinade", true)]
    [InlineData("BBQ-Rippchen-Snackplatte", true)]
    [InlineData("BBQ-Rippchen-Glasur-Pfanne", true)]
    [InlineData("BBQ-Rippchen Dip Kartoffeln", true)]
    public void BbqRibs_AreMeatUnlessTheNameIsAProduct(string line, bool meat) =>
        Assert.Equal(meat, Traits.Match(line).Contains.HasFlag(FoodTraits.Meat));

    /// <summary>The vegetables of a bake the line is only for are not in the line.</summary>
    [Theory]
    [InlineData("Butter für die Gemüsequiche")]
    [InlineData("Butter für die Gemüse-Quiche")]
    [InlineData("Öl für den Gemüsekuchen")]
    [InlineData("Salz für den Gemüsestrudel")]
    [InlineData("Mürbeteig für die Gemüsequiche")]
    public void MixtureOfAPurposeBake_IsNotInTheLine(string line)
    {
        var match = Traits.Match(line);
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.Celery));
    }

    /// <summary>A topping holds no dough, whatever form the pastry has, but it may hold the filling it is named after.</summary>
    [Theory]
    [InlineData("Kokosecken-Glasur", false)]
    [InlineData("Kokos-Ecken-Glasur", false)]
    [InlineData("Mohnstangen-Deko", false)]
    [InlineData("Pizzastangen-Gewürz", false)]
    [InlineData("Nussecken-Glasur", false)]
    [InlineData("Schoko-Berliner-Glasur", false)]
    [InlineData("Haselnuss-Schnecken-Glasur", true)]
    [InlineData("Nussecken-Fettglasur", false)]
    [InlineData("Nussecken-Fettarm", true)]
    public void ToppingOfAPastry_HoldsNoDough(string line, bool gluten) =>
        Assert.Equal(gluten, Traits.Match(line).Contains.HasFlag(FoodTraits.Gluten));

    [Theory]
    [InlineData("Haselnuss-Schnecken-Glasur")]
    [InlineData("Nussecken-Glasur")]
    [InlineData("Nougat-Berliner-Glasur")]
    public void ToppingOfANutPastry_KeepsTheNuts(string line) =>
        Assert.True(Traits.Match(line).Contains.HasFlag(FoodTraits.TreeNuts));

    [Theory]
    [InlineData("Schinken-Stangenspargel")]
    [InlineData("Speck Stangenspargel")]
    [InlineData("Käse-Stangenspargel")]
    public void AsparagusSpears_AreNoPastry(string line) =>
        Assert.False(Traits.Match(line).Contains.HasFlag(FoodTraits.Gluten));

    /// <summary>Casein left out says nothing about whey, so the milk stays possible, never certain and never gone.</summary>
    [Theory]
    [InlineData("kasein- und glutenfreies brot")]
    [InlineData("casein- und glutenfreies brot")]
    [InlineData("kasein-, soja- und glutenfreies brot")]
    [InlineData("kasein-/glutenfreies brot")]
    public void CaseinFree_WithASharedEnding_LeavesTheMilkOpen(string name)
    {
        var match = Traits.Match(name);
        Assert.False(match.Contains.HasFlag(FoodTraits.Milk));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Milk));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Wheat));
    }

    /// <summary>Without a shared "frei" the word is the casein itself, and any other word may be a food of its own.</summary>
    [Theory]
    [InlineData("joghurt mit kasein- und molkenprotein", FoodTraits.Milk)]
    [InlineData("kasein und glutenfreies mehl", FoodTraits.Milk)]
    [InlineData("ei- und glutenfreie nudeln", FoodTraits.Egg)]
    [InlineData("gluten- und laktosefreies brot", FoodTraits.Wheat)]
    public void SharedEnding_TakesNothingElseAway(string name, FoodTraits kept) =>
        Assert.True(Traits.Match(name).Contains.HasFlag(kept));

    /// <summary>The ham in it may be pork whatever the cutlet is.</summary>
    [Theory]
    [InlineData("poulet-cordon-bleu")]
    [InlineData("kalbs-cordon-bleu")]
    public void CordonBleu_OfANamedSpecies_MayStillHoldPork(string name) =>
        Assert.True(Kb.LookupProfile(name, name)!.MayContain.HasFlag(FoodTraits.Pork));

    /// <summary>A title with one species settles the cutlet, never the ham in it.</summary>
    [Theory]
    [InlineData("Poulet Cordon bleu mit Pommes")]
    [InlineData("Kalbs-Cordon-bleu")]
    public void CordonBleu_UnderATitleWithASpecies_MayStillHoldPork(string title)
    {
        var profile = Kb.ForRecipe(title, null)!.LookupProfile("cordon bleu", "2 Cordon bleu")!;
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Pork));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.MammalMeat));
    }

    /// <summary>Saltimbocca holds raw ham, but the dish is veal: its cutlets must not turn into pork.</summary>
    [Fact]
    public void Saltimbocca_InATitle_IsNoPorkDish()
    {
        Assert.Null(Traits.SpeciesOfTitle("Saltimbocca"));
        Assert.Null(Traits.SpeciesOfRecipe("Abendessen", ["Saltimbocca"]));
        Assert.Equal(FoodTraits.MammalMeat, Traits.SpeciesOfTitle("Kalbs-Saltimbocca"));
    }

    /// <summary>In a title the liver is a garnish: it must not turn the fillet of the recipe into poultry.</summary>
    [Fact]
    public void FoieGras_InATitle_SettlesNoOtherMeat() =>
        Assert.Null(Traits.SpeciesOfTitle("Filet mit Foie gras"));

    /// <summary>A gluten-free bake may hold gluten-free wheat starch (sources.md LAEKH).</summary>
    [Theory]
    [InlineData("glutenfreie bagels")]
    [InlineData("glutenfreie donuts")]
    [InlineData("glutenfreie salzstangen")]
    [InlineData("glutenfreier gyozateig")]
    [InlineData("glutenfreier gyoza-teig")]
    [InlineData("glutenfreie gyozablätter")]
    [InlineData("glutenfreie gyoza-blätter")]
    [InlineData("glutenfreier frühlingsrollenteig")]
    [InlineData("glutenfreier frühlingsrollen-teig")]
    [InlineData("glutenfreie frühlingsrollenblätter")]
    [InlineData("glutenfreie frühlingsrollen-blätter")]
    public void GlutenFreeBake_MayStillContainWheat(string name)
    {
        var profile = Kb.LookupProfile(name, name)!;
        Assert.False(profile.Contains.HasFlag(FoodTraits.Gluten));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Wheat));
    }

    private static readonly string[] Vanilla = ["vanille", "vanille-"];
    private static readonly string[] Sauce = ["sauce", "saucen", "soße", "soßen"];
    private static readonly string[] Powder = ["pulver", "-pulver"];

    /// <summary>All spellings of the powder are starch and flavour, not the milky sauce.</summary>
    [Fact]
    public void VanillaSaucePowder_InAnySpelling_HoldsNoMilkForCertain()
    {
        var spellings = from vanilla in Vanilla
                        from sauce in Sauce
                        from powder in Powder
                        select vanilla + sauce + powder;
        Assert.All(spellings, name =>
        {
            var profile = Kb.LookupProfile(name, name)!;
            Assert.Equal(FoodTraits.None, profile.Contains);
            Assert.Equal(FoodTraits.Milk, profile.MayContain);
        });
    }

    [Theory]
    [InlineData("frische berliner", true)]
    [InlineData("schokoberliner", true)]
    [InlineData("schokoladenberliner", true)]
    [InlineData("nougat berliner", true)]
    [InlineData("nutella-berliner", true)]
    [InlineData("himbeerberliner", true)]
    [InlineData("altberliner bulette", false)]
    [InlineData("berliner weisse", false)]
    [InlineData("berliner luft", false)]
    public void Berliner_IsADoughnutAsTheNameItselfOrBehindItsFilling(string name, bool doughnut) =>
        Assert.Equal(doughnut, (Kb.LookupProfile(name, name)?.Contains ?? FoodTraits.None).HasFlag(FoodTraits.Gluten));

    [Theory]
    [InlineData("clotted cream", FoodTraits.Milk)]
    [InlineData("blanc battu", FoodTraits.Milk)]
    [InlineData("bagel", FoodTraits.Gluten)]
    [InlineData("maispoularde", FoodTraits.Meat)]
    public void Variant_TakesTheSwapsOfItsMainFood(string name, FoodTraits solved) =>
        Assert.Contains(Enum.GetValues<CookingContext>().SelectMany(c => Kb.FindAll(name, name, c)),
            s => s.Fixes?.Traits.HasFlag(solved) == true);

    /// <summary>A dish listed with its sauce is still the dish; only one name of both is the sauce.</summary>
    [Theory]
    [InlineData("Pulled-Pork-Sauce", false)]
    [InlineData("Pulled Pork Sauce", false)]
    [InlineData("Pulled  Pork  Sauce", false)]
    [InlineData("Pulled Pork + Sauce", true)]
    [InlineData("Pulled Pork & Sauce", true)]
    [InlineData("Pulled Pork, Sauce", true)]
    [InlineData("Pulled Pork (Sauce)", true)]
    [InlineData("Pulled Pork - Sauce", true)]
    [InlineData("Pulled Pork – Sauce", true)]
    [InlineData("Pulled Pork / Sauce", true)]
    [InlineData("Pulled Pork 100 ml Sauce", true)]
    [InlineData("Pulled Pork, Jackfruit", true)]
    [InlineData("Pulled Pork Jackfruit", false)]
    public void DishWithItsSauce_KeepsTheMeatOfTheDish(string line, bool meat)
    {
        Assert.Equal(meat, Traits.Match(line).Contains.HasFlag(FoodTraits.Meat));
        Assert.Equal(meat, Traits.Match("Beilage", line).Contains.HasFlag(FoodTraits.Meat));
    }

    /// <summary>"gewürzt" folds to a word that starts like the spice.</summary>
    [Fact]
    public void SeasonedMeat_IsNoSpiceMix() =>
        Assert.All(["Spareribs gewürzt", "Spare Ribs gewürzt", "Pulled Pork gewürzt"],
            line => Assert.True(Traits.Match(line).Contains.HasFlag(FoodTraits.Meat)));
}
