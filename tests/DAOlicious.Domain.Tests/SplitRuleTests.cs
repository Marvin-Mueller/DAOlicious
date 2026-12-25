namespace DAOlicious.Domain.Tests;

/// <summary>
/// "One pot, two portions" (ADR 0076, docs/features/split-portion.md): the split is offered only for
/// a line with a split point that concerns part of the table, never for a load-bearing line and
/// never across an allergy.
/// </summary>
public class SplitRuleTests
{
    private static readonly IntoleranceSettings LactoseOnly = new(false, true, true);
    private static readonly IntoleranceSettings MilkAllergy = new(false, false, true, Avoid: FoodTraits.Milk);
    private static readonly IntoleranceSettings Vegan = new(false, false, true, Diet: Diet.Vegan);
    private static readonly IntoleranceSettings Relaxed = new(false, false, true);
    private static readonly SplitPoint Pot4 = new(4, SplitKind.Pot);

    private static readonly Substitution CoconutMilk = new("crème fraîche", "Kokosmilch", CookingContext.Any, SubstitutionQuality.Acceptable, "")
    {
        Remaining = new IngredientLoad(ToleranceClass.WellTolerated, false, LactoseLoad.None, FoodTraits.None, FoodTraits.None),
    };

    private static FlaggedIngredient CremeFraiche(StructuralRole role = StructuralRole.Supporting, params Substitution[] candidates) =>
        new("Crème fraîche", role, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.High, null, Contains: FoodTraits.Milk, Alternatives: candidates, CanonicalName: "crème fraîche");

    [Fact]
    public void PartOfTheTableAffected_OffersTheSplitWithTheirSubstitute()
    {
        var offer = SplitRule.Offer(CremeFraiche(candidates: CoconutMilk), Pot4, [Relaxed, LactoseOnly]);

        Assert.NotNull(offer);
        Assert.Equal(Pot4, offer.Point);
        Assert.Equal([1], offer.Affected);
        Assert.Equal("Kokosmilch", offer.Portion?.ToDisplay);
    }

    [Fact]
    public void NoSubstituteForTheAffected_PortionGoesWithout()
    {
        var offer = SplitRule.Offer(CremeFraiche(), Pot4, [Relaxed, LactoseOnly]);

        Assert.NotNull(offer);
        Assert.Null(offer.Portion);
    }

    [Fact]
    public void SubstituteOnlyHasToWorkForTheAffected()
    {
        // Lactose-free crème fraîche still contains milk: no good for a vegan at the table, but the
        // vegan is not affected here, and the person who avoids lactose gets it for their portion.
        var lactoseFree = new Substitution("crème fraîche", "Laktosefreie Crème fraîche", CookingContext.Any, SubstitutionQuality.Acceptable, "")
        {
            Remaining = new IngredientLoad(ToleranceClass.WellTolerated, false, LactoseLoad.None, FoodTraits.Milk, FoodTraits.None),
        };

        var offer = SplitRule.Offer(CremeFraiche(candidates: lactoseFree), Pot4, [Relaxed, LactoseOnly, Relaxed]);

        Assert.Equal("Laktosefreie Crème fraîche", offer?.Portion?.ToDisplay);
    }

    [Fact]
    public void EveryoneAffected_NoSplit() =>
        Assert.Null(SplitRule.Offer(CremeFraiche(), Pot4, [LactoseOnly, LactoseOnly]));

    [Fact]
    public void NobodyAffected_NoSplit() =>
        Assert.Null(SplitRule.Offer(CremeFraiche(), Pot4, [Relaxed, Relaxed]));

    [Fact]
    public void SinglePerson_NoSplit() =>
        Assert.Null(SplitRule.Offer(CremeFraiche(), Pot4, [LactoseOnly]));

    [Fact]
    public void AllergyAmongTheAffected_NeverSplits() =>
        Assert.Null(SplitRule.Offer(CremeFraiche(), Pot4, [Relaxed, MilkAllergy]));

    [Theory]
    [InlineData(FoodTraits.Wheat)]
    [InlineData(FoodTraits.Rye)]
    [InlineData(FoodTraits.Buckwheat)]
    [InlineData(FoodTraits.PineNuts)]
    [InlineData(FoodTraits.LatexFruits)]
    [InlineData(FoodTraits.LtpFoods)]
    public void SingleFoodAllergyAmongTheAffected_NeverSplits(FoodTraits trait)
    {
        var line = CremeFraiche() with { Contains = trait };

        Assert.Null(SplitRule.Offer(line, Pot4, [Relaxed, new IntoleranceSettings(false, false, true, Avoid: trait)]));
    }

    [Fact]
    public void AllergyAndIntoleranceTogether_NeverSplits() =>
        Assert.Null(SplitRule.Offer(CremeFraiche(), Pot4, [Relaxed, LactoseOnly, MilkAllergy]));

    [Fact]
    public void Diet_MaySplit()
    {
        // A vegan avoids milk by diet, not by allergy: cross-contact is no reason to cook twice.
        var offer = SplitRule.Offer(CremeFraiche(), Pot4, [Relaxed, Vegan]);

        Assert.Equal([1], offer?.Affected);
    }

    [Fact]
    public void FamilyAllergyCoversItsMember()
    {
        var hazelnuts = new FlaggedIngredient("Haselnüsse", StructuralRole.Garnish, ToleranceClass.WellTolerated, HistamineMechanisms.None,
            false, LactoseLoad.None, null, Contains: FoodTraits.Hazelnut, CanonicalName: "haselnüsse");
        var nutAllergy = Relaxed with { Avoid = FoodTraits.TreeNuts };

        Assert.Null(SplitRule.Offer(hazelnuts, new SplitPoint(5, SplitKind.Serve), [Relaxed, nutAllergy]));
    }

    /// <summary>An LTP allergy covers peanut, but a tomato is no peanut: here only the histamine concerns the person.</summary>
    [Theory]
    [InlineData(FoodTraits.Peanut)]
    [InlineData(FoodTraits.Almond)]
    [InlineData(FoodTraits.TreeNuts)]
    public void LtpFood_IsNoNutForANutAllergy(FoodTraits nut)
    {
        var tomato = new FlaggedIngredient("Tomaten", StructuralRole.Garnish, ToleranceClass.Avoid, HistamineMechanisms.None,
            false, LactoseLoad.None, null, Contains: FoodTraits.Nightshades | FoodTraits.GrassPollenFoods | FoodTraits.LtpFoods, CanonicalName: "tomaten");
        var person = new IntoleranceSettings(true, false, true, Avoid: nut);

        Assert.Equal([1], SplitRule.Offer(tomato, new SplitPoint(5, SplitKind.Serve), [Relaxed, person])?.Affected);
    }

    [Fact]
    public void DefiningLine_NeverSplits() =>
        Assert.Null(SplitRule.Offer(CremeFraiche(StructuralRole.Defining), Pot4, [Relaxed, LactoseOnly]));

    [Fact]
    public void NoSplitPoint_NoSplit() =>
        Assert.Null(SplitRule.Offer(CremeFraiche(), null, [Relaxed, LactoseOnly]));

    [Fact]
    public void SplitNeverChangesTheVerdict()
    {
        FlaggedIngredient[] flags = [CremeFraiche(candidates: CoconutMilk)];
        IntoleranceSettings[] table = [Relaxed, LactoseOnly];

        Assert.NotNull(SplitRule.Offer(flags[0], Pot4, table));
        Assert.Equal(Verdict.Yellow, VerdictRule.Evaluate(flags, table).Verdict);
    }
}
