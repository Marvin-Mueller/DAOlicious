using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>histamine-measured.json (ADR 0075): measured contents per food group, fail-fast parsing.</summary>
public class MeasuredHistamineRepositoryTests
{
    private static readonly MeasuredHistamineRepository Embedded = MeasuredHistamineRepository.LoadEmbedded();
    private static readonly string[] Sources = ["CB20", "SP18", "EFSA-BA"];

    [Theory]
    [InlineData("Parmesan", "raw-milk-cheese")]
    [InlineData("Gruyère", "raw-milk-cheese")]
    [InlineData("Salami", "dry-fermented-sausage")]
    [InlineData("Thunfisch aus der Dose", "canned-fish")]
    [InlineData("Ölsardinen", "canned-fish")]
    [InlineData("Spinat", "spinach")]
    [InlineData("Weißwein", "white-wine")]
    [InlineData("Fischsauce", "fish-sauce")]
    [InlineData("Fischsoße", "fish-sauce")]
    [InlineData("Sauerkraut", "fermented-vegetables")]
    [InlineData("Harzer Käse", "acid-curd-cheese")]
    [InlineData("Naturjoghurt", "yoghurt")]
    [InlineData("Prosecco", "sparkling-wine")]
    [InlineData("Crémant", "sparkling-wine")]
    [InlineData("Portwein", "fortified-wine")]
    public void Embedded_KnowsTheGroup(string name, string group) =>
        Assert.Equal(group, Embedded.Lookup(name)!.Group);

    [Theory]
    [InlineData("Spinatpesto")]
    [InlineData("Tomatenmark")]
    [InlineData("Avocado")]
    [InlineData("Schokolade")]
    [InlineData("Thunfisch")]
    [InlineData("Sardinen")]
    [InlineData("Hartkäse")]
    [InlineData("Raclettekäse")]
    [InlineData("Emmentaler")]
    [InlineData("Sherryessig")]
    [InlineData("Sojajoghurt")]
    [InlineData("Essiggurken")]
    [InlineData("Blauschimmel")]
    public void Embedded_OtherNames_HaveNoData(string name) => Assert.Null(Embedded.Lookup(name));

    [Fact]
    public void Embedded_EveryGroup_HasASourceAndSamples() =>
        Assert.All(Embedded.Groups, g =>
        {
            Assert.Contains(g.Source, Sources);
            Assert.True(g.Samples > 0);
            Assert.True(g.Typical <= g.Max);
        });

    [Fact]
    public void Embedded_RawMilkCheese_MatchesThePublishedTable()
    {
        var cheese = Embedded.Lookup("bergkäse")!;

        Assert.Equal(new MeasuredHistamine("raw-milk-cheese", "CB20", 20, 18.38m, 59.37m, 389.86m), cheese);
        Assert.Equal(18.38m, cheese.Typical);
    }

    [Fact]
    public void Embedded_FishSauce_MatchesEfsaTable10() =>
        Assert.Equal(new MeasuredHistamine("fish-sauce", "EFSA-BA", 72, 180m, 197m, 758m), Embedded.Lookup("nam pla"));

    [Fact]
    public void Embedded_WithoutMedian_TypicalIsTheMean() =>
        Assert.Equal(31.77m, Embedded.Lookup("spinat")!.Typical);

    [Theory]
    [InlineData("""{"foods":[{"group":"g","source":"S","samples":1,"mean":1,"min":0,"max":2,"keys":["a","A"]}]}""")]
    [InlineData("""{"foods":[{"group":"g","source":"S","samples":1,"mean":3,"min":0,"max":2,"keys":["a"]}]}""")]
    [InlineData("""{"foods":[{"group":"g","source":"S","samples":1,"mean":1,"min":1.5,"max":2,"keys":["a"]}]}""")]
    [InlineData("""{"foods":[{"group":"g","source":"S","samples":1,"median":0.5,"mean":1,"min":0.8,"max":2,"keys":["a"]}]}""")]
    [InlineData("""{"foods":[{"group":"g","source":"S","samples":0,"mean":1,"min":0,"max":2,"keys":["a"]}]}""")]
    [InlineData("""{"foods":[{"group":"g","samples":1,"mean":1,"min":0,"max":2,"keys":["a"]}]}""")]
    [InlineData("""{"foods":[{"group":"g","source":"S","samples":1,"mean":1,"min":0,"max":2,"keys":[]}]}""")]
    public void LoadFromJson_RejectsBadEntries(string json) =>
        Assert.Throws<InvalidOperationException>(() => MeasuredHistamineRepository.LoadFromJson(json));

    [Fact]
    public void Milligrams_NeedsAKnownAmount()
    {
        Assert.Equal(1.5m, MeasuredHistamine.Milligrams(30m, 50m));
        Assert.Null(MeasuredHistamine.Milligrams(30m, null));
        Assert.Null(MeasuredHistamine.Milligrams(30m, 0m));
    }
}
