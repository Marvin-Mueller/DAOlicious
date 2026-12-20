namespace DAOlicious.Domain.Tests;

/// <summary>
/// A household's own recipe standing in for an ingredient (ADR 0073): the line's own flags go,
/// the homemade recipe's flags come with <c>via</c>, roles and amounts follow the merge rule.
/// </summary>
public class HomemadeMergeTests
{
    private static FlaggedIngredient Flag(
        string canonical, StructuralRole role = StructuralRole.Supporting, decimal? grams = null,
        IReadOnlyDictionary<FoodTraits, DoseClass>? doses = null) =>
        new(canonical, role, ToleranceClass.Avoid, HistamineMechanisms.None, false, LactoseLoad.None, null,
            CanonicalName: canonical, Doses: doses, Grams: grams);

    private static readonly FlaggedIngredient YeastStock = Flag("gemüsebouillon");
    private static readonly FlaggedIngredient Cheese = Flag("parmesan");

    private static HomemadeLink Stock(
        IReadOnlyList<FlaggedIngredient> flags, StructuralRole hostRole = StructuralRole.Supporting, decimal? scale = 1m) =>
        new("Gemüsebouillon", "r-stock", flags, hostRole, scale);

    [Fact]
    public void LinkedLine_DropsItsOwnFlag()
    {
        var merged = HomemadeMerge.Merge([YeastStock, Cheese], [Stock([])]);

        Assert.Equal(["parmesan"], merged.Select(f => f.CanonicalName));
    }

    [Fact]
    public void CleanHomemadeRecipe_TurnsTheRecipeGreen()
    {
        var before = VerdictRule.Evaluate([YeastStock], IntoleranceSettings.Default).Verdict;
        var after = VerdictRule.Evaluate(HomemadeMerge.Merge([YeastStock], [Stock([])]), IntoleranceSettings.Default).Verdict;

        Assert.NotEqual(Verdict.Green, before);
        Assert.Equal(Verdict.Green, after);
    }

    [Fact]
    public void HomemadeFlags_AreCarriedWithVia()
    {
        var merged = HomemadeMerge.Merge([YeastStock], [Stock([Flag("tomate")])]);

        var carried = Assert.Single(merged);
        Assert.Equal("tomate", carried.CanonicalName);
        Assert.Equal("r-stock", carried.Via);
    }

    [Fact]
    public void UnlinkedFlags_KeepNoVia()
    {
        var merged = HomemadeMerge.Merge([Cheese], [Stock([Flag("tomate")])]);

        Assert.Null(merged.Single(f => f.CanonicalName == "parmesan").Via);
    }

    [Theory]
    [InlineData(StructuralRole.Defining, StructuralRole.Defining, StructuralRole.Defining)]
    [InlineData(StructuralRole.Supporting, StructuralRole.Defining, StructuralRole.Supporting)]
    [InlineData(StructuralRole.Defining, StructuralRole.Supporting, StructuralRole.Supporting)]
    [InlineData(StructuralRole.Defining, StructuralRole.Garnish, StructuralRole.Garnish)]
    [InlineData(StructuralRole.Garnish, StructuralRole.Defining, StructuralRole.Garnish)]
    [InlineData(StructuralRole.Garnish, StructuralRole.Supporting, StructuralRole.Garnish)]
    public void CarriedRole_IsDefiningOnlyWhenBothAre_AndNeverAboveTheHostLine(StructuralRole host, StructuralRole inside, StructuralRole expected)
    {
        var merged = HomemadeMerge.Merge([], [Stock([Flag("tomate", inside)], host)]);

        Assert.Equal(expected, merged.Single().Role);
    }

    [Fact]
    public void LinkMatchesCaseAndSpacingInsensitive()
    {
        var merged = HomemadeMerge.Merge([YeastStock], [new HomemadeLink(" GEMÜSEBOUILLON ", "r", [], StructuralRole.Supporting, 1m)]);

        Assert.Empty(merged);
    }

    [Fact]
    public void TwoLinksForOneIngredient_TheFirstWins()
    {
        var merged = HomemadeMerge.Merge([], [Stock([Flag("tomate")]), new HomemadeLink("gemüsebouillon", "r-other", [Flag("sellerie")], StructuralRole.Supporting, 1m)]);

        Assert.Equal(["tomate"], merged.Select(f => f.CanonicalName));
    }

    [Fact]
    public void FlagWithoutCanonicalName_StaysOnTheHost()
    {
        var unnamed = YeastStock with { CanonicalName = null };

        _ = Assert.Single(HomemadeMerge.Merge([unnamed], [Stock([])]));
    }

