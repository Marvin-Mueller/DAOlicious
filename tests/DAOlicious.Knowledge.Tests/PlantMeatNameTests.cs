using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Mince, sausages and roasts of a plant or fungus protein are no meat, but meat next to one stays meat.</summary>
public class PlantMeatNameTests
{
    private const FoodTraits AnyMeat = FoodTraits.Meat | FoodTraits.MammalMeat | FoodTraits.Pork;
    private static readonly TraitMatcher Traits = TraitMatcher.LoadEmbedded();
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("Tofu-Hack", FoodTraits.Soy)]
    [InlineData("Tofu Hackfleisch", FoodTraits.Soy)]
    [InlineData("Sojahackfleisch", FoodTraits.Soy)]
    [InlineData("Sojaprotein-Hack", FoodTraits.Soy)]
    [InlineData("Tofu-Hackbraten", FoodTraits.Soy)]
    [InlineData("Tofu-Würstchen", FoodTraits.Soy)]
    [InlineData("Tofu-Bratwürste", FoodTraits.Soy)]
    [InlineData("Tofu Grillwürstchen", FoodTraits.Soy)]
    [InlineData("Räuchertofu-Würstchen", FoodTraits.Soy)]
    [InlineData("Tofu-Frikadellen", FoodTraits.Soy)]
    [InlineData("Seitanwurst", FoodTraits.Gluten)]
    [InlineData("Seitanbraten", FoodTraits.Gluten)]
    [InlineData("Seitan-Döner", FoodTraits.Gluten)]
    [InlineData("Weizenprotein-Schnitzel", FoodTraits.Wheat)]
    [InlineData("Lupinenwürstchen", FoodTraits.Lupin)]
    [InlineData("Erbsenprotein-Hack", FoodTraits.Legumes)]
    [InlineData("Quorn Hack", FoodTraits.Egg)]
    [InlineData("Quorn-Würstchen", FoodTraits.Egg)]
    [InlineData("Quorn Chicken Nuggets", FoodTraits.Egg)]
    [InlineData("Quorn® Schnitzel", FoodTraits.Egg)]
    [InlineData("Quorn® Hack", FoodTraits.Egg)]
    [InlineData("Quorn-Hack-Pfanne", FoodTraits.Egg)]
    [InlineData("Tofu (Geschnetzeltes)", FoodTraits.Soy)]
    [InlineData("Seitan (Steaks)", FoodTraits.Gluten)]
    [InlineData("Tofu-Hack, gewürzt", FoodTraits.Soy)]
    [InlineData("Tofu-Hack mariniert", FoodTraits.Soy)]
    [InlineData("Tofu-Hack in Sauce", FoodTraits.Soy)]
    [InlineData("Tofu-Fleischstreifen", FoodTraits.Soy)]
    [InlineData("Tofu-Hack, angebraten", FoodTraits.Soy)]
    [InlineData("Tofu-Hack gebraten", FoodTraits.Soy)]
    [InlineData("Quorn Hack, angebraten", FoodTraits.Egg)]
    [InlineData("Quorn Fleischwurst", FoodTraits.Egg)]
    [InlineData("Quorn Schinkenspeck", FoodTraits.Egg)]
    [InlineData("Quorn Hack Frikadellen", FoodTraits.Egg)]
    [InlineData("Tofu-Würstchen vom Grill", FoodTraits.Soy)]
    [InlineData("Tofu-Hack aus dem Glas", FoodTraits.Soy)]
    [InlineData("Tofu-Hack aus Sojabohnen", FoodTraits.Soy)]
    [InlineData("Tofu-Hack von Taifun", FoodTraits.Soy)]
    [InlineData("Würstchen aus Soja", FoodTraits.Soy)]
    [InlineData("Würstchen aus Bio-Tofu, angebraten", FoodTraits.Soy)]
    [InlineData("Würstchen aus Soja mit Senf", FoodTraits.Soy)]
    [InlineData("Würstchen aus Soja- und Weizenprotein", FoodTraits.Soy)]
    [InlineData("Hackfleisch aus Erbsenprotein", FoodTraits.Legumes)]
    [InlineData("Geschnetzeltes aus Soja", FoodTraits.Soy)]
    [InlineData("Schnitzel aus Seitan", FoodTraits.Gluten)]
    [InlineData("Sojaschnitzel aus dem Backofen", FoodTraits.Soy)]
    [InlineData("Quorn Chicken Nuggets aus dem Backofen", FoodTraits.Egg)]
    [InlineData("Tofu-Würstchen aus dem Airfryer", FoodTraits.Soy)]
    [InlineData("Tofu-Würstchen aus dem Kühlschrank", FoodTraits.Soy)]
    [InlineData("Tofu-Hack aus der Kühlung", FoodTraits.Soy)]
    [InlineData("Tofu-Gyros vom Bauernhof", FoodTraits.Soy)]
    [InlineData("Sojaschnitzel aus Deutschland", FoodTraits.Soy)]
    [InlineData("Tofu-Hack von Vivera", FoodTraits.Soy)]
    [InlineData("Tofu-Hack von Hofer", FoodTraits.Soy)]
    [InlineData("Tofu-Hack von Lord of Tofu", FoodTraits.Soy)]
    [InlineData("Tofu-Hack aus Räuchertofu", FoodTraits.Soy)]
    [InlineData("Tofu-Hack aus Naturtofu", FoodTraits.Soy)]
    [InlineData("Tofu-Hack aus der Sojabohne", FoodTraits.Soy)]
    [InlineData("Würstchen aus Räuchertofu", FoodTraits.Soy)]
    [InlineData("Tofu-Hack aus der Region", FoodTraits.Soy)]
    [InlineData("Tofu-Hack aus biologischem Anbau", FoodTraits.Soy)]
    [InlineData("Sojaschnitzel aus Bio-Anbau", FoodTraits.Soy)]
    [InlineData("Tofu-Würstchen vom Bio-Bauern", FoodTraits.Soy)]
    [InlineData("Tofu-Würstchen aus dem Bioregal", FoodTraits.Soy)]
    [InlineData("Tofu-Hack aus dem Asia-Laden", FoodTraits.Soy)]
    [InlineData("Tofu-Hack aus dem Naturkostladen", FoodTraits.Soy)]
    [InlineData("Tofu-Hack aus der Bio-Abteilung", FoodTraits.Soy)]
    [InlineData("Quorn Hack aus der TK", FoodTraits.Egg)]
    [InlineData("Würstchen aus Soja aus der TK", FoodTraits.Soy)]
    [InlineData("Tofu-Hack aus dem TK-Regal", FoodTraits.Soy)]
    [InlineData("Tofu-Hack aus Taiwan", FoodTraits.Soy)]
    [InlineData("Tofu-Hack aus Norwegen", FoodTraits.Soy)]
    [InlineData("Quorn Chicken fettarm", FoodTraits.Egg)]
    [InlineData("Quorn Chicken Fettuccine", FoodTraits.Egg)]
    [InlineData("Quorn Chicken Fondue", FoodTraits.Egg)]
    [InlineData("Quorn Hack Roulade", FoodTraits.Egg)]
    [InlineData("Quorn Hack Rouladen", FoodTraits.Egg)]
    [InlineData("Grillwürstchen aus Soja", FoodTraits.Soy)]
    [InlineData("Mini-Würstchen aus Soja", FoodTraits.Soy)]
    [InlineData("vegane Würstchen aus Soja", FoodTraits.Soy)]
    [InlineData("Würstchen aus Soja, in Scheiben geschnitten", FoodTraits.Soy)]
    [InlineData("Würstchen aus Soja mit Senf und Zwiebeln", FoodTraits.Soy)]
    [InlineData("Würstchen aus Soja zum Grillen", FoodTraits.Soy)]
    [InlineData("Würstchen aus Soja aus der Kühlung", FoodTraits.Soy)]
    public void MeatWordAfterAPlantProtein_IsNoMeat_AndKeepsItsAllergens(string line, FoodTraits keeps)
    {
        foreach (var canonical in new[] { string.Empty, line })
        {
            var match = Traits.Match(canonical, line);
            Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & AnyMeat);
            Assert.True(match.Contains.HasFlag(keeps));
        }
    }

    [Theory]
    [InlineData("Planted Chicken")]
    [InlineData("planted.chicken")]
    [InlineData("planted.schnitzel")]
    [InlineData("planted.chicken.schnitzel")]
    [InlineData("Planted Pulled Pork")]
    [InlineData("Planted Chicken Curry")]
    [InlineData("planted Hähnchen")]
    [InlineData("Planted® Chicken")]
    public void MeatFreeBrand_IsNoMeat_AndLeavesItsProteinToTheLabel(string line)
    {
        var match = Traits.Match(line, line);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & AnyMeat);
        Assert.True(match.MayContain.HasFlag(FoodTraits.Soy | FoodTraits.Wheat | FoodTraits.Gluten | FoodTraits.Legumes));
    }

    [Theory]
    [InlineData("Tofu, Hackfleisch")]
    [InlineData("Tofu + Hackfleisch")]
    [InlineData("Tofu/Hackfleisch")]
    [InlineData("Tofu und Hackfleisch")]
    [InlineData("Tofu mit Hackfleisch")]
    [InlineData("Tofu, Steak")]
    [InlineData("Seitan, Würstchen")]
    [InlineData("Tofu-Hackfleisch-Mischung")]
    [InlineData("Tofu-Hackfleisch-Pfanne")]
    [InlineData("Tofu-Hack und Hackfleisch")]
    [InlineData("Soja Putenhack")]
    [InlineData("Soja Rehhack")]
    [InlineData("Sojasauce Hackfleisch")]
    [InlineData("Sojasprossen Hackfleisch")]
    [InlineData("Hackfleisch (Tofu)")]
    [InlineData("Tofu-Speck-Spiesse")]
    [InlineData("Tofu-Hähnchen-Spiess")]
    [InlineData("Quorn, Chicken")]
    [InlineData("Quorn oder Hähnchen")]
    [InlineData("Quorn Hack und Speck")]
    [InlineData("Lachs-Würstchen")]
    [InlineData("Quorn-Hackfleisch-Mischung")]
    [InlineData("Quorn-Hähnchen-Mischung")]
    [InlineData("Planted-Hackfleisch-Mix")]
    [InlineData("Tofu-Hackfleisch-Suppe")]
    [InlineData("Tofu-Hackfleisch-Lasagne")]
    [InlineData("Tofu-Hackfleisch-Bolognese")]
    [InlineData("Tofu-Hackfleisch-Ragout")]
    [InlineData("Tofu-Hackfleisch-Masse")]
    [InlineData("Tofu-Hackfleisch-Teigtaschen")]
    [InlineData("Tofu Hackfleischsuppe")]
    [InlineData("Tofu Fleischsalat")]
    [InlineData("Tofu-Hackfleisch-Moussaka")]
    [InlineData("Tofu (Hackfleisch)")]
    [InlineData("Tofu Hackfleisch vom Rind")]
    [InlineData("Quorn Hack vom Rind")]
    [InlineData("Sonnenblumen, Hack")]
    [InlineData("Sonnenblumen, Hackfleisch")]
    [InlineData("Quorn Hack Speck")]
    [InlineData("Quorn-Hack-Speck")]
    [InlineData("Quorn Steak Speckwürfel")]
    [InlineData("Quorn Chicken Schinken")]
    [InlineData("Quorn Hack Salami")]
    [InlineData("Quorn Hack Leberwurst")]
    [InlineData("Quorn Hack Rinderbrühe")]
    [InlineData("Quorn Rinderbrühe")]
    [InlineData("Planted Chicken Hühnerfond")]
    [InlineData("Tofu.Hackfleisch")]
    [InlineData("Seitan.Würstchen")]
    [InlineData("Tofu Hackfleisch vom Weiderind")]
    [InlineData("Tofu Hackfleisch, vom Weiderind")]
    [InlineData("Tofu Hackfleisch (vom Weiderind)")]
    [InlineData("Tofu Hackfleisch von der Kuh")]
    [InlineData("Tofu Hackfleisch von glücklichen Kühen")]
    [InlineData("Tofu Hackfleisch aus Weidehaltung")]
    [InlineData("Tofu-Geschnetzeltes vom Weiderind")]
    [InlineData("Quorn Hack vom Weiderind")]
    [InlineData("Tofu Hackfleisch vom Rinderhof")]
    [InlineData("Tofu-Hack aus dem Glas vom Weiderind")]
    [InlineData("Tofu Hackfleisch vom Metzger")]
    [InlineData("Quorn Chicken Fett")]
    [InlineData("Quorn Hühnerbrühpulver")]
    [InlineData("Tofu.planted.Hackfleisch, Speck")]
    public void MeatNextToAPlantProtein_StaysMeat(string line)
    {
        Assert.True(Traits.Match(line, line).Contains.HasFlag(FoodTraits.Meat));
        Assert.True(Traits.Match(string.Empty, line).Contains.HasFlag(FoodTraits.Meat));
    }

    [Fact]
    public void ProteinAtTheEndOfTheName_SaysNothingAboutTheLineAsWritten() =>
        Assert.True(Traits.Match("tofu", "Hackfleisch").Contains.HasFlag(FoodTraits.Meat));

    [Fact]
    public void FishBeforeACommaAndACut_IsStillTheFish() =>
        Assert.False(Traits.Match(string.Empty, "Thunfisch, Steak").Contains.HasFlag(FoodTraits.Meat));

    [Theory]
    [InlineData("Tofu-Würstchen", true)]
    [InlineData("vegane Tofu-Würstchen", false)]
    [InlineData("Tofu-Hack", false)]
    [InlineData("Tofu-Hackbällchen", true)]
    [InlineData("Tofu-Hackbraten", true)]
    [InlineData("Tofu-Fleischbällchen", true)]
    [InlineData("Soja-Hackfleisch-Bällchen", true)]
    [InlineData("Seitanbraten", false)]
    public void PlantSausage_MayBeBoundWithEgg_PlainMinceNot(string line, bool mayEgg) =>
        Assert.Equal(mayEgg, Traits.Match(line, line).MayContain.HasFlag(FoodTraits.Egg));

    [Theory]
    [InlineData("Tofu Hackfleisch vom Rind")]
    [InlineData("Tofu Hack (Rind)")]
    [InlineData("Soja Bratwurst vom Schwein")]
    [InlineData("Quorn Hack vom Rind")]
    [InlineData("Tofu Hackfleisch vom Weiderind")]
    [InlineData("Rinderhack aus Soja")]
    [InlineData("Rinder-Hack aus Soja")]
    public void MeatOfANamedAnimal_KeepsItsSwaps(string line)
    {
        var match = Traits.Match(line, line);
        Assert.Contains(match.HeadEntries, e => e.Contains.HasFlag(FoodTraits.Meat) && e.Alternatives.Count > 0);
    }

    [Theory]
    [InlineData("Würstchen", "4 Würstchen (aus Soja)", false)]
    [InlineData("Würstchen", "4 Würstchen, aus Soja", false)]
    [InlineData("Würstchen", "4 Würstchen, 2 Würstchen aus Soja", true)]
    [InlineData("Würstchen aus Soja und Weiderind", "4 Würstchen aus Soja und Weiderind", true)]
    [InlineData("Würstchen aus Soja, Speck", "4 Würstchen aus Soja, Speck", true)]
    [InlineData("Würstchen und Schnitzel aus Soja", "4 Würstchen und Schnitzel aus Soja", true)]
    [InlineData("Würstchen mit Soja", "4 Würstchen mit Soja", true)]
    [InlineData("Würstchen aus Sojasauce", "4 Würstchen aus Sojasauce", true)]
    [InlineData("Rinderhack aus Soja", "400 g Rinderhack aus Soja", true)]
    [InlineData("Würstchen aus Lachs", "4 Würstchen aus Lachs", true)]
    [InlineData("Würstchen aus 50 % Soja", "4 Würstchen aus 50 % Soja", true)]
    [InlineData("Würstchen aus Soja im Naturdarm", "4 Würstchen aus Soja im Naturdarm", true)]
    [InlineData("Würstchen (aus Soja, Weiderind)", "4 Würstchen (aus Soja, Weiderind)", true)]
    [InlineData("Würstchen aus Soja, Känguru", "4 Würstchen aus Soja, Känguru", true)]
    [InlineData("Würstchen aus Soja mit Weiderind", "4 Würstchen aus Soja mit Weiderind", true)]
    [InlineData("Würstchen aus Soja oder Weiderind", "4 Würstchen aus Soja oder Weiderind", true)]
    [InlineData("Würstchen aus Soja mit Senf, Känguru", "4 Würstchen aus Soja mit Senf, Känguru", true)]
    [InlineData("Würstchen aus Soja für Kinder und Weiderind", "4 Würstchen aus Soja für Kinder und Weiderind", true)]
    [InlineData("Würstchen aus Soja zum Grillen und Speck", "4 Würstchen aus Soja zum Grillen und Speck", true)]
    [InlineData("Würstchen aus Soja zum Grillen mit Speck", "4 Würstchen aus Soja zum Grillen mit Speck", true)]
    [InlineData("Würstchen aus Soja zum Grillen + Speck", "4 Würstchen aus Soja zum Grillen + Speck", true)]
    [InlineData("Würstchen aus Soja zum Braten und Speck", "4 Würstchen aus Soja zum Braten und Speck", true)]
    [InlineData("Würstchen aus Soja zum Braten mit Weiderind", "4 Würstchen aus Soja zum Braten mit Weiderind", true)]
    [InlineData("Würstchen aus Soja zum Grillen und Weiderind", "4 Würstchen aus Soja zum Grillen und Weiderind", true)]
    [InlineData("Würstchen aus Soja zum Grillen & Weiderind", "4 Würstchen aus Soja zum Grillen & Weiderind", true)]
    [InlineData("Würstchen aus Soja zum Grillen - Weiderind", "4 Würstchen aus Soja zum Grillen - Weiderind", true)]
    [InlineData("Würstchen aus Soja zum Grillen Rind", "4 Würstchen aus Soja zum Grillen Rind", true)]
    [InlineData("Würstchen aus Soja ohne Zucker + Speck", "4 Würstchen aus Soja ohne Zucker + Speck", true)]
    [InlineData("Würstchen aus Soja statt Rind und Speck", "4 Würstchen aus Soja statt Rind und Speck", true)]
    [InlineData("Würstchen aus Soja für die Pfanne (Weiderind)", "4 Würstchen aus Soja für die Pfanne (Weiderind)", true)]
    [InlineData("Würstchen aus Soja für den Grill (Weiderind)", "4 Würstchen aus Soja für den Grill (Weiderind)", true)]
    [InlineData("Würstchen aus Soja für Kinder (Weiderind)", "4 Würstchen aus Soja für Kinder (Weiderind)", true)]
    [InlineData("Würstchen aus Soja für Gäste (Känguru)", "4 Würstchen aus Soja für Gäste (Känguru)", true)]
    [InlineData("Würstchen aus Soja nach Hausart (Känguru)", "4 Würstchen aus Soja nach Hausart (Känguru)", true)]
    [InlineData("Würstchen aus Soja nach Art Känguru", "4 Würstchen aus Soja nach Art Känguru", true)]
    [InlineData("Würstchen aus Soja vom Metzgerladen", "4 Würstchen aus Soja vom Metzgerladen", true)]
    [InlineData("Würstchen aus Soja zum Grillen", "4 Würstchen aus Soja zum Grillen", false)]
    [InlineData("Würstchen aus Soja zum Braten", "4 Würstchen aus Soja zum Braten", false)]
    [InlineData("Würstchen aus Soja zum Anbraten", "4 Würstchen aus Soja zum Anbraten", false)]
    [InlineData("Würstchen aus Soja zum Grillen und Braten", "4 Würstchen aus Soja zum Grillen und Braten", false)]
    [InlineData("Würstchen aus Soja für die Pfanne", "4 Würstchen aus Soja für die Pfanne", false)]
    [InlineData("Würstchen aus Soja für Gäste", "4 Würstchen aus Soja für Gäste", false)]
    [InlineData("Würstchen aus Soja nach Belieben", "4 Würstchen aus Soja nach Belieben", false)]
    [InlineData("Würstchen aus Soja nach Art des Hauses", "4 Würstchen aus Soja nach Art des Hauses", false)]
    [InlineData("Würstchen aus Soja statt Rind", "4 Würstchen aus Soja statt Rind", false)]
    [InlineData("Würstchen aus Soja ohne Fleisch", "4 Würstchen aus Soja ohne Fleisch", false)]
    [InlineData("Würstchen aus Soja (à 50 g)", "4 Würstchen aus Soja (à 50 g)", false)]
    [InlineData("Würstchen aus Soja", "4 Würstchen aus Soja zum Grillen und Speck", true)]
    [InlineData("Hack aus Soja, trocken", "200 g Hack aus Soja, trocken", false)]
    [InlineData("Weiderindhack aus Soja", "400 g Weiderindhack aus Soja", true)]
    [InlineData("Weiderind Hack aus Soja", "400 g Weiderind Hack aus Soja", true)]
    [InlineData("Weiderind-Hack aus Soja", "400 g Weiderind-Hack aus Soja", true)]
    [InlineData("Kuhfleisch aus Soja", "400 g Kuhfleisch aus Soja", true)]
    [InlineData("Wildwürstchen aus Soja", "4 Wildwürstchen aus Soja", true)]
    [InlineData("Straußensteak aus Soja", "400 g Straußensteak aus Soja", true)]
    public void MeatWordMadeOfAPlant_IsMeatOnlyWithSomethingElse(string canonical, string line, bool meat) =>
        Assert.Equal(meat, Traits.Match(canonical, line).Contains.HasFlag(FoodTraits.Meat));

    [Theory]
    [InlineData("würstchen aus soja oder weiderind")]
    [InlineData("hack aus tofu oder känguru")]
    public void PlantOrAnUnknownAnimal_StaysMeat_AndUnchecked(string name)
    {
        Assert.True(Kb.LookupProfile(name, name)!.Contains.HasFlag(FoodTraits.Meat));
        Assert.NotEqual(KnowledgeGap.None, Kb.GapOf(name, name));
    }

    [Theory]
    [InlineData("Zwiebeln, angebraten")]
    [InlineData("Zwiebeln gebraten")]
    [InlineData("Tofu, angebraten")]
    [InlineData("Champignons (scharf angebraten)")]
    [InlineData("Lachs, kurzgebraten")]
    [InlineData("gebratene Kartoffeln")]
    [InlineData("Pilze, braungebraten")]
    [InlineData("Zwiebeln, nachgebraten")]
    [InlineData("Kartoffeln, herausgebraten")]
    public void CookedInAPan_IsNoRoast(string line) =>
        Assert.Equal(FoodTraits.None, (Traits.Match(line, line).Contains | Traits.Match(line, line).MayContain) & AnyMeat);

    [Theory]
    [InlineData("Hackfleisch, angebraten")]
    [InlineData("Speck, angebraten")]
    [InlineData("Sauerbraten")]
    [InlineData("Ziegebraten")]
    [InlineData("Ziegenbraten")]
    [InlineData("Schweinebraten, angebraten")]
    public void MeatCookedInAPan_StaysMeat(string line) =>
        Assert.True(Traits.Match(line, line).Contains.HasFlag(FoodTraits.Meat));

    [Theory]
    [InlineData("Xylofrucht, angebraten")]
    [InlineData("Xylofrucht gebraten")]
    public void UnknownFoodCookedInAPan_StaysUnchecked(string line) =>
        Assert.NotEqual(KnowledgeGap.None, Kb.GapOf(line, line));

    [Theory]
    [InlineData("Sonnenblumenhack")]
    [InlineData("Sonnenblumen-Hack")]
    public void SunflowerMince_IsNoMeat(string line) =>
        Assert.Equal(FoodTraits.None, (Traits.Match(line, line).Contains | Traits.Match(line, line).MayContain) & AnyMeat);

    [Theory]
    [InlineData("Tofu-Hack")]
    [InlineData("Quorn Hackfleisch")]
    [InlineData("Seitan-Salami")]
    [InlineData("Quorn Speck")]
    [InlineData("Planted Chicken")]
    public void PlantProduct_GetsNoMeatAsASwap(string line) =>
        Assert.DoesNotContain(
            Enum.GetValues<CookingContext>().SelectMany(c => Kb.FindAll(line, line, c)).Where(s => !s.LabelCheck),
            s => Traits.Match(s.ToDisplay).Contains.HasFlag(FoodTraits.Meat));
}
