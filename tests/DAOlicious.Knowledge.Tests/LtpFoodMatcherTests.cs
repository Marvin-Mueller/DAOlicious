using System.Diagnostics;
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
    [InlineData("Birnen-Brot")]
    [InlineData("Schnitzbrot")]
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
    [InlineData("Kirsch-Rhabarber-Kompott")]
    [InlineData("Kirsch-Ingwer-Konfitüre")]
    [InlineData("Kirsch-Topfen-Strudel")]
    [InlineData("Kirsch-Topfenstrudel")]
    [InlineData("Kirsch-Honig-Eis")]
    [InlineData("Kirsch-Schoko-Eis")]
    [InlineData("Kirsch-Streusel")]
    [InlineData("2 EL Pesto rosso")]
    [InlineData("Rotes Pesto")]
    [InlineData("Pesto (rot)")]
    [InlineData("Pesto, rot")]
    [InlineData("2 EL rote Pesto")]
    [InlineData("Pesto alla rossa")]
    [InlineData("500 g Reneclauden")]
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
    [InlineData("2 EL hausgemachte Heidelbeerkonfitüre")]
    [InlineData("Mango-Bananen-Konfitüre")]
    [InlineData("Schoko-Bananen-Eis")]
    [InlineData("Spinat-Feta-Strudel")]
    [InlineData("2 cl Kirsch-Schnaps")]
    [InlineData("1 TL rosa Beeren")]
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
    [InlineData("Dörrobstbrot")]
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
    [InlineData("Kirsch Mohn Strudel")]
    [InlineData("Griottes-Ingwer-Konfitüre")]
    [InlineData("Vierfrucht-Orangen-Marmelade")]
    [InlineData("Powidl-Mohn-Strudel")]
    [InlineData("Tuttifrutti-Bananen-Eis")]
    [InlineData("Dörrobst")]
    [InlineData("Pesto (grün oder rot)")]
    [InlineData("Pesto, grün oder rot")]
    [InlineData("Saisonobst")]
    [InlineData("Sommerfrüchte")]
    public void MixedFoods_DependOnTheProduct(string line)
    {
        var match = Matcher.Match(line, line);
        Assert.False(match.Contains.HasFlag(FoodTraits.LtpFoods));
        Assert.True(match.MayContain.HasFlag(FoodTraits.LtpFoods));
    }

    /// <summary>In front of another food "Kirsch-" is mostly the cherry; the spirit stays possible ("Kirsch-Torte").</summary>
    [Theory]
    [InlineData("Kirsch-Torte", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Zuger Kirsch-Torte", FoodTraits.Alcohol, FoodTraits.None)]
    [InlineData("2 cl Kirsch", FoodTraits.Alcohol, FoodTraits.None)]
    [InlineData("2 cl Kirsch-Wasser", FoodTraits.Alcohol, FoodTraits.None)]
    [InlineData("Kirsch- und Rhabarberkompott", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch- & Rhabarberkompott", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch- und Mohnstrudel", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch- und Topfenstrudel", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch- und Bananeneis", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch- und Vanilleeis", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch- und Zitronensorbet", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch- und Käsekuchen", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch- oder Mohnkuchen", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch- und Marzipantorte", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch- und Rhabarbergrütze", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch-/Bananeneis", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch-, Mohn- und Rhabarberkuchen", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch - und Mohnkuchen", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch- Mohnkuchen", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch Kuchen", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch Streuselkuchen", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch Torte", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch & Mandel Kuchen", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch Clafoutis", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch Pie", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch Taschen", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch Plunder", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("Kirsch und Vanille Eis", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("200 ml Kirsch und Vanille Sauce", FoodTraits.None, FoodTraits.Alcohol)]
    [InlineData("1 EL Kirsch und Vanille Eis", FoodTraits.Alcohol, FoodTraits.None)]
    [InlineData("2 cl Kirsch & Schokoladen Eis", FoodTraits.Alcohol, FoodTraits.None)]
    [InlineData("4 cl Kirsch und Vanille Glace", FoodTraits.Alcohol, FoodTraits.None)]
    [InlineData("2 EL Kirsch und Schokoladen Sauce", FoodTraits.Alcohol, FoodTraits.None)]
    [InlineData("20 ml Kirsch und Vanille Eis", FoodTraits.Alcohol, FoodTraits.None)]
    [InlineData("Kirsch- und Zwetschgenwasser", FoodTraits.Alcohol, FoodTraits.None)]
    [InlineData("2 cl Kirsch- oder Himbeergeist", FoodTraits.Alcohol, FoodTraits.None)]
    [InlineData("Kirsch-, Wacholder- und Himbeergeist", FoodTraits.Alcohol, FoodTraits.None)]
    [InlineData("2 cl Kirsch- oder klarer Obstbrand", FoodTraits.Alcohol, FoodTraits.None)]
    [InlineData("2 cl Kirsch und Mandelkuchen", FoodTraits.Alcohol, FoodTraits.None)]
    [InlineData("Zuger Kirsch Torte", FoodTraits.Alcohol, FoodTraits.None)]
    [InlineData("Zuger Kirsch- und Nusstorte", FoodTraits.Alcohol, FoodTraits.None)]
    [InlineData("Kirsch-Edelbrand", FoodTraits.Alcohol, FoodTraits.None)]
    [InlineData("Kirsch-Destillat", FoodTraits.Alcohol, FoodTraits.None)]
    [InlineData("Kirsch-Trester", FoodTraits.Alcohol, FoodTraits.None)]
    [InlineData("Kirsch-Eau-de-vie", FoodTraits.Alcohol, FoodTraits.None)]
    public void Kirsch_IsTheSpirit_OnlyOnItsOwn(string line, FoodTraits contains, FoodTraits may)
    {
        var match = Matcher.Match(line, line);
        Assert.Equal((contains, may), (match.Contains & FoodTraits.Alcohol, match.MayContain & FoodTraits.Alcohol));
        Assert.Equal(may == FoodTraits.Alcohol, match.Contains.HasFlag(FoodTraits.LtpFoods));
    }

    /// <summary>In an ingested recipe the name comes without the amount that tells the spirit.</summary>
    [Fact]
    public void Kirsch_MeasuredWithASpoon_IsTheSpirit_AlsoWhenTheNameLacksTheAmount()
    {
        var match = Matcher.Match("kirsch und vanille eis", "1 EL Kirsch und Vanille Eis");
        Assert.True(match.Contains.HasFlag(FoodTraits.Alcohol));
        Assert.False(match.Contains.HasFlag(FoodTraits.LtpFoods));
    }

    /// <summary>A choice is rated part by part, and "Kirsch-" on its own would be the spirit.</summary>
    [Theory]
    [InlineData("kirsch- oder mohnkuchen", true)]
    [InlineData("kirsch- oder rhabarberkompott", true)]
    [InlineData("rahm oder kirsch- oder mohnkuchen", true)]
    [InlineData("kirsch- oder obstbrand", false)]
    public void Choice_WithACherryThatLacksItsEnd_HoldsTheFruit(string line, bool isFruit)
    {
        var profile = Knowledge.LookupProfile(line, line);
        Assert.Equal(isFruit, profile?.Contains.HasFlag(FoodTraits.LtpFoods));
    }

    [Fact]
    public void ManyFruitsInOneWord_AreReadInTime()
    {
        var line = string.Concat(Enumerable.Repeat("feigen", 200)) + "x Konfitüre";
        var watch = Stopwatch.StartNew();

        _ = Matcher.Match(line, line);

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"{watch.Elapsed}");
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
    [InlineData("früchtebrot", "Glutenfreies Früchtebrot")]
    public void UnnamedFruit_KeepsTheSwapsOfTheFoodBehindIt(string name, string swap) =>
        Assert.Contains(Knowledge.FindAll(name, name, CookingContext.Any), s => s.ToDisplay == swap);
}
