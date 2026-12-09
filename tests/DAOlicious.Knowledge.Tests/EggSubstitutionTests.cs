using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Egg in a cake batter gets a noticeable swap (flaxseed, aquafaba, apple purée), so a cake
/// turns Yellow instead of Red for an egg allergy. Only in the Baking context and only where
/// the egg does not define the dish: an omelette, a quiche or a sponge keep their Red.
/// </summary>
public class EggSubstitutionTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());
    private static readonly IntoleranceSettings EggAllergy = new IntoleranceSettings(false, false, true) with { Avoid = FoodTraits.Egg };

    [Theory]
    [InlineData("Eier")]
    [InlineData("Ei")]
    public void EggInBaking_GetsThreeSwaps(string ingredient)
    {
        var swaps = Kb.FindAll(ingredient, ingredient, CookingContext.Baking).Where(s => !s.LabelCheck).ToList();

        Assert.Equal(
            ["Gemahlene Leinsamen mit Wasser", "Aquafaba (Kichererbsenwasser)", "Apfelmus (ungesüsst)"],
            swaps.Select(s => s.ToDisplay));
        Assert.All(swaps, s =>
        {
            Assert.Equal(SubstitutionQuality.Noticeable, s.Quality);
            Assert.Equal(FoodTraits.Egg, s.Fixes!.Traits);
            Assert.False(s.Fixes.Histamine);
            Assert.True(s.NotWhenDefining);
            Assert.Null(s.Ratio); // pieces to spoons: the amount per egg is in the note
            Assert.StartsWith("Pro Ei", s.Note, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData(CookingContext.Any)]
    [InlineData(CookingContext.Searing)]
    [InlineData(CookingContext.Sauce)]
    [InlineData(CookingContext.RawTopping)]
    public void EggOutsideBaking_GetsNoSwap(CookingContext context) =>
        Assert.DoesNotContain(Kb.FindAll("Eier", "Eier", context), s => !s.LabelCheck);

    [Theory]
    [InlineData("Eigelb")]
    [InlineData("Eiweiss")]
    [InlineData("Eierteigwaren")]
    [InlineData("Eiernudeln")]
    public void EggParts_AndEggPasta_GetNoBakingSwap(string ingredient) =>
        Assert.DoesNotContain(Kb.FindAll(ingredient, ingredient, CookingContext.Baking),
            s => s.Fixes?.Traits.HasFlag(FoodTraits.Egg) == true && !s.LabelCheck);

    [Fact]
    public void Swaps_CarryTheirOwnLoad()
    {
        var flags = new RecipeScorer(Kb, Kb).CollectFlags([Cake(StructuralRole.Supporting)]);
        var remaining = flags.Single().Alternatives!.ToDictionary(s => s.ToDisplay, s => s.Remaining!);

        Assert.Equal(3, remaining.Count);
        Assert.Equal(FoodTraits.None, remaining["Gemahlene Leinsamen mit Wasser"].Contains & FoodTraits.Egg);
        Assert.True(remaining["Aquafaba (Kichererbsenwasser)"].Contains.HasFlag(FoodTraits.Legumes));
        Assert.True(remaining["Apfelmus (ungesüsst)"].Contains.HasFlag(FoodTraits.Fructose));
        Assert.True(remaining["Apfelmus (ungesüsst)"].Contains.HasFlag(FoodTraits.Sorbitol));
    }

    [Fact]
    public void Cake_IsYellowForEggAllergy()
    {
        var assessment = Score(EggAllergy, Cake(StructuralRole.Supporting));

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Gemahlene Leinsamen mit Wasser", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void EggDefiningTheBake_StaysRed()
    {
        // A quiche or a sponge: the egg carries the dish, flaxseed cannot.
        var assessment = Score(EggAllergy, Cake(StructuralRole.Defining));

        Assert.Equal(Verdict.Red, assessment.Verdict);
        Assert.Null(assessment.Flags.Single().SuggestedSubstitution);
        Assert.Empty(assessment.Flags.Single().Alternatives!);
    }

    [Fact]
    public void Omelette_StaysRed()
    {
        var eggs = new RecipeIngredient("4 Eier", "Eier", null, StructuralRole.Defining, CookingContext.Searing);
        Assert.Equal(Verdict.Red, Score(EggAllergy, eggs).Verdict);
    }

    private static RecipeIngredient Cake(StructuralRole role) =>
        new("3 Eier", "Eier", null, role, CookingContext.Baking);

    private static RecipeAssessment Score(IntoleranceSettings settings, RecipeIngredient ingredient) =>
        new RecipeScorer(Kb, Kb).Score([ingredient], settings);
}
