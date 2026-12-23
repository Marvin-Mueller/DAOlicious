namespace DAOlicious.Domain.Tests;

/// <summary>"Tolerated up to X g" per ingredient (docs/features/personal-thresholds.md).</summary>
public sealed class ToleratedAmountsTests
{
    private static readonly IntoleranceSettings Strict = IntoleranceSettings.Default;

    private static FlaggedIngredient Parmesan(decimal? grams) => new(
        "Parmesan", StructuralRole.Supporting, ToleranceClass.Avoid, HistamineMechanisms.HighHistamineContent, false,
        LactoseLoad.None, null, CanonicalName: "Parmesan", Grams: grams);

    private static IntoleranceSettings UpTo10 => ToleratedAmounts.Add(Strict, "Parmesan", 10);

    [Theory]
    [InlineData(8.0, true)]
    [InlineData(10.0, true)]
    [InlineData(10.5, false)]
    [InlineData(null, false)]
    public void Tolerates_OnlyUpToTheAmount_AndNeverAnUnknownAmount(double? grams, bool tolerated)
    {
        Assert.Equal(tolerated, UpTo10.Tolerates("Parmesan", (decimal?)grams));
        Assert.Equal(!tolerated, VerdictRule.IsProblematic(Parmesan((decimal?)grams), UpTo10));
    }

    [Fact]
    public void AWordWithoutAnAmount_KeepsItsOldMeaning()
    {
        var any = Strict with { Tolerated = ["Parmesan"] };

        Assert.True(any.Tolerates("Parmesan", 500m));
        Assert.True(any.Tolerates("Parmesan"));
        Assert.Null(any.UpToFor("Parmesan"));
        Assert.Equal(10, UpTo10.UpToFor("parmesan"));
    }

    [Fact]
    public void ARecipeWithLittleParmesan_IsGreen_WithMoreItStaysYellowOrRed()
    {
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([Parmesan(5m)], UpTo10).Verdict);
        Assert.NotEqual(Verdict.Green, VerdictRule.Evaluate([Parmesan(25m)], UpTo10).Verdict);
        Assert.True(VerdictRule.IsLiftedByOwnExperience(Parmesan(5m), [UpTo10]));
        Assert.False(VerdictRule.IsLiftedByOwnExperience(Parmesan(25m), [UpTo10]));
    }

    [Fact]
    public void ADoseSensitiveTrait_IsLiftedToo_AnAllergenNever()
    {
        var honey = new FlaggedIngredient("Honig", StructuralRole.Supporting, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.None, null, Contains: FoodTraits.Fructose, CanonicalName: "Honig", Grams: 4m);
        var nuts = honey with { DisplayName = "Mandeln", CanonicalName = "Mandeln", Contains = FoodTraits.Almond };
        var person = Strict with { Avoid = FoodTraits.Fructose | FoodTraits.Almond };

        Assert.False(VerdictRule.IsProblematic(honey, ToleratedAmounts.Add(person, "Honig", 5)));
        Assert.True(VerdictRule.IsProblematic(nuts, ToleratedAmounts.Add(person, "Mandeln", 5)));
        Assert.Equal(FoodTraits.None, VerdictRule.ConcernsFor(honey, [ToleratedAmounts.Add(person, "Honig", 5)]).Traits);
    }

    [Fact]
    public void InAGroup_TheStricterAmountDecides()
    {
        IntoleranceSettings[] both = [UpTo10, ToleratedAmounts.Add(Strict, "Parmesan", 3)];

        Assert.True(VerdictRule.IsProblematicForAny(Parmesan(5m), both));
        Assert.False(VerdictRule.IsProblematicForAny(Parmesan(2m), both));
    }

    [Fact]
    public void Add_Remove_AndKeep_HoldAmountsOnlyForListedWords()
    {
        var both = ToleratedAmounts.Add(UpTo10 with { Tolerated = [.. UpTo10.Tolerated!, "Spinat"] }, "Tomate", 20);

        Assert.Equal(["Parmesan", "Spinat", "Tomate"], both.Tolerated);
        Assert.Equal(20, both.UpTo("tomate"));
        Assert.Null(both.UpTo("Spinat"));

        var removed = ToleratedAmounts.Remove(both, "parmesan");
        Assert.Equal(["Spinat", "Tomate"], removed.Tolerated);
        Assert.Null(removed.UpTo("Parmesan"));

        var kept = ToleratedAmounts.Keep(both with { Tolerated = ["Tomate"] }, new Dictionary<string, int> { ["Tomate"] = 20, ["Gone"] = 5, ["Spinat"] = 0 });
        Assert.Equal(new Dictionary<string, int> { ["Tomate"] = 20 }, kept.ToleratedUpTo);
        Assert.Null(ToleratedAmounts.Remove(UpTo10, "Parmesan").ToleratedUpTo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(ToleratedAmounts.MaxGrams + 1)]
    public void Add_RefusesAmountsOutOfRange(int grams) =>
        Assert.Same(Strict, ToleratedAmounts.Add(Strict, "Parmesan", grams));

    [Fact]
    public void Add_LeavesAWordThePersonDoesNotTolerate()
    {
        var no = Strict with { NotTolerated = ["Parmesan"] };

        Assert.Same(no, ToleratedAmounts.Add(no, "Parmesan", 10));
    }

    [Fact]
    public void NotingItAsNotTolerated_DropsTheAmount()
    {
        var noted = ToleranceSuspects.Note(UpTo10, ["Parmesan"]);

        Assert.Null(noted.Tolerated);
        Assert.Null(noted.ToleratedUpTo);
        Assert.Equal(["Parmesan"], noted.NotTolerated);
    }

    [Fact]
    public void Snapshot_AddsUpTheGramsOfOneFood_AndAnUnknownLineMakesThemUnknown()
    {
        var foods = DiaryFoods.Snapshot(["Parmesan", "Reis", "Tomate"], [Parmesan(5m), Parmesan(7.5m), Parmesan(1m) with { CanonicalName = "Tomate" }, Parmesan(null) with { CanonicalName = "Tomate" }]);

        Assert.Equal([12.5m, null, null], foods.Select(f => f.Grams));
    }

    [Theory]
    [InlineData("Clementine")]
    [InlineData("Klementinen")]
    public void Add_ReplacesTheFoodUnderAnotherSpellingOrPlural(string listed)
    {
        var before = Strict with { Tolerated = [listed, "Reis"] };

        var after = ToleratedAmounts.Add(before, "klementine", 50);

        Assert.Equal(["Reis", "klementine"], after.Tolerated);
        Assert.True(after.Tolerates("klementine", 50));
        Assert.False(after.Tolerates("klementine", 200));
    }

    [Fact]
    public void SmallestAmount_Decides_WhenTwoSpellingsAreListed()
    {
        var person = Strict with { Tolerated = ["Clementine", "Klementine"], ToleratedUpTo = new Dictionary<string, int> { ["Klementine"] = 50 } };

        Assert.True(person.Tolerates("clementine", 50));
        Assert.False(person.Tolerates("clementine", 200));
        Assert.False(person.Tolerates("clementine"));
    }
}
