namespace DAOlicious.Domain.Tests;

/// <summary>
/// "Small amounts are fine" (ADR 0028): the ingest classes the amount per serving, the runtime
/// lifts only small lines and only for people who ticked the switch.
/// </summary>
public class TraitDoseTests
{
    private static readonly Dictionary<FoodTraits, decimal> Thresholds = new()
    {
        [FoodTraits.Fructose] = 0.15m,
        [FoodTraits.Sorbitol] = 0.2m,
    };

    /// <summary>Honey: 5.2 g excess fructose per 100 g, a tablespoon is 21 g; no sorbitol data.</summary>
    private static readonly DoseContent Honey = new(
        new Dictionary<FoodTraits, decimal> { [FoodTraits.Fructose] = 5.2m },
        new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase) { ["el"] = 21m, ["tl"] = 7m });

    private static readonly IntoleranceSettings FructoseAvoider = new(false, false, true) { Avoid = FoodTraits.Fructose };
    private static readonly IntoleranceSettings SmallFine = FructoseAvoider with { SmallAmountsFine = FoodTraits.Fructose };

    private static IReadOnlyDictionary<FoodTraits, DoseClass>? Classify(
        decimal amount, string unit, int? servings, FoodTraits traits = FoodTraits.Fructose, DoseContent? content = null) =>
        TraitDoseRule.Classify(traits, new Quantity(amount, unit), servings, content ?? Honey, Thresholds);

    private static FlaggedIngredient HoneyFlag(DoseClass dose, StructuralRole role = StructuralRole.Supporting) =>
        new("Honig", role, ToleranceClass.WellTolerated, HistamineMechanisms.None, false, LactoseLoad.None, null,
            Contains: FoodTraits.Fructose | FoodTraits.Honey, CanonicalName: "honig",
            Doses: new Dictionary<FoodTraits, DoseClass> { [FoodTraits.Fructose] = dose });

    [Theory]
    [InlineData(1, "tl", 4, DoseClass.Small)]   // 1.75 g honey per serving: 0.09 g
    [InlineData(1, "EL", 4, DoseClass.Large)]   // 5.25 g: 0.27 g (unit case does not matter)
    [InlineData(2, "g", 1, DoseClass.Small)]    // 0.104 g
    [InlineData(3, "g", 1, DoseClass.Large)]    // 0.156 g
    [InlineData(1, "kg", 4, DoseClass.Large)]
    public void Classify_ComparesGramsPerServingWithTheThreshold(double amount, string unit, int servings, DoseClass expected)
    {
        var classes = Classify((decimal)amount, unit, servings);

        Assert.Equal(expected, Assert.Single(classes!).Value);
    }

    [Theory]
    [InlineData(4, DoseClass.Large)] // 2 x 1.75 g honey per serving: 0.18 g together
    [InlineData(8, DoseClass.Small)] // 2 x 0.875 g: 0.09 g together
    public void ClassifyRecipe_SumsSmallLinesOfOneTrait(int servings, DoseClass expected)
    {
        var teaspoon = new DoseLine(FoodTraits.Fructose | FoodTraits.Honey, new Quantity(1, "tl"), Honey);

        var classes = TraitDoseRule.ClassifyRecipe([teaspoon, teaspoon], servings, Thresholds);

        Assert.All(classes, c => Assert.Equal(expected, c![FoodTraits.Fructose]));
    }

    [Fact]
    public void ClassifyRecipe_KeepsUnknownLines_AndLinesWithoutTheTrait()
    {
        var teaspoon = new DoseLine(FoodTraits.Fructose, new Quantity(1, "tl"), Honey);
        var pinch = new DoseLine(FoodTraits.Fructose, new Quantity(1, "prise"), Honey);
        var egg = new DoseLine(FoodTraits.Egg, new Quantity(2, ""), null);

        var classes = TraitDoseRule.ClassifyRecipe([teaspoon, pinch, egg], 4, Thresholds);

        Assert.Equal(DoseClass.Small, classes[0]![FoodTraits.Fructose]);
        Assert.Equal(DoseClass.Unknown, classes[1]![FoodTraits.Fructose]);
        Assert.Null(classes[2]);
    }

    [Fact]
    public void Classify_EqualToTheCutOff_IsLarge()
    {
        // 3 g at 5 g per 100 g is exactly the 0.15 g cut-off.
        var content = Honey with { GramsPer100G = new Dictionary<FoodTraits, decimal> { [FoodTraits.Fructose] = 5m } };

        Assert.Equal(DoseClass.Large, Classify(3, "g", 1, content: content)![FoodTraits.Fructose]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public void Classify_WithoutServings_IsUnknown(int? servings) =>
        Assert.Equal(DoseClass.Unknown, Classify(1, "tl", servings)![FoodTraits.Fructose]);

    [Fact]
    public void Classify_UnknownUnitOrNoAmountOrNoContent_IsUnknown()
    {
        Assert.Equal(DoseClass.Unknown, Classify(1, "prise", 4)![FoodTraits.Fructose]);
        Assert.Equal(DoseClass.Unknown,
            TraitDoseRule.Classify(FoodTraits.Fructose, null, 4, Honey, Thresholds)![FoodTraits.Fructose]);
        Assert.Equal(DoseClass.Unknown,
            TraitDoseRule.Classify(FoodTraits.Fructose, new Quantity(1, "g"), 4, null, Thresholds)![FoodTraits.Fructose]);
    }

    [Fact]
    public void Classify_TraitWithoutContent_IsUnknown_OtherTraitStillClassed()
    {
        var classes = Classify(1, "g", 4, FoodTraits.Fructose | FoodTraits.Sorbitol);

        Assert.Equal(DoseClass.Small, classes![FoodTraits.Fructose]);
        Assert.Equal(DoseClass.Unknown, classes[FoodTraits.Sorbitol]);
    }

    [Fact]
    public void Classify_NoDosableTrait_IsNull() =>
        Assert.Null(Classify(1, "g", 4, FoodTraits.Honey | FoodTraits.Gluten));

    [Fact]
    public void SmallLine_CountsForTheList_ButNotForSomeoneWhoTakesSmallAmounts()
    {
        var flag = HoneyFlag(DoseClass.Small);

        Assert.True(VerdictRule.IsProblematic(flag, FructoseAvoider));
        Assert.False(VerdictRule.IsProblematic(flag, SmallFine));
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([flag], SmallFine).Verdict);
        Assert.True(VerdictRule.IsLiftedBySmallAmount(flag, [SmallFine]));
    }

    [Theory]
    [InlineData(DoseClass.Large)]
    [InlineData(DoseClass.Unknown)]
    public void LargeOrUnknownLine_AlwaysCounts(DoseClass dose)
    {
        var flag = HoneyFlag(dose, StructuralRole.Defining);

        Assert.True(VerdictRule.IsProblematic(flag, SmallFine));
        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([flag], SmallFine).Verdict);
        Assert.False(VerdictRule.IsLiftedBySmallAmount(flag, [SmallFine]));
    }

    [Fact]
    public void SmallAmount_NeverLiftsOtherTraits()
    {
        var vegan = SmallFine with { Diet = Diet.Vegan };
        var flag = HoneyFlag(DoseClass.Small);

        Assert.True(VerdictRule.IsProblematic(flag, vegan));
        Assert.Equal(FoodTraits.Honey, VerdictRule.ConcernsFor(flag, [vegan]).Traits);
    }

    [Fact]
    public void Group_CountsTheLine_ForThePersonWithoutTheSwitch()
    {
        var flag = HoneyFlag(DoseClass.Small);

        Assert.True(VerdictRule.IsProblematicForAny(flag, [SmallFine, FructoseAvoider]));
        Assert.Equal(FoodTraits.Fructose, VerdictRule.ConcernsFor(flag, [SmallFine, FructoseAvoider]).Traits);
        Assert.Equal(FoodTraits.None, VerdictRule.ConcernsFor(flag, [SmallFine]).Traits);
        Assert.False(VerdictRule.IsLiftedBySmallAmount(flag, [SmallFine, FructoseAvoider]));
    }

    [Fact]
    public void OlderFlag_WithoutDoses_AlwaysCounts()
    {
        var flag = HoneyFlag(DoseClass.Small) with { Doses = null };

        Assert.True(VerdictRule.IsProblematic(flag, SmallFine));
    }

    [Fact]
    public void Scorer_StoresTheClass_FromAmountAndServings()
    {
        var scorer = new RecipeScorer(new HoneyProfiles(), new NoSubstitutions(), new HoneyDoses());
        var line = new RecipeIngredient("1 TL Honig", "honig", new Quantity(1, "tl"), StructuralRole.Supporting);

        Assert.Equal(DoseClass.Small, Assert.Single(scorer.CollectFlags([line], servings: 4)).Doses![FoodTraits.Fructose]);
        Assert.Equal(DoseClass.Unknown, Assert.Single(scorer.CollectFlags([line])).Doses![FoodTraits.Fructose]);
        Assert.Null(Assert.Single(new RecipeScorer(new HoneyProfiles(), new NoSubstitutions()).CollectFlags([line], 4)).Doses);
    }

    private sealed class HoneyProfiles : IIntoleranceProfileLookup
    {
        public IntoleranceProfile? LookupProfile(string canonicalName) =>
            new(new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false), new LactoseProfile(LactoseLoad.None))
            {
                Contains = FoodTraits.Fructose | FoodTraits.Honey,
            };

        public string DisplayName(string canonicalName) => "Honig";
    }

    private sealed class NoSubstitutions : ISubstitutionLookup
    {
        public Substitution? Find(string canonicalName, CookingContext context) => null;
    }

    private sealed class HoneyDoses : ITraitDoseLookup
    {
        public IReadOnlyDictionary<FoodTraits, decimal> Thresholds => TraitDoseTests.Thresholds;

        public DoseContent? Lookup(string canonicalName) => canonicalName == "honig" ? Honey : null;
    }
}
