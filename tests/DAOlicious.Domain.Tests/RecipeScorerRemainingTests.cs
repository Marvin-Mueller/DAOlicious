namespace DAOlicious.Domain.Tests;

/// <summary>
/// What a substitute leaves behind and how unknown lines are named: the remaining load decides
/// whether the substitute helps a person, so every axis it does not fix must stay.
/// </summary>
public class RecipeScorerRemainingTests
{
    private sealed class Profiles(Dictionary<string, IntoleranceProfile> profiles, Dictionary<string, string>? names = null)
        : IIntoleranceProfileLookup
    {
        public IntoleranceProfile? LookupProfile(string canonicalName) => profiles.GetValueOrDefault(canonicalName);

        public string DisplayName(string canonicalName) => names?.GetValueOrDefault(canonicalName) ?? canonicalName;
    }

    private sealed class Substitutions(Dictionary<string, Substitution> substitutions) : ISubstitutionLookup
    {
        public Substitution? Find(string canonicalName, CookingContext context) => substitutions.GetValueOrDefault(canonicalName);
    }

    private static readonly IntoleranceProfile CheeseLike =
        new(new HistamineProfile(ToleranceClass.Avoid, HistamineMechanisms.HighHistamineContent, true), new LactoseProfile(LactoseLoad.High))
        {
            Contains = FoodTraits.Milk | FoodTraits.Gluten,
            MayContain = FoodTraits.Sesame | FoodTraits.Milk,
        };

    private static IngredientLoad? RemainingAfter(SubstitutionFixes fixes)
    {
        var substitution = new Substitution("kaese", "Ersatz", CookingContext.Any, SubstitutionQuality.Acceptable, "") { Fixes = fixes };
        var scorer = new RecipeScorer(new Profiles(new() { ["kaese"] = CheeseLike }), new Substitutions(new() { ["kaese"] = substitution }));
        var flag = Assert.Single(scorer.CollectFlags([new RecipeIngredient("Käse", "kaese", null, StructuralRole.Supporting)]));
        return flag.SuggestedSubstitution?.Remaining;
    }

    [Fact]
    public void FixingHistamine_KeepsTheLactose()
    {
        var rest = RemainingAfter(new SubstitutionFixes(Histamine: true, Lactose: false, FoodTraits.None, null));

        Assert.NotNull(rest);
        Assert.Equal(ToleranceClass.WellTolerated, rest.Histamine);
        Assert.False(rest.FreshnessDependent);
        Assert.Equal(LactoseLoad.High, rest.Lactose);
    }

    [Fact]
    public void FixingLactose_KeepsTheHistamine()
    {
        var rest = RemainingAfter(new SubstitutionFixes(Histamine: false, Lactose: true, FoodTraits.None, null));

        Assert.NotNull(rest);
        Assert.Equal(ToleranceClass.Avoid, rest.Histamine);
        Assert.True(rest.FreshnessDependent);
        Assert.Equal(LactoseLoad.None, rest.Lactose);
    }

    [Fact]
    public void FixingATrait_RemovesOnlyThatTrait()
    {
        var rest = RemainingAfter(new SubstitutionFixes(Histamine: false, Lactose: false, FoodTraits.Milk, null));

        Assert.NotNull(rest);
        Assert.Equal(FoodTraits.Gluten, rest.Contains);
        Assert.Equal(FoodTraits.Sesame, rest.MayContain);
    }

    [Fact]
    public void UnknownLine_WithoutName_KeepsItsRawText()
    {
        var scorer = new RecipeScorer(new Profiles([]), new Substitutions([]));

        var flag = Assert.Single(scorer.CollectFlags([new RecipeIngredient("  1 Prise Sumach ", " ", null, StructuralRole.Garnish)]));

        Assert.Equal("1 Prise Sumach", flag.DisplayName);
        Assert.False(flag.FreshnessDependent);
        Assert.Equal(KnowledgeGap.Unknown, flag.Gap);
    }

    [Fact]
    public void UnknownLine_WithName_ShowsTheKnownName()
    {
        var scorer = new RecipeScorer(new Profiles([], new() { ["sumach"] = "Sumach" }), new Substitutions([]));

        var flag = Assert.Single(scorer.CollectFlags([new RecipeIngredient("1 Prise Sumach", "sumach", null, StructuralRole.Garnish)]));

        Assert.Equal("Sumach", flag.DisplayName);
    }

    /// <summary>A kind another food of the line brings stays, even where the swap names it as fixed.</summary>
    [Fact]
    public void KeptPollen_IsNotRemoved_EvenWhenFixesNamesTheKind()
    {
        var fixes = new SubstitutionFixes(false, false, FoodTraits.Hazelnut | FoodTraits.BirchPollenFoods, "macadamianuss")
        {
            KeptPollen = FoodTraits.BirchPollenFoods,
        };

        Assert.True(fixes.RemovedTraits.HasFlag(FoodTraits.Hazelnut | FoodTraits.MugwortPollenFoods));
        Assert.False(fixes.RemovedTraits.HasFlag(FoodTraits.BirchPollenFoods));
    }

    /// <summary>Fresh poultry makes the oat drink next to it no better; where nothing is forgiven, the mark is only a hint to buy fresh.</summary>
    [Theory]
    [InlineData(ToleranceClass.WellTolerated, true, ToleranceClass.Uncertain, false, false)]
    [InlineData(ToleranceClass.Uncertain, true, ToleranceClass.Uncertain, false, false)]
    [InlineData(ToleranceClass.Uncertain, true, ToleranceClass.Uncertain, true, true)]
    [InlineData(ToleranceClass.Uncertain, true, ToleranceClass.WellTolerated, false, true)]
    [InlineData(ToleranceClass.Uncertain, true, ToleranceClass.Avoid, false, true)]
    [InlineData(ToleranceClass.WellTolerated, true, ToleranceClass.WellTolerated, false, true)]
    public void Combine_ForgivesOnlyWhenFreshHelpsEveryFoodOfTheWorstClass(
        ToleranceClass one, bool oneFresh, ToleranceClass other, bool otherFresh, bool expected)
    {
        var (a, b) = (IngredientLoad.Harmless with { Histamine = one, FreshnessDependent = oneFresh },
            IngredientLoad.Harmless with { Histamine = other, FreshnessDependent = otherFresh });
        Assert.Equal(expected, a.Combine(b).FreshnessDependent);
        Assert.Equal(expected, b.Combine(a).FreshnessDependent);
    }
}
