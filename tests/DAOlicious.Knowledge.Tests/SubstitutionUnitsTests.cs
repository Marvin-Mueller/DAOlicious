using DAOlicious.Domain;
using DAOlicious.Knowledge;

namespace DAOlicious.Knowledge.Tests;

/// <summary>"perUnit" in traits.json: substitutes in their own unit, from sourced amounts (sources.md GEL, EGG, SEED).</summary>
public sealed class SubstitutionUnitsTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    [Fact]
    public void Agar_ForGelatineSheets_IsGivenInTeaspoons()
    {
        var agar = Kb.FindAll("gelatine", "6 Blatt Gelatine", CookingContext.Sauce).First(s => s.ToDisplay == "Agar-Agar");

        var unit = Assert.Single(agar.Units);
        Assert.Equal((6.0, 0.75, "TL"), (unit.Per, unit.Amount, unit.Unit));
        Assert.Contains("Blatt", unit.From);
        Assert.Equal(0.125, unit.Ratio);
    }

    [Theory]
    [InlineData("Gemahlene Leinsamen mit Wasser", 1, "EL")]
    [InlineData("Aquafaba (Kichererbsenwasser)", 3, "EL")]
    [InlineData("Apfelmus (ungesüsst)", 60, "g")]
    public void EggSubstitutes_ForEggsInPieces_HaveTheirAmountPerEgg(string substitute, double amount, string unit)
    {
        var sub = Kb.FindAll("eier", "2 Eier", CookingContext.Baking).First(s => s.ToDisplay == substitute);

        var perEgg = Assert.Single(sub.Units, u => u.From.Contains("Stück"));
        Assert.Equal((1.0, amount, unit), (perEgg.Per, perEgg.Amount, perEgg.Unit));
        var perGrams = Assert.Single(sub.Units, u => u.From.Contains("g")); // "100 g Vollei": about 50 g per egg
        Assert.Equal((50.0, amount, unit), (perGrams.Per, perGrams.Amount, perGrams.Unit));
    }

    [Theory]
    [InlineData("walnuss", "10 Walnüsse", CookingContext.Baking, 4)]
    [InlineData("walnuesse", "10 Walnüsse", CookingContext.RawTopping, 4)]
    [InlineData("baumnusskerne", "8 Baumnusskerne", CookingContext.Baking, 4)]
    [InlineData("walnusshälften", "8 Walnusshälften", CookingContext.RawTopping, 2)]
    [InlineData("baumnusshälften", "12 Baumnusshälften", CookingContext.Baking, 2)]
    [InlineData("halbe walnüsse", "10 halbe Walnüsse", CookingContext.Baking, 2)]
    [InlineData("halbe baumnüsse", "10 halbe Baumnüsse", CookingContext.RawTopping, 2)]
    public void PumpkinSeeds_ForWalnutsInPieces_AreGivenInGrams(string canonical, string line, CookingContext context, double grams)
    {
        var seeds = Kb.FindAll(canonical, line, context).First(s => s.ToDisplay.EndsWith("Kürbiskerne", StringComparison.Ordinal));

        var unit = Assert.Single(seeds.Units);
        Assert.Equal((1.0, grams, "g"), (unit.Per, unit.Amount, unit.Unit));
        Assert.Contains("Stück", unit.From);
    }

    [Fact]
    public void SubstituteWithoutPerUnit_HasNone() =>
        Assert.All(Kb.FindAll("sahne", "200 ml Sahne", CookingContext.Sauce), s => Assert.Empty(s.Units));
}
