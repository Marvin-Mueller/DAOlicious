namespace DAOlicious.Domain.Tests;

/// <summary>Month masks and the recipe rule for "in season" (ADR 0039).</summary>
public class SeasonMaskTests
{
    private static readonly int Summer = SeasonMask.Of([6, 7, 8, 9]);
    private static readonly int Spring = SeasonMask.Of([4, 5, 6]);
    private static readonly int Winter = SeasonMask.Of([11, 12, 1]);

    [Fact]
    public void Of_SetsOneBitPerMonth_JanuaryIsBitZero()
    {
        Assert.Equal(1, SeasonMask.Of([1]));
        Assert.Equal(1 << 11, SeasonMask.Of([12]));
        Assert.Equal(SeasonMask.AllYear, SeasonMask.Of(Enumerable.Range(1, 12)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void Of_RejectsMonthsOutsideOneToTwelve(int month) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => SeasonMask.Of([month]));

    [Fact]
    public void Has_IsTrueExactlyForTheMaskMonths()
    {
        for (var month = 1; month <= 12; month++)
        {
            Assert.Equal(month is >= 6 and <= 9, SeasonMask.Has(Summer, month));
        }
    }

    [Fact]
    public void Months_ListsTheMonthsJanuaryFirst() => Assert.Equal([1, 11, 12], SeasonMask.Months(Winter));

    [Fact]
    public void ForRecipe_NoSeasonalDefiningLine_IsNeutral()
    {
        Assert.Null(SeasonMask.ForRecipe([]));
        Assert.Null(SeasonMask.ForRecipe([(StructuralRole.Defining, null), (StructuralRole.Garnish, Summer)]));
    }

    [Fact]
    public void ForRecipe_OneDefiningLine_TakesItsMonths() =>
        Assert.Equal(Summer, SeasonMask.ForRecipe([(StructuralRole.Defining, Summer), (StructuralRole.Supporting, null)]));

    [Fact]
    public void ForRecipe_TwoDefiningLines_KeepsOnlyTheMonthsBothAreFresh() =>
        Assert.Equal(SeasonMask.Of([6]), SeasonMask.ForRecipe([(StructuralRole.Defining, Summer), (StructuralRole.Defining, Spring)]));

    [Fact]
    public void ForRecipe_DefiningLinesNeverFreshTogether_IsZero() =>
        Assert.Equal(0, SeasonMask.ForRecipe([(StructuralRole.Defining, Summer), (StructuralRole.Defining, Winter)]));

    [Fact]
    public void ForRecipe_NonDefiningSeasonalLines_NeitherMakeNorBreakIt() =>
        Assert.Equal(Summer, SeasonMask.ForRecipe(
            [(StructuralRole.Defining, Summer), (StructuralRole.Supporting, Winter), (StructuralRole.Garnish, Spring)]));
}
