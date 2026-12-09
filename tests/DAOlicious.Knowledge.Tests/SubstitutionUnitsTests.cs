using DAOlicious.Domain;
using DAOlicious.Knowledge;

namespace DAOlicious.Knowledge.Tests;

/// <summary>"perUnit" in traits.json: substitutes in their own unit, from sourced amounts (sources.md GEL, EGG).</summary>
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

    [Fact]
    public void SubstituteWithoutPerUnit_HasNone() =>
        Assert.All(Kb.FindAll("sahne", "200 ml Sahne", CookingContext.Sauce), s => Assert.Empty(s.Units));
}
