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
    public void NotTolerated_ReachesTomatoPaste_WhileToleratedDoesNot()
    {
        // Not tolerating tomatoes covers paste made of nothing else; the lift stays strict.
        IReadOnlyList<FlaggedIngredient> flags = [Flag("tomatenmark", role: StructuralRole.Defining)];
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate(flags, Strict).Verdict);

        var result = VerdictRule.Evaluate(flags, Strict with { NotTolerated = ["Tomaten"] });

        Assert.Equal(Verdict.Red, result.Verdict);
        Assert.False((Strict with { Tolerated = ["Tomaten"] }).Tolerates("tomatenmark"));
    }

    /// <summary>The ingest stores "3 Klementinen" as "klementine": the word as people write it must still reach it.</summary>
    [Theory]
    [InlineData("Klementinen", "klementine")]
    [InlineData("Clementinen", "clementine")]
    [InlineData("Mandarinen", "mandarine")]
    [InlineData("Kiwis", "kiwi")]
    [InlineData("Clementinen", "klementine")]
    [InlineData("Klementinen", "clementine")]
    public void NotTolerated_PluralWord_MeetsTheStoredSingular(string word, string canonical) =>
        Assert.True((Strict with { NotTolerated = [word] }).DoesNotTolerate(canonical));

    [Fact]
    public void Tolerated_InTheOtherSpelling_LiftsOnlyThatFood_AndKeepsItsAmount()
    {
        var person = Strict with
        {
            Tolerated = ["Clementine"],
            ToleratedUpTo = new Dictionary<string, int> { ["Clementine"] = 50 },
        };

        Assert.True(person.Tolerates("klementine", 50));
        Assert.False(person.Tolerates("klementine", 51));
        Assert.False(person.Tolerates("klementinensaft", 10));
        Assert.Equal(50, person.UpToFor("klementine"));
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
        var swap = new Substitution("joghurt", "Sojadessert", CookingContext.Any, SubstitutionQuality.Acceptable, "")
        {
            Remaining = new IngredientLoad(ToleranceClass.WellTolerated, false, LactoseLoad.None, FoodTraits.None, FoodTraits.None),
        };
        var flag = Flag("joghurt", alternatives: [label, swap]);
        var person = Strict with { NotTolerated = ["Joghurt"] };

        Assert.Equal("Sojadessert", VerdictRule.ChooseSubstitution(flag, [person])?.ToDisplay);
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
    public void LegacyFlagWithoutLine_MatchesNothing()
    {
        // Its display name may already be translated; it gets a line name with the next re-rating.
        var legacy = Flag("tomate", ToleranceClass.Avoid) with { CanonicalName = null };

        Assert.True(VerdictRule.IsProblematic(legacy, Strict with { Tolerated = ["Tomate"] }));
    }

    [Theory]
    [InlineData("Käse", "hartkäse")]
    [InlineData("Käse", "fleischkäse")]
    [InlineData("Fisch", "thunfisch")]
    [InlineData("Wein", "rotwein")]
    [InlineData("Milch", "buttermilch")]
    [InlineData("Tomate", "getrocknete tomate")]
    public void Tolerated_LiftsOnlyTheWholeName(string tolerated, string canonical)
    {
        ArgumentNullException.ThrowIfNull(canonical);
        var person = Strict with { Tolerated = [tolerated] };

        Assert.False(person.Tolerates(canonical));
        Assert.True(VerdictRule.IsProblematic(Flag(canonical, ToleranceClass.Avoid), person));
    }

    [Fact]
    public void Tolerated_AcceptsPlural()
    {
        Assert.True((Strict with { Tolerated = ["Tomaten"] }).Tolerates("tomate"));
    }

    [Fact]
    public void NotTolerated_SubstituteOfTheSameKindIsSkipped()
    {
        var lactoseFree = new Substitution("sahne", "Laktosefreie Sahne", CookingContext.Any, SubstitutionQuality.Equivalent, "")
        {
            Remaining = new IngredientLoad(ToleranceClass.WellTolerated, false, LactoseLoad.None, FoodTraits.None, FoodTraits.None),
        };
        var oat = new Substitution("sahne", "Haferrahm", CookingContext.Any, SubstitutionQuality.Acceptable, "")
        {
            Remaining = new IngredientLoad(ToleranceClass.WellTolerated, false, LactoseLoad.None, FoodTraits.None, FoodTraits.None),
        };
        var person = Strict with { NotTolerated = ["Sahne"] };

        Assert.Equal("Haferrahm", VerdictRule.ChooseSubstitution(Flag("sahne", alternatives: [lactoseFree, oat]), [person])?.ToDisplay);
        Assert.Null(VerdictRule.ChooseSubstitution(Flag("sahne", alternatives: [lactoseFree]), [person]));
    }

    [Fact]
    public void LiftedFlag_IsReported_OnlyWhenTheListWouldCountIt()
    {
        var tomato = Flag("tomate", ToleranceClass.Avoid);
        var tolerant = Strict with { Tolerated = ["Tomate"] };

        Assert.True(VerdictRule.IsLiftedByOwnExperience(tomato, [tolerant]));
        Assert.False(VerdictRule.IsLiftedByOwnExperience(tomato, [Strict]));
        Assert.False(VerdictRule.IsLiftedByOwnExperience(tomato, [tolerant, Strict]));
        Assert.False(VerdictRule.IsLiftedByOwnExperience(tomato, [new IntoleranceSettings(false, true, true) { Tolerated = ["Tomate"] }]));
    }

    [Theory]
    [InlineData("Sonnenblumenkerne", true)]
    [InlineData("sunflower seed butter", true)]
    [InlineData("Butter", false)]
    public void IsRefused_GermanNameBroadly_TranslatedNameStrictly(string refused, bool expected)
    {
        var substitute = new Substitution("tahini", "Sonnenblumenkernmus", CookingContext.Any, SubstitutionQuality.Acceptable, "")
        {
            TranslatedNames = ["Sunflower seed butter"],
        };

        Assert.Equal(expected, VerdictRule.IsRefused(substitute, IntoleranceSettings.Default with { NotTolerated = [refused] }));
        Assert.False(VerdictRule.IsRefused(substitute, IntoleranceSettings.Default));
    }
}
