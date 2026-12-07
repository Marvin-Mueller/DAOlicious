namespace DAOlicious.Domain.Tests;

/// <summary>
/// "Substitute for most people": when no candidate works for the whole table, the one that
/// helps the most people is offered, with who it helps and who it does not.
/// </summary>
public class PartialSubstitutionTests
{
    private static readonly IntoleranceSettings LactoseOnly = new(false, true, true);
    private static readonly IntoleranceSettings MilkAllergy = new(false, false, true, Avoid: FoodTraits.Milk);
    private static readonly IntoleranceSettings SoyAllergy = new(false, false, true, Avoid: FoodTraits.Soy);
    private static readonly IntoleranceSettings Relaxed = new(false, false, true);

    private static Substitution Candidate(string to, LactoseLoad lactose = LactoseLoad.None, FoodTraits contains = FoodTraits.None) =>
        new("sahne", to, CookingContext.Any, SubstitutionQuality.Acceptable, "")
        {
            Remaining = new IngredientLoad(ToleranceClass.WellTolerated, false, lactose, contains, FoodTraits.None),
        };

    private static readonly Substitution LactoseFree = Candidate("Laktosefreie Sahne", contains: FoodTraits.Milk);
    private static readonly Substitution SoyCream = Candidate("Sojasahne", contains: FoodTraits.Soy);

    private static FlaggedIngredient Cream(params Substitution[] candidates) =>
        new("Sahne", StructuralRole.Supporting, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.High, null, Contains: FoodTraits.Milk, Alternatives: candidates, CanonicalName: "sahne");

    [Fact]
    public void NoCandidateForEveryone_OffersTheOneThatHelpsSome()
    {
        var partial = PartialSubstitution.Choose(Cream(LactoseFree), [LactoseOnly, MilkAllergy]);

        Assert.NotNull(partial);
        Assert.Equal("Laktosefreie Sahne", partial.Substitution.ToDisplay);
        Assert.Equal([0], partial.Helped);
        Assert.Equal([1], partial.StillAffected);
    }

    [Fact]
    public void CandidateForEveryone_NoPartialSuggestion()
    {
        Assert.Null(PartialSubstitution.Choose(Cream(LactoseFree, SoyCream), [LactoseOnly, MilkAllergy]));
    }

    [Fact]
    public void SinglePerson_NoPartialSuggestion()
    {
        Assert.Null(PartialSubstitution.Choose(Cream(LactoseFree), [MilkAllergy]));
    }

    [Fact]
    public void HelpsNobody_NoPartialSuggestion()
    {
        Assert.Null(PartialSubstitution.Choose(Cream(LactoseFree), [MilkAllergy, MilkAllergy with { Diet = Diet.Vegan }]));
    }

    [Fact]
    public void CandidateThatHurtsSomeoneFineWithTheOriginal_IsNeverOffered()
    {
        // Soy cream would help both people with lactose and milk problems, but the person with
        // the soy allergy eats the cream itself without trouble.
        var partial = PartialSubstitution.Choose(Cream(SoyCream, LactoseFree), [LactoseOnly, MilkAllergy, SoyAllergy]);

        Assert.NotNull(partial);
        Assert.Equal("Laktosefreie Sahne", partial.Substitution.ToDisplay);
        Assert.Equal([0], partial.Helped);
        Assert.Equal([1], partial.StillAffected);
    }

    [Fact]
    public void MostPeopleWins_TiesGoToTheEarlierCandidate()
    {
        var lactoseFreeLow = Candidate("Halbrahm laktosefrei", LactoseLoad.Low, FoodTraits.Milk);
        IReadOnlyList<IntoleranceSettings> table =
            [LactoseOnly, LactoseOnly with { AvoidLowLactose = true }, MilkAllergy, Relaxed];

        var partial = PartialSubstitution.Choose(Cream(lactoseFreeLow, LactoseFree), table);

        Assert.NotNull(partial);
        Assert.Equal("Laktosefreie Sahne", partial.Substitution.ToDisplay);
        Assert.Equal([0, 1], partial.Helped);
        Assert.Equal([2], partial.StillAffected);

        var tie = PartialSubstitution.Choose(Cream(LactoseFree, Candidate("Laktosefreier Rahm", contains: FoodTraits.Milk)), [LactoseOnly, MilkAllergy]);
        Assert.Equal("Laktosefreie Sahne", tie?.Substitution.ToDisplay);
    }

    [Fact]
    public void SubstituteSomeoneDoesNotTolerate_DoesNotHelpThem()
    {
        var dislikesIt = LactoseOnly with { NotTolerated = ["Laktosefreie Sahne"] };

        var partial = PartialSubstitution.Choose(Cream(LactoseFree), [LactoseOnly, dislikesIt, MilkAllergy]);

        Assert.NotNull(partial);
        Assert.Equal([0], partial.Helped);
        Assert.Equal([1, 2], partial.StillAffected);
    }
}
