using DAOlicious.Domain;
using DAOlicious.Knowledge;

namespace DAOlicious.Knowledge.Tests;

/// <summary>A food the parser drops with its phrase must not leave a cut of meat rated as if it stood alone.</summary>
public sealed class LostFoodTests
{
    /// <summary>Made-up classes.</summary>
    private const string SighiFixture = """
        [
          { "name": "Rindfleisch", "canonical_name": "rindfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Schweinefleisch", "canonical_name": "schweinefleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Schaffleisch", "canonical_name": "schaffleisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Butter", "canonical_name": "butter", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Tomate", "canonical_name": "tomate", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Tomatensauce", "canonical_name": "tomatensauce", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Parmesan", "canonical_name": "parmesan", "category": "Dairy", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Miso", "canonical_name": "miso", "category": "Spices", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Fischsauce", "canonical_name": "fischsauce", "category": "Fish", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Thunfisch", "canonical_name": "thunfisch", "category": "Fish", "class": "Avoid", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiFixture, "[]"));

    private static readonly (string Name, string Cut)[] Cuts = [("hüftsteak", "Hüftsteak"), ("schweinelende", "Schweinelende"), ("lammrücken", "Lammrücken")];

    [Theory]
    [InlineData(", in Tomatensauce")]
    [InlineData(", auf Tomaten")]
    [InlineData(" (in Tomatensauce)")]
    [InlineData(" (und Tomaten)")]
    [InlineData(", in Tomatensauce geschmort")]
    [InlineData(", ohne Knochen und Tomaten")]
    [InlineData(" ohne Knochen – Tomaten")]
    [InlineData(", am Stück – Tomaten")]
    [InlineData(", am Stück - 200 g Tomaten")]
    [InlineData(" ohne Knochen – Kasseler")]
    [InlineData(", vom Metzger — Pastrami")]
    [InlineData(", vom Bauern oder Metzger Kasseler")]
    [InlineData(", 200 g pro Person Kasseler")]
    [InlineData(", in Salz und Zucker")]
    public void FoodThatNothingRated_LeavesTheCutOpen(string rest)
    {
        foreach (var (name, cut) in Cuts)
        {
            foreach (var line in new[] { cut + rest, InSmallLetters(cut + rest) })
            {
                Assert.True(Kb.GapOf(name, line) == KnowledgeGap.Histamine, line);
            }
        }
    }

    /// <summary>The fish allergen of the line is certain, so its histamine is too.</summary>
    [Theory]
    [InlineData(", in Fischsauce")]
    [InlineData(", auf Thunfisch")]
    [InlineData(" (und Fischsauce)")]
    [InlineData(", in Scheiben und Fischsauce")]
    [InlineData(", in Fischsauce geschmort")]
    public void FishBehindThePhrase_CountsForTheLine(string rest)
    {
        foreach (var (name, cut) in Cuts)
        {
            Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(name, cut + rest)?.Histamine.Class);
        }
    }

    [Theory]
    [InlineData("hüftsteak", "Hüftsteak, ohne Tomaten")]
    [InlineData("hüftsteak", "Hüftsteak (kein Thunfisch)")]
    [InlineData("hüftsteak", "Hüftsteak, in Butter gebraten")]
    [InlineData("hüftsteak", "Hüftsteak, in Salz und Zucker gewendet")]
    [InlineData("hüftsteak", "Hüftsteak, vom Weiderind")]
    [InlineData("hüftsteak und tomate", "Hüftsteak, Tomaten")]
    [InlineData("hüftsteak oder tomate", "Hüftsteak, oder Tomaten")]
    [InlineData("hüftsteak – tomaten", "Hüftsteak – Tomaten")]
    [InlineData("rindersteak", "Rindersteak, in Tomatensauce")]
    public void RatedOrRuledOutFood_LeavesNothingOpen(string canonical, string raw) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, raw));

    [Theory]
    [InlineData("Hüftsteak, vom Bauern oder Metzger Schwein")]
    [InlineData("Hüftsteak, vom Rücken oder Hals vom Schwein")]
    [InlineData("Hüftsteak, vom Rücken oder Hals vom Lamm")]
    public void AnimalBehindTwoShopsOrParts_LeavesTheCutOpen(string raw) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf("hüftsteak", raw));

    /// <summary>The cut is a food of its own, and must not hide a stricter one that shares its name.</summary>
    [Theory]
    [InlineData(" parmesan")]
    [InlineData("-parmesan")]
    [InlineData(" – parmesan")]
    [InlineData(" auf parmesan")]
    [InlineData(" an miso")]
    [InlineData(" zu miso")]
    [InlineData("-miso")]
    public void StricterFoodInTheNameOfACut_IsRated(string rest)
    {
        foreach (var cut in new[] { "schweinelende", "schweinekotelett", "lammrücken", "rinderschulter", "kalbskotelett" })
        {
            var name = cut + rest;
            Assert.True(Kb.LookupProfile(name, name)?.Histamine.Class == ToleranceClass.Avoid, name);
        }
    }

    private static string InSmallLetters(string text) => string.Create(text.Length, text, (to, from) => from.AsSpan().ToLowerInvariant(to));
}
