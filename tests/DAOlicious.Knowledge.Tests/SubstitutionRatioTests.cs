using DAOlicious.Domain;
using DAOlicious.Knowledge;

namespace DAOlicious.Knowledge.Tests;

/// <summary>The optional "ratio" of a substitute (ADR 0034): read, validated, 1:1 stored as none.</summary>
public sealed class SubstitutionRatioTests
{
    private static string Entry(string ratio) =>
        $$"""[ { "fromCanonical": "milch", "toDisplay": "A", "context": "Any", "quality": "Equivalent", "note": "", "fixes": ["Lactose"]{{ratio}} } ]""";

    [Fact]
    public void Ratio_IsRead_AndOneToOneMeansNone()
    {
        Assert.Equal(0.5, Assert.Single(SubstitutionRepository.LoadFromJson(Entry(""", "ratio": 0.5"""))).ToDomain().Ratio);
        Assert.Null(Assert.Single(SubstitutionRepository.LoadFromJson(Entry(""", "ratio": 1"""))).Ratio);
        Assert.Null(Assert.Single(SubstitutionRepository.LoadFromJson(Entry(""))).Ratio);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("11")]
    public void NonsenseRatio_FailsFast(string ratio) =>
        Assert.Throws<InvalidOperationException>(() => SubstitutionRepository.LoadFromJson(Entry($""", "ratio": {ratio}""")));

    [Fact]
    public void Starch_ForBinding_IsHalfTheFlour()
    {
        var kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

        var starch = kb.FindAll("mehl", "2 EL Mehl", CookingContext.Sauce).First(s => s.ToDisplay == "Speisestärke");

        Assert.Equal(0.5, starch.Ratio);
    }

    [Theory]
    [InlineData("hackfleisch", "500 g Hackfleisch", "Sojahack (Sojagranulat)", 0.33)]
    [InlineData("hackfleisch", "500 g Hackfleisch", "Rote Linsen", 0.4)]
    [InlineData("rindergulasch", "600 g Rindergulasch", "Sojaschnetzel", 0.33)]
    public void DrySubstitutesForMeat_AreWeighedDry(string canonical, string line, string substitute, double ratio)
    {
        var kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

        var sub = kb.FindAll(canonical, line, CookingContext.Sauce).First(s => s.ToDisplay == substitute);

        Assert.Equal(ratio, sub.Ratio);
    }
}