    [Fact]
    public void Grams_ScaleWithTheLink()
    {
        var merged = HomemadeMerge.Merge([], [Stock([Flag("tomate", grams: 40m)], scale: 0.25m)]);

        Assert.Equal(10m, merged.Single().Grams);
    }

    [Fact]
    public void WithoutScale_GramsAndDosesAreUnknown()
    {
        var doses = new Dictionary<FoodTraits, DoseClass> { [FoodTraits.Fructose] = DoseClass.Small };
        var merged = HomemadeMerge.Merge([], [Stock([Flag("tomate", grams: 40m, doses: doses)], scale: null)]);

        Assert.Null(merged.Single().Grams);
        Assert.Null(merged.Single().Doses);
    }

    [Fact]
    public void SmallDose_StaysSmallOnlyWhenTheHostUsesNoMore()
    {
        var doses = new Dictionary<FoodTraits, DoseClass> { [FoodTraits.Fructose] = DoseClass.Small, [FoodTraits.Sorbitol] = DoseClass.Large };

        var less = HomemadeMerge.Merge([], [Stock([Flag("tomate", doses: doses)], scale: 0.5m)]).Single().Doses!;
        var more = HomemadeMerge.Merge([], [Stock([Flag("tomate", doses: doses)], scale: 2m)]).Single().Doses!;

        Assert.Equal(DoseClass.Small, less[FoodTraits.Fructose]);
        Assert.Equal(DoseClass.Unknown, more[FoodTraits.Fructose]);
        Assert.Equal(DoseClass.Large, more[FoodTraits.Sorbitol]);
    }

    [Theory]
    [InlineData(100, "ml", 4, 1, "l", 4, "0.1")]
    [InlineData(250, "g", 2, 500, "g", 4, "1")]
    [InlineData(1, "kg", 4, 500, "g", 2, "1")]
    [InlineData(2, "dl", 2, 1, "l", 5, "0.5")]
    [InlineData(2, "portion", 4, null, null, 4, "0.5")]
    public void ScaleOf_ConvertsUnits(int amount, string unit, int hostServings, int? yieldAmount, string? yieldUnit, int servings, string expected)
    {
        var scale = HomemadeMerge.ScaleOf(amount, unit, hostServings, yieldAmount, yieldUnit, servings);

        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), scale);
    }

    [Theory]
    [InlineData(100, "ml", 4, 500, "g", 4)]
    [InlineData(1, "EL", 4, 1, "l", 4)]
    [InlineData(100, "ml", 4, null, null, 4)]
    [InlineData(100, "ml", null, 1, "l", 4)]
    [InlineData(100, "ml", 4, 1, "l", null)]
    [InlineData(null, "ml", 4, 1, "l", 4)]
    [InlineData(0, "ml", 4, 1, "l", 4)]
    [InlineData(100, null, 4, 1, "l", 4)]
    public void ScaleOf_IsNullWhenNothingConverts(int? amount, string? unit, int? hostServings, int? yieldAmount, string? yieldUnit, int? servings) =>
        Assert.Null(HomemadeMerge.ScaleOf(amount, unit, hostServings, yieldAmount, yieldUnit, servings));

    [Theory]
    [InlineData(100, "ml", 400, "ml", "500 ml")]
    [InlineData(1, "dl", 400, "ml", "500 ml")]
    [InlineData(1, "kg", 200, "g", "1200 g")]
    [InlineData(1, "Portion", 2, "portion", "3 Portion")]
    public void TotalOf_AddsEveryLineThatConverts(int first, string firstUnit, int second, string secondUnit, string expected)
    {
        var total = HomemadeMerge.TotalOf([(first, firstUnit), (second, secondUnit)]);

        _ = Assert.NotNull(total);
        Assert.Equal(expected, FormattableString.Invariant($"{total.Value.Amount:0.##} {total.Value.Unit}"));
    }

    [Theory]
    [InlineData(100, "ml", 200, "g")]
    [InlineData(100, "ml", 1, "EL")]
    [InlineData(100, "ml", null, "ml")]
    public void TotalOf_IsNullWhenALineDoesNotConvert(int first, string firstUnit, int? second, string secondUnit) =>
        Assert.Null(HomemadeMerge.TotalOf([(first, firstUnit), (second, secondUnit)]));

    [Fact]
    public void Trace_NamesWhereEachFlagCameFrom()
    {
        var traced = HomemadeMerge.Trace([Cheese, YeastStock], [Stock([Flag("tomate"), Flag("sellerie")])]);

        Assert.Equal([(null, 0), (0, 0), (0, 1)], traced.Select(m => (m.Link, m.Index)));
    }
}
