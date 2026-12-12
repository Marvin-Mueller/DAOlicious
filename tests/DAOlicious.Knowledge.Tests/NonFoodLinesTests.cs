using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Recipe lines that are not eaten (neutral.json, section <c>nonFood</c>): never a knowledge
/// gap and never a flag, so a skewer does not make a recipe "Ungeprüft" (accuracy audit 2026-12-10).
/// </summary>
public class NonFoodLinesTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    private static readonly RecipeScorer Scorer = new(Kb, Kb);

    [Theory]
    [InlineData("holzspiesschen", "8 Holzspiesschen")]
    [InlineData("holzspießchen", "8 Holzspießchen")] // ß read as ss
    [InlineData("holzspieße", "8 Holzspieße")]
    [InlineData("holzspiessli", "4 Holzspiessli")] // Swiss diminutive
    [InlineData("spiesse", "4 Spiesse")]
    [InlineData("bambusspiesse", "Bambusspiesse")]
    [InlineData("zahnstocher", "Zahnstocher, zum Feststecken")]
    [InlineData("backpapier", "Backpapier")]
    [InlineData("bogen backpapier", "1 Bogen Backpapier")] // packaging word before the stem
    [InlineData("pack backpapier", "1 Pack Backpapier")]
    [InlineData("küchengarn", "Küchengarn")]
    [InlineData("küchenschnur", "Küchenschnur")]
    [InlineData("alufolie", "Alufolie")]
    [InlineData("papierförmchen", "12 Papierförmchen")]
    [InlineData("rouladennadeln", "4 Rouladennadeln")]
    public void NonFoodLine_IsNoGap(string canonical, string raw)
    {
        Assert.True(NeutralFoods.Embedded.IsNonFood(canonical));
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, raw));
    }

    [Theory]
    [InlineData("schaschlikspiesse")] // may be bought ready, with meat
    [InlineData("grillspiesse")]
    [InlineData("fleischspiess")]
    [InlineData("spiesspapier")] // stem must end the word
    [InlineData("backpapierchenx")]
    [InlineData("speck")]
    [InlineData("")]
    public void FoodOrUnlistedCompound_IsNotNonFood(string canonical) =>
        Assert.False(NeutralFoods.Embedded.IsNonFood(canonical));

    [Theory]
    [InlineData("garnelen auf holzspiessen", "12 Garnelen auf Holzspiessen")]
    [InlineData("rindfleisch am spiess", "500 g Rindfleisch am Spiess")]
    [InlineData("würstchen am spiess", "4 Würstchen am Spiess")]
    [InlineData("lachs im backpapier", "Lachs im Backpapier")]
    [InlineData("hähnchen in alufolie", "Hähnchen in Alufolie")]
    public void FoodBeforeAKitchenAid_StaysAFoodLine(string canonical, string raw)
    {
        // Canonical names as the ingest parser produces them: the food comes first.
        Assert.False(NeutralFoods.Embedded.IsNonFood(canonical));
        Assert.NotEmpty(Scorer.CollectFlags(
            [new RecipeIngredient(raw, canonical, null, StructuralRole.Defining, CookingContext.Any)]));
    }

    [Fact]
    public void PrawnsOnSkewers_StillFlagCrustaceans()
    {
        var flag = Assert.Single(Scorer.CollectFlags(
            [new RecipeIngredient("12 Garnelen auf Holzspiessen", "garnelen auf holzspiessen", null, StructuralRole.Defining, CookingContext.Any)]));
        Assert.True(flag.Contains.HasFlag(FoodTraits.Crustaceans));
    }

    [Theory]
    [InlineData("bogen backpapier")]
    [InlineData("1 rolle küchengarn")]
    [InlineData("etwas alufolie")]
    public void QuantityWordBeforeAKitchenAid_IsStillNonFood(string canonical) =>
        Assert.True(NeutralFoods.Embedded.IsNonFood(canonical));

    [Fact]
    public void Scorer_AddsNoFlag_ForANonFoodLine_EvenWhenItsTextNamesAFood() =>
        Assert.Empty(Scorer.CollectFlags(
        [
            new RecipeIngredient("Zahnstocher zum Feststecken des Specks", "zahnstocher", null, StructuralRole.Garnish, CookingContext.Any),
            new RecipeIngredient("8 Holzspiesschen, in Milch eingelegt", "holzspiesschen", null, StructuralRole.Supporting, CookingContext.Any),
        ]));

    [Fact]
    public void EveryNonFoodStem_GetsNoFlag_EvenWhenAWordPartIsAFood() =>
        // "Rouladennadel" carries the word part "roulade" (beef), but nobody eats the pin.
        Assert.Empty(Scorer.CollectFlags(
        [
            .. NeutralFoods.Embedded.NonFoodStems.Select(stem =>
                new RecipeIngredient(stem, stem, null, StructuralRole.Supporting, CookingContext.Any)),
        ]));

    [Fact]
    public void NonFoodEntry_NeedsAReason() =>
        _ = Assert.Throws<InvalidOperationException>(() => NeutralFoods.LoadFromJson("""{"foods": [], "nonFood": [{"name": "spiess"}]}"""));
}
