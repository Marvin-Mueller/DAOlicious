namespace DAOlicious.Domain.Tests;

/// <summary>
/// Own tolerance per ingredient: a person's experience overrides the list for histamine and
/// lactose, never for diets and allergies. Pure comparison with the stored flags.
/// </summary>
public class OwnToleranceTests
{
    private static readonly IntoleranceSettings Strict = IntoleranceSettings.Default;

    private static FlaggedIngredient Flag(
        string canonical,
        ToleranceClass histamine = ToleranceClass.WellTolerated,
        LactoseLoad lactose = LactoseLoad.None,
        StructuralRole role = StructuralRole.Supporting,
        FoodTraits contains = FoodTraits.None,
        IReadOnlyList<Substitution>? alternatives = null) =>
        new(char.ToUpperInvariant(canonical[0]) + canonical[1..], role, histamine, HistamineMechanisms.None, false, lactose,
            alternatives is { Count: > 0 } all ? all[0] : null, contains, Alternatives: alternatives, CanonicalName: canonical);

    [Fact]
    public void Tolerated_LiftsHistamine_EvenWhenDefining()
    {
        IReadOnlyList<FlaggedIngredient> flags = [Flag("tomate", ToleranceClass.Avoid, role: StructuralRole.Defining)];
        Assert.Equal(Verdict.Red, VerdictRule.Evaluate(flags, Strict).Verdict);

        var tolerant = Strict with { Tolerated = ["Tomaten"] };
        var result = VerdictRule.Evaluate(flags, tolerant);

        Assert.Equal(Verdict.Green, result.Verdict);
        Assert.Empty(result.Flags);
    }

    [Fact]
    public void Tolerated_DoesNotSpreadToCompounds()
    {
        // Tolerating tomatoes says nothing about tomato paste (head decides, like dislikes).
        IReadOnlyList<FlaggedIngredient> flags = [Flag("tomatenmark", ToleranceClass.Avoid)];
        var tolerant = Strict with { Tolerated = ["Tomate"] };

        Assert.Equal(Verdict.Yellow, VerdictRule.Evaluate(flags, tolerant).Verdict);
    }

    [Fact]
    public void Tolerated_KeepsDietsAndAllergies()
    {
        IReadOnlyList<FlaggedIngredient> flags = [Flag("parmesan", ToleranceClass.Avoid, LactoseLoad.Low, contains: FoodTraits.Milk)];
        var vegan = Strict with { Diet = Diet.Vegan, Tolerated = ["Parmesan"] };

        Assert.Equal(Verdict.Yellow, VerdictRule.Evaluate(flags, vegan).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate(flags, Strict with { Tolerated = ["Parmesan"] }).Verdict);
    }

    [Fact]
    public void NotTolerated_CountsAlthoughTheListCallsItFine()
    {
        // Uncertain histamine with a relaxed threshold would be green.
        var relaxed = Strict with { AvoidUncertainHistamine = false };
        IReadOnlyList<FlaggedIngredient> flags = [Flag("spinat", ToleranceClass.Uncertain, role: StructuralRole.Defining)];
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate(flags, relaxed).Verdict);

        var result = VerdictRule.Evaluate(flags, relaxed with { NotTolerated = ["Spinat"] });

        Assert.Equal(Verdict.Red, result.Verdict);
        Assert.True(result.HasUnfixableCore);
    }

    [Fact]
    public void NotTolerated_WinsOverTolerated()
    {
        var both = Strict with { Tolerated = ["Tomate"], NotTolerated = ["Tomate"] };

        Assert.False(both.Tolerates("tomate"));
        Assert.True(both.DoesNotTolerate("tomate"));
        Assert.True(VerdictRule.IsProblematic(Flag("tomate"), both));
    }

    [Fact]
    public void Group_OneTolerates_OtherStillCounts()
    {
        IReadOnlyList<FlaggedIngredient> flags = [Flag("tomate", ToleranceClass.Avoid, role: StructuralRole.Defining)];
        var tolerant = Strict with { Tolerated = ["Tomate"] };

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate(flags, [tolerant, Strict]).Verdict);
    }

    [Fact]
    public void NotTolerated_LabelCheckIsNoSubstitute()
    {
        // "Pick a product without the trait" keeps the ingredient: no help for someone who reacts to it.
        var label = new Substitution("joghurt", "Joghurt ohne Gelatine", CookingContext.Any, SubstitutionQuality.Equivalent, "")
        {
            LabelCheck = true,
            Remaining = new IngredientLoad(ToleranceClass.WellTolerated, false, LactoseLoad.None, FoodTraits.None, FoodTraits.None),
        };
        var swap = new Substitution("joghurt", "Kokosjoghurt", CookingContext.Any, SubstitutionQuality.Acceptable, "")
        {
            Remaining = new IngredientLoad(ToleranceClass.WellTolerated, false, LactoseLoad.None, FoodTraits.None, FoodTraits.None),
        };
        var flag = Flag("joghurt", alternatives: [label, swap]);
        var person = Strict with { NotTolerated = ["Joghurt"] };

        Assert.Equal("Kokosjoghurt", VerdictRule.ChooseSubstitution(flag, [person])?.ToDisplay);
        Assert.Equal("Joghurt ohne Gelatine", VerdictRule.ChooseSubstitution(flag, [Strict])?.ToDisplay);
    }

    [Fact]
    public void Concerns_NamePersonalReason_AndDropToleratedAxis()
    {
        var flag = Flag("tomate", ToleranceClass.Avoid);

        var tolerant = VerdictRule.ConcernsFor(flag, [Strict with { Tolerated = ["Tomate"] }]);
        Assert.False(tolerant.Histamine);
        Assert.False(tolerant.Personal);

        var reacts = VerdictRule.ConcernsFor(flag, [Strict with { NotTolerated = ["Tomate"] }]);
        Assert.True(reacts.Personal);
        Assert.True(reacts.Histamine);

        var plain = VerdictRule.ConcernsFor(flag, [Strict]);
        Assert.True(plain.Histamine);
        Assert.False(plain.Personal);
    }

    [Fact]
    public void LegacyFlagWithoutLine_MatchesDisplayName()
    {
        var legacy = Flag("tomate", ToleranceClass.Avoid) with { CanonicalName = null };

        Assert.False(VerdictRule.IsProblematic(legacy, Strict with { Tolerated = ["Tomate"] }));
    }
}
