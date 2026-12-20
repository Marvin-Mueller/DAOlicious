namespace DAOlicious.Domain.Tests;

/// <summary>
/// A group is rated by whoever in it has the problem: one person's reason (a lift, a concern,
/// a food they do not tolerate) is enough, it never needs everyone at the table.
/// </summary>
public class VerdictRuleAudienceTests
{
    private static readonly IntoleranceSettings HistamineOnly = new(true, false, true);
    private static readonly IntoleranceSettings LactoseOnly = new(false, true, true);
    private static readonly IntoleranceSettings NothingActive = new(false, false, true);

    private static readonly FlaggedIngredient Tomate =
        new("Tomate", StructuralRole.Defining, ToleranceClass.Avoid, HistamineMechanisms.None, false,
            LactoseLoad.None, null, CanonicalName: "tomate");

    private static readonly FlaggedIngredient Sahne =
        new("Sahne", StructuralRole.Supporting, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.High, null, CanonicalName: "sahne");

    private static FlaggedIngredient Traits(
        FoodTraits contains, FoodTraits mayContain = FoodTraits.None, IReadOnlyDictionary<FoodTraits, DoseClass>? doses = null) =>
        new("Honig", StructuralRole.Supporting, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.None, null, contains, mayContain, CanonicalName: "honig", Doses: doses);

    private static Substitution Sub(string to, bool labelCheck = false) =>
        new("sahne", to, CookingContext.Any, SubstitutionQuality.Acceptable, "") { LabelCheck = labelCheck };

    [Fact]
    public void SmallAmountLift_CountsWhenOnlyOnePersonNeedsIt()
    {
        var flag = Traits(FoodTraits.Fructose, doses: new Dictionary<FoodTraits, DoseClass> { [FoodTraits.Fructose] = DoseClass.Small });
        var lifted = NothingActive with { Avoid = FoodTraits.Fructose, SmallAmountsFine = FoodTraits.Fructose };

        Assert.True(VerdictRule.IsLiftedBySmallAmount(flag, [lifted, LactoseOnly]));
        Assert.False(VerdictRule.IsLiftedBySmallAmount(flag, [LactoseOnly]));
    }

    [Fact]
    public void OwnExperienceLift_CountsWhenOnlyOnePersonTolerates()
    {
        var tolerant = HistamineOnly with { Tolerated = ["tomate"] };

        Assert.True(VerdictRule.IsLiftedByOwnExperience(Tomate, [tolerant, LactoseOnly]));
        Assert.False(VerdictRule.IsLiftedByOwnExperience(Tomate, [LactoseOnly]));
    }

    [Fact]
    public void LoadFor_DropsOnlyTheLiftedTrait()
    {
        var flag = Traits(FoodTraits.Fructose | FoodTraits.Gluten,
            doses: new Dictionary<FoodTraits, DoseClass> { [FoodTraits.Fructose] = DoseClass.Small });
        var person = NothingActive with { SmallAmountsFine = FoodTraits.Fructose };

        Assert.Equal(FoodTraits.Gluten, VerdictRule.LoadFor(flag, person).Contains);
    }

    [Fact]
    public void Substitution_ThatOnePersonDoesNotTolerate_IsSkipped()
    {
        var flag = Sahne with { Alternatives = [Sub("Hafersahne"), Sub("Kokosmilch")] };
        var noOats = LactoseOnly with { NotTolerated = ["Hafersahne"] };

        Assert.Equal("Kokosmilch", VerdictRule.ChooseSubstitution(flag, [noOats, LactoseOnly])?.ToDisplay);
    }

    [Fact]
    public void LabelCheck_IsNoHelp_WhenOnePersonDoesNotTolerateTheFoodItself()
    {
        var flag = Sahne with { Alternatives = [Sub("Sahne", labelCheck: true), Sub("Kokosmilch")] };
        var noCream = LactoseOnly with { NotTolerated = ["sahne"] };

        Assert.Equal("Kokosmilch", VerdictRule.ChooseSubstitution(flag, [noCream, LactoseOnly])?.ToDisplay);
        Assert.Equal("Sahne", VerdictRule.ChooseSubstitution(flag, [LactoseOnly])?.ToDisplay);
    }

    [Fact]
    public void LoadConcerns_ComeFromWhoeverHasTheAxis()
    {
        var histamine = VerdictRule.ConcernsFor(Tomate.Load, [HistamineOnly, LactoseOnly]);
        Assert.True(histamine.Histamine);
        Assert.False(histamine.Lactose);

        var lactose = VerdictRule.ConcernsFor(Sahne.Load, [HistamineOnly, LactoseOnly]);
        Assert.True(lactose.Lactose);
        Assert.False(lactose.Histamine);
    }

    [Fact]
    public void FlagConcerns_ComeFromWhoeverHasTheAxis()
    {
        var histamine = VerdictRule.ConcernsFor(Tomate, [HistamineOnly, LactoseOnly]);
        Assert.True(histamine.Histamine);
        Assert.False(histamine.Lactose);
        Assert.False(histamine.Personal);

        var lactose = VerdictRule.ConcernsFor(Sahne, [HistamineOnly, LactoseOnly]);
        Assert.True(lactose.Lactose);
        Assert.False(lactose.Histamine);

        var personal = VerdictRule.ConcernsFor(Sahne, [HistamineOnly with { NotTolerated = ["sahne"] }, NothingActive]);
        Assert.True(personal.Personal);
    }

    [Fact]
    public void FlagConcerns_ToleratedLactose_RaisesNoLactoseConcern()
    {
        var tolerant = LactoseOnly with { Tolerated = ["sahne"] };

        Assert.False(VerdictRule.ConcernsFor(Sahne, [tolerant]).Lactose);
    }

    [Fact]
    public void FlagConcerns_SplitCertainFromLabelDependentTraits()
    {
        var flag = Traits(FoodTraits.Gluten, FoodTraits.TreeNuts | FoodTraits.Gluten);
        var person = NothingActive with { Avoid = FoodTraits.Gluten | FoodTraits.TreeNuts };

        var concerns = VerdictRule.ConcernsFor(flag, [person]);

        Assert.Equal(FoodTraits.Gluten, concerns.Traits);
        Assert.Equal(FoodTraits.TreeNuts, concerns.UncertainTraits);
    }

    [Fact]
    public void FlagConcerns_ToleratedLine_KeepsNoDoseSensitiveTrait()
    {
        var flag = Traits(FoodTraits.Gluten, FoodTraits.Fructose);
        var person = NothingActive with
        {
            Avoid = FoodTraits.Gluten | FoodTraits.Fructose | FoodTraits.Sesame,
            Tolerated = ["honig"],
        };

        var concerns = VerdictRule.ConcernsFor(flag, [person]);

        Assert.Equal(FoodTraits.Gluten, concerns.Traits);
        Assert.Equal(FoodTraits.None, concerns.UncertainTraits);
    }

    [Fact]
    public void NameOf_LegacyFlagWithoutCanonicalName_IsEmpty() =>
        Assert.Equal("", VerdictRule.NameOf(Tomate with { CanonicalName = null }));

    [Fact]
    public void LeftOut_CountsOneFoodOnce_EvenUnderTwoShownNames()
    {
        var garlic = Traits(FoodTraits.Fructose) with { DisplayName = "Knoblauch", CanonicalName = "knoblauch" };
        var clove = garlic with { DisplayName = "Knoblauchzehe" };

        _ = Assert.Single(VerdictRule.LeftOutSupporting([garlic, clove]));
    }
}
