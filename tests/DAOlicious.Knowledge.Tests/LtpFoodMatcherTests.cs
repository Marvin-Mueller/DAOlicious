using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Lipid transfer protein allergy at ingest: rose family fruit and tomato carry the trait raw and
/// cooked, foods that only borrow their name do not, and mixed fruit "depends on the product".
/// </summary>
public class LtpFoodMatcherTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();
    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("2 Pfirsiche")]
    [InlineData("1 Dose Pfirsiche")]
    [InlineData("3 Aprikosen")]
    [InlineData("500 g Marillen")]
    [InlineData("200 g Kirschen")]
    [InlineData("500 g Zwetschgen")]
    [InlineData("2 Nektarinen")]
    [InlineData("1 Apfel")]
    [InlineData("200 g Apfelmus")]
    [InlineData("2 dl Apfelsaft")]
    [InlineData("2 Birnen")]
    [InlineData("1 Quitte")]
    [InlineData("250 g Erdbeeren")]
    [InlineData("2 EL Himbeerkonfitüre")]
    [InlineData("100 g Brombeeren")]
    [InlineData("4 Tomaten")]
    [InlineData("1 Dose Pelati")]
    [InlineData("2 EL Tomatenmark")]
    [InlineData("2 EL Ketchup")]
    [InlineData("2 dl Cidre")]
    [InlineData("2 dl Cidre brut")]
    [InlineData("trockener Cidre")]
    [InlineData("200 g Birnbrot")]
    [InlineData("Birnweggen")]
    [InlineData("Hutzelbrot")]
    [InlineData("500 g Mirabellen")]
    [InlineData("Reineclauden")]
    [InlineData("Ringlotten")]
    [InlineData("500 g Steinobst")]
    [InlineData("Mispeln")]
    [InlineData("Aroniabeeren")]
    [InlineData("1 Nashi")]
    [InlineData("2 EL Himbeeressig")]
    [InlineData("Rhabarber-Erdbeer-Konfitüre")]
    [InlineData("Topfen-Marillenstrudel")]
    [InlineData("Müesli ohne Früchte mit Erdbeeren")]
    [InlineData("Tomaten-Paprika-Sauce")]
    [InlineData("2 Tomaten, Paprika")]
    public void LtpFoods_CarryTheTrait_AndHeatNeverLiftsIt(string line)
    {
        var match = Matcher.Match(line, line);
        Assert.True(match.Contains.HasFlag(FoodTraits.LtpFoods));
        Assert.False(match.HeatLabile.HasFlag(FoodTraits.LtpFoods));
    }

    [Theory]
    [InlineData("500 g Erdäpfel")]
    [InlineData("1 Granatapfel")]
    [InlineData("2 Apfelsinen")]
    [InlineData("1 Kirschpaprika")]
    [InlineData("2 cl Kirsch")]
    [InlineData("1 EL Apfelessig")]
    [InlineData("1 Bund Apfelminze")]
    [InlineData("2 EL Orangenmarmelade")]
    [InlineData("100 g Heidelbeeren")]
    [InlineData("500 g Kartoffeln")]
    [InlineData("1 Aubergine")]
    [InlineData("Heidelbeerkonfitüre")]
    [InlineData("2 EL Heidelbeer-Konfitüre")]
    [InlineData("2 EL Heidelbeer Konfitüre")]
    [InlineData("Schwarze Johannisbeerkonfitüre")]
    [InlineData("Preiselbeerkonfitüre")]
    [InlineData("Feigenkonfitüre")]
    [InlineData("Zwiebelmarmelade")]
    [InlineData("Chilimarmelade")]
    [InlineData("Bitterorangen-Marmelade")]
    [InlineData("Rhabarberkompott")]
    [InlineData("Mango-Eis")]
    [InlineData("Kaffee-Eis")]
    [InlineData("Topfenstrudel")]
    [InlineData("4 Baumtomaten")]
    [InlineData("Tomatenpaprika")]
    [InlineData("Apfelpaprika")]
    [InlineData("1 Birnenkürbis")]
    [InlineData("1 Bund Tomatenbasilikum")]
    [InlineData("Himbeergeist")]
    [InlineData("Obstbrand")]
    [InlineData("Obstessig")]
    [InlineData("Fruchtzucker")]
    [InlineData("fruchtiges Olivenöl")]
    [InlineData("Meeresfrüchte")]
    [InlineData("Zitrusfrüchte")]
    [InlineData("Goji-Beeren")]
    [InlineData("Müesli ohne Früchte")]
    [InlineData("Müesli ohne Obst")]
    [InlineData("Pizzasauce ohne Tomaten")]
    [InlineData("Gemüse ohne Tomaten")]
    public void OtherFoods_DoNot(string line)
    {
        var match = Matcher.Match(line, line);
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.LtpFoods));
    }

    [Theory]
    [InlineData("Müesli")]
    [InlineData("Trockenfrüchte")]
    [InlineData("Fruchtsaft")]
    [InlineData("Smoothie")]
    [InlineData("Obstsalat")]
    [InlineData("Konfitüre")]
    [InlineData("Marmelade")]
    [InlineData("BBQ-Sauce")]
    [InlineData("Pizzasauce")]
    [InlineData("Pizza-Sauce")]
    [InlineData("Guacamole")]
    [InlineData("Gemüse")]
    [InlineData("Obstwein")]
    [InlineData("Fruchtjoghurt")]
    [InlineData("Früchtejoghurt")]
    [InlineData("Fruchtquark")]
    [InlineData("Früchtebrot")]
    [InlineData("Waldbeerjoghurt")]
    [InlineData("Obst")]
    [InlineData("Beeren")]
    [InlineData("Rote Grütze")]
    [InlineData("Kompott")]
    [InlineData("Berliner")]
    [InlineData("Spitzbuben")]
    [InlineData("Linzertorte")]
    [InlineData("Strudel")]
    [InlineData("Obst-Topfenstrudel")]
    [InlineData("Vierfrucht-Konfitüre")]
    [InlineData("Honigkonfitüre")]
    [InlineData("Mango und Konfitüre")]
    [InlineData("Konfitüre (Heidelbeer)")]
    [InlineData("Obstsalat ohne Erdbeeren")]
    [InlineData("Obstsalat ohne Kiwi und Erdbeeren")]
    [InlineData("Smoothie ohne Erdbeeren")]
    [InlineData("Müesli ohne Äpfel")]
    [InlineData("Müesli ohne Früchte mit Konfitüre")]
    [InlineData("Gemüse ohne Äpfel")]
    public void MixedFoods_DependOnTheProduct(string line)
    {
        var match = Matcher.Match(line, line);
        Assert.False(match.Contains.HasFlag(FoodTraits.LtpFoods));
        Assert.True(match.MayContain.HasFlag(FoodTraits.LtpFoods));
    }

    [Theory]
    [InlineData("Fruchtjoghurt", FoodTraits.Milk)]
    [InlineData("Obstwein", FoodTraits.Alcohol)]
    [InlineData("Cidre", FoodTraits.Alcohol)]
    [InlineData("Birnbrot", FoodTraits.Gluten)]
    [InlineData("Früchtebrot", FoodTraits.Gluten)]
    [InlineData("Topfenstrudel", FoodTraits.Milk)]
    public void TheFoodBehindTheFruit_KeepsItsOwnTraits(string line, FoodTraits own) =>
        Assert.True(Matcher.Match(line, line).Contains.HasFlag(own));

    [Theory]
    [InlineData("fruchtjoghurt", "Laktosefreier Joghurt")]
    [InlineData("früchtejoghurt", "Laktosefreier Joghurt")]
    [InlineData("fruchtquark", "Laktosefreier Quark")]
    [InlineData("früchtebrot", "Glutenfreies Brot")]
    public void UnnamedFruit_KeepsTheSwapsOfTheFoodBehindIt(string name, string swap) =>
        Assert.Contains(Knowledge.FindAll(name, name, CookingContext.Any), s => s.ToDisplay == swap);
}
