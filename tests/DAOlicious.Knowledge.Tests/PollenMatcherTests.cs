using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Pollen food syndrome in the knowledge base (ADR 0071, stage 1): which lines carry a pollen
/// kind, which kinds cooking removes, and that a substitute takes the cross-reaction away.
/// </summary>
public class PollenMatcherTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private static readonly RecipeScorer Scorer = new(Kb, Kb);

    [Theory]
    [InlineData("Karottenkuchen", FoodTraits.BirchPollenFoods | FoodTraits.MugwortPollenFoods)]
    [InlineData("3 Rüebli", FoodTraits.BirchPollenFoods | FoodTraits.MugwortPollenFoods)]
    [InlineData("2 Äpfel", FoodTraits.BirchPollenFoods)]
    [InlineData("200 ml Sojadrink", FoodTraits.BirchPollenFoods)]
    [InlineData("1 Knollensellerie", FoodTraits.BirchPollenFoods | FoodTraits.MugwortPollenFoods)]
    [InlineData("4 Tomaten", FoodTraits.GrassPollenFoods)]
    [InlineData("50 g Erdnüsse", FoodTraits.GrassPollenFoods)]
    [InlineData("1 Bund Petersilie", FoodTraits.MugwortPollenFoods)]
    [InlineData("1 Mango", FoodTraits.MugwortPollenFoods)]
    [InlineData("1 Zuckermelone", FoodTraits.RagweedPollenFoods)]
    [InlineData("1 Honigmelone", FoodTraits.RagweedPollenFoods)]
    [InlineData("1/2 Wassermelone", FoodTraits.RagweedPollenFoods)]
    [InlineData("1 Cantaloupe-Melone", FoodTraits.RagweedPollenFoods)]
    [InlineData("1 Salatgurke", FoodTraits.RagweedPollenFoods)]
    [InlineData("4 Gewürzgürkchen", FoodTraits.RagweedPollenFoods)]
    [InlineData("4 Essiggurken", FoodTraits.RagweedPollenFoods)]
    [InlineData("2 Zucchetti", FoodTraits.RagweedPollenFoods)]
    [InlineData("300 g Zucchininudeln", FoodTraits.RagweedPollenFoods)]
    [InlineData("2 reife Bananen", FoodTraits.RagweedPollenFoods)]
    [InlineData("1 Kochbanane", FoodTraits.RagweedPollenFoods)]
    [InlineData("200 g Tzatziki", FoodTraits.RagweedPollenFoods)]
    [InlineData("200 g Tsatsiki", FoodTraits.RagweedPollenFoods)]
    [InlineData("200 g Zaziki", FoodTraits.RagweedPollenFoods)]
    [InlineData("1 Gürkli", FoodTraits.RagweedPollenFoods)]
    [InlineData("4 Essiggürkli", FoodTraits.RagweedPollenFoods)]
    [InlineData("4 Gewürzgürkli", FoodTraits.RagweedPollenFoods)]
    [InlineData("1 Zucchetto", FoodTraits.RagweedPollenFoods)]
    [InlineData("2 Zucchine", FoodTraits.RagweedPollenFoods)]
    [InlineData("2 Zuchini", FoodTraits.RagweedPollenFoods)]
    [InlineData("2 Zuccini", FoodTraits.RagweedPollenFoods)]
    [InlineData("1 cucumber", FoodTraits.RagweedPollenFoods)]
    [InlineData("2 courgettes", FoodTraits.RagweedPollenFoods)]
    public void Line_CarriesItsPollenKinds(string line, FoodTraits kinds) =>
        Assert.Equal(kinds, Matcher.Match(string.Empty, line).Contains & PollenKinds.All);

    [Theory]
    [InlineData("1 EL Apfelessig")]
    [InlineData("2 EL Apfeldicksaft")]
    [InlineData("2 EL Sojasauce")]
    [InlineData("1 EL Sojaöl")]
    [InlineData("300 g Kürbis")]
    [InlineData("1 Bund Gurkenkraut")]
    [InlineData("1 Wassermelonenrettich")]
    [InlineData("1 Wassermelonen-Rettich")]
    [InlineData("2 Melonenrettiche")]
    [InlineData("1 watermelon radish")]
    [InlineData("2 EL Gurkengewürz")]
    [InlineData("2 EL Gurken-Gewürz")]
    [InlineData("1 Seegurke")]
    [InlineData("1 Melonenbirne")]
    [InlineData("2 EL Mandelmus")]
    public void Line_WithoutPollenKind(string line)
    {
        var match = Matcher.Match(string.Empty, line);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & PollenKinds.All);
    }

    [Theory]
    [InlineData("1 Pck. Gurkengewürzmischung")]
    [InlineData("1 Pck. Gurken-Gewürzmischung")]
    public void PicklingSpiceMix_HoldsNoCucumber_ButStaysASpiceMix(string line)
    {
        var match = Matcher.Match(string.Empty, line);

        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.RagweedPollenFoods));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Mustard | FoodTraits.Celery));
    }

    [Fact]
    public void NutsOfNoKind_MayCrossReactWithBirch_NutFreeDoesNot()
    {
        Assert.True(Matcher.Match(string.Empty, "100 g gehackte Nüsse").MayContain.HasFlag(FoodTraits.BirchPollenFoods));
        Assert.False(Matcher.Match(string.Empty, "50 g Cashew-Nüsse").MayContain.HasFlag(FoodTraits.BirchPollenFoods));
        var free = Matcher.Match(string.Empty, "100 g nussfreie Schokolade");
        Assert.False((free.Contains | free.MayContain).HasFlag(FoodTraits.BirchPollenFoods));
    }

    [Theory]
    [InlineData("gemischtes gemüse")]
    [InlineData("obstsalat")]
    [InlineData("remoulade")]
    [InlineData("sushi")]
    public void Mixes_MayHoldARagweedFood(string name) =>
        Assert.True(Matcher.Match(name, name).MayContain.HasFlag(FoodTraits.RagweedPollenFoods));

    [Fact]
    public void HeatLabile_FruitAndTomato_NotCeleryCarrotOrSoy()
    {
        TraitEntry Entry(string key)
        {
            return Matcher.Entries.First(e => e.Key == key && e.Mode == TraitMatchMode.Part);
        }

        Assert.Equal(FoodTraits.BirchPollenFoods, Entry("apfel").HeatLabile);
        Assert.Equal(FoodTraits.GrassPollenFoods, Entry("tomate").HeatLabile);
        Assert.Equal(FoodTraits.RagweedPollenFoods, Entry("gurke").HeatLabile);
        Assert.Equal(FoodTraits.RagweedPollenFoods, Entry("banane").HeatLabile);
        Assert.Equal(FoodTraits.None, Entry("sellerie").HeatLabile);
        Assert.Equal(FoodTraits.None, Entry("karotte").HeatLabile);
        Assert.Equal(FoodTraits.None, Entry("soja").HeatLabile);
    }

    [Fact]
    public void HeatLabile_OfAKindTheEntryDoesNotCarry_FailsOnLoad()
    {
        const string json = """{ "entries": [ { "key": "apfel", "contains": ["Fructose"], "heatLabile": ["BirchPollenFoods"] } ] }""";

        _ = Assert.Throws<InvalidOperationException>(() => TraitMatcher.LoadFromJson(json));
    }

    [Fact]
    public void Substitute_TakesTheCrossReactionOfTheOriginal_AndBringsItsOwn()
    {
        var tomato = Assert.Single(Scorer.CollectFlags(
            [new RecipeIngredient("500 g passierte Tomaten", "passierte tomaten", null, StructuralRole.Defining, CookingContext.Sauce)]));

        Assert.True(tomato.Contains.HasFlag(FoodTraits.GrassPollenFoods));
        Assert.All(tomato.Candidates, c => Assert.False(c.Remaining!.AnyTraits.HasFlag(FoodTraits.GrassPollenFoods), c.ToDisplay));

        var milk = Assert.Single(Scorer.CollectFlags(
            [new RecipeIngredient("500 ml Milch", "milch", null, StructuralRole.Defining, CookingContext.Any)]));
        var soy = milk.Candidates.Single(c => c.ToDisplay == "Sojadrink");
        Assert.True(soy.Remaining!.Contains.HasFlag(FoodTraits.BirchPollenFoods));
    }
}
