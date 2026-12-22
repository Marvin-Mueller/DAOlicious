namespace DAOlicious.Domain.Tests;

/// <summary>The foods of a logged meal: every line once, loads from the stored flags (ADR 0025).</summary>
public sealed class DiaryFoodsTests
{
    private static FlaggedIngredient Flag(string name, ToleranceClass cls = ToleranceClass.WellTolerated,
        HistamineMechanisms m = HistamineMechanisms.None, bool fresh = false, LactoseLoad lactose = LactoseLoad.None) =>
        new(name, StructuralRole.Supporting, cls, m, fresh, lactose, null, CanonicalName: name);

    [Fact]
    public void Snapshot_KeepsEveryLineOnce_InRecipeOrder_WithTheLoadsOfItsFlags()
    {
        var foods = DiaryFoods.Snapshot(
            ["Tomate", "Knoblauch", "tomate", "Sahne", ""],
            [Flag("Tomate", ToleranceClass.Avoid, HistamineMechanisms.HistamineLiberator), Flag("Sahne", lactose: LactoseLoad.High), Flag("Rotwein", ToleranceClass.Avoid, HistamineMechanisms.HighHistamineContent | HistamineMechanisms.DaoInhibitor)]);

        Assert.Equal(
            [
                new DiaryFood("Tomate", FoodLoads.Liberator),
                new DiaryFood("Knoblauch"),
                new DiaryFood("Sahne", FoodLoads.Lactose),
                new DiaryFood("Rotwein", FoodLoads.Histamine | FoodLoads.DaoBlocker),
            ],
            foods);
    }

    [Fact]
    public void Snapshot_KeepsTheDoseClasses_SmallOnlyWhenEveryFlagSaysSmall()
    {
        var small = new Dictionary<FoodTraits, DoseClass> { [FoodTraits.Fructose] = DoseClass.Small };
        var foods = DiaryFoods.Snapshot(
            ["Honig", "Apfel", "Birne", "Reis"],
            [
                Flag("Honig") with { Contains = FoodTraits.Fructose, Doses = small },
                Flag("Apfel") with { Contains = FoodTraits.Fructose | FoodTraits.Sorbitol, Doses = small },
                Flag("Birne") with { Contains = FoodTraits.Fructose, Doses = small },
                Flag("Birne") with { Contains = FoodTraits.Fructose, Doses = new Dictionary<FoodTraits, DoseClass> { [FoodTraits.Fructose] = DoseClass.Large } },
            ]);

        Assert.Equal(DoseClass.Small, foods[0].Doses![FoodTraits.Fructose]);
        Assert.Equal(DoseClass.Unknown, foods[1].Doses![FoodTraits.Sorbitol]);
        Assert.Equal(DoseClass.Large, foods[2].Doses![FoodTraits.Fructose]);
        Assert.Null(foods[3].Doses);
    }

    [Theory]
    [InlineData(ToleranceClass.Avoid, HistamineMechanisms.None, false, LactoseLoad.None, FoodLoads.Histamine)]
    [InlineData(ToleranceClass.Avoid, HistamineMechanisms.GutPermeability, false, LactoseLoad.None, FoodLoads.Histamine)]
    [InlineData(ToleranceClass.Uncertain, HistamineMechanisms.None, false, LactoseLoad.None, FoodLoads.None)]
    [InlineData(ToleranceClass.Avoid, HistamineMechanisms.None, true, LactoseLoad.None, FoodLoads.Freshness)]
    [InlineData(ToleranceClass.Uncertain, HistamineMechanisms.OtherBiogenicAmines, false, LactoseLoad.Low, FoodLoads.Amines)]
    [InlineData(ToleranceClass.WellTolerated, HistamineMechanisms.None, false, LactoseLoad.High, FoodLoads.Lactose)]
    public void LoadsOf_MapsTheFlag(ToleranceClass cls, HistamineMechanisms m, bool fresh, LactoseLoad lactose, FoodLoads expected) =>
        Assert.Equal(expected, DiaryFoods.LoadsOf(Flag("x", cls, m, fresh, lactose)));

    [Fact]
    public void Entry_IsValid_OnlyWhenComplete()
    {
        var at = new DateTimeOffset(2026, 12, 7, 19, 0, 0, TimeSpan.FromHours(1));
        Assert.True(new DiaryEntry("1", "kim", at, DiaryKind.Meal, Title: "Käsebrot").IsValid);
        Assert.False(new DiaryEntry("1", "kim", at, DiaryKind.Meal).IsValid);
        Assert.True(new DiaryEntry("1", "kim", at, DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 2).IsValid);
        Assert.False(new DiaryEntry("1", "kim", at, DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 4).IsValid);
        Assert.False(new DiaryEntry("1", "kim", at, DiaryKind.Complaint, Strength: 2).IsValid);
        Assert.False(new DiaryEntry("1", "", at, DiaryKind.Meal, Title: "Käsebrot").IsValid);
    }

    [Fact]
    public void Clean_FoldsLines_AndCuts()
    {
        Assert.Equal("a b", DiaryEntry.Clean(" a\r\n b "));
        Assert.Null(DiaryEntry.Clean("  "));
        Assert.Equal(DiaryEntry.MaxTextLength, DiaryEntry.Clean(new string('x', 400))!.Length);
    }

    [Theory]
    [InlineData(DoseClass.Small, DoseClass.Small, DoseClass.Small)]
    [InlineData(DoseClass.Small, DoseClass.Unknown, DoseClass.Unknown)]
    [InlineData(DoseClass.Unknown, DoseClass.Large, DoseClass.Large)]
    public void Snapshot_JoinsTheDosesOfTwoLinesOfOneFood(DoseClass first, DoseClass second, DoseClass expected)
    {
        var food = Assert.Single(DiaryFoods.Snapshot(["Honig"], [WithDose(first), WithDose(second)]));

        Assert.Equal(expected, food.Doses![FoodTraits.Fructose]);

        static FlaggedIngredient WithDose(DoseClass dose)
        {
            return Flag("Honig") with { Contains = FoodTraits.Fructose, Doses = new Dictionary<FoodTraits, DoseClass> { [FoodTraits.Fructose] = dose } };
        }
    }

    [Theory]
    [InlineData(DietPhase.Testing, EliminationDiet.LowFodmap, true)]
    [InlineData((DietPhase)99, EliminationDiet.LowFodmap, false)]
    [InlineData(DietPhase.Testing, (EliminationDiet)99, false)]
    public void PhaseEntry_NeedsAKnownPhaseAndDiet(DietPhase phase, EliminationDiet diet, bool valid) =>
        Assert.Equal(valid, new DiaryEntry("1", "kim", DateTimeOffset.UnixEpoch, DiaryKind.Phase, Phase: phase, Diet: diet).IsValid);

    [Theory]
    [InlineData("Milch", 0, true)]
    [InlineData("Milch", -1, false)]
    [InlineData(null, 3, false)]
    [InlineData("", 3, false)]
    [InlineData("  ", 3, false)]
    public void DismissedOffer_NeedsItsNameAndACount(string? title, int count, bool valid) =>
        Assert.Equal(valid, new DiaryEntry("1", "kim", DateTimeOffset.UnixEpoch, DiaryKind.ThresholdDismissed, Title: title, Count: count).IsValid);

    [Fact]
    public void Entry_OfAnUnknownKind_IsNotValid() =>
        Assert.False(new DiaryEntry("1", "kim", DateTimeOffset.UnixEpoch, (DiaryKind)99, Title: "Milch").IsValid);

    [Fact]
    public void Clean_OfNothing_IsNull() => Assert.Null(DiaryEntry.Clean(null));
}
