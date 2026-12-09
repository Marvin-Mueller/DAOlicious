namespace DAOlicious.Data.Tests;

/// <summary>
/// "Cook with what I have" for lines cooked with a substitute: the substitute at home counts,
/// the original does not (docs/features/pantry.md point 6).
/// </summary>
public sealed class PantrySubstituteTests
{
    private static readonly LineSwap[] Cream = [new("sahne", "Laktosefreie Sahne")];

    [Fact]
    public void Of_CountsTheSubstituteAtHome_AndNamesIt()
    {
        var match = PantryCoverage.Of(["lachs", "sahne"], ["Lachs", "Laktosefreie Sahne"], [], Cream);

        Assert.Equal(["lachs", "Laktosefreie Sahne"], match.Covered);
        Assert.True(match.Complete);
    }

    [Fact]
    public void Of_DoesNotCountTheOriginal_WhenTheLineNeedsASubstitute()
    {
        var match = PantryCoverage.Of(["lachs", "sahne"], ["Lachs", "Sahne"], [], Cream);

        Assert.Equal(["lachs"], match.Covered);
        Assert.Equal(["Laktosefreie Sahne"], match.Missing);
    }

    [Fact]
    public void Of_WithoutSwaps_KeepsTheOriginalRule()
    {
        var match = PantryCoverage.Of(["sahne"], ["Sahne"], []);

        Assert.Equal(["sahne"], match.Covered);
    }

    [Fact]
    public void Of_TypedWords_StillNameTheFoodOfTheLine()
    {
        var match = PantryCoverage.Of(["sahne", "lachs"], [], ["Sahne"], Cream);

        Assert.Equal(["sahne"], match.Covered);
        Assert.Equal(["lachs"], match.Missing);
    }

    [Fact]
    public void Of_MatchesTheSwapLine_CaseIgnored()
    {
        var match = PantryCoverage.Of(["Sahne"], ["laktosefreie sahne"], [], Cream);

        Assert.Equal(["Laktosefreie Sahne"], match.Covered);
    }

    [Theory]
    [InlineData("Laktosefreie Sahne", true)]
    [InlineData("Sahne laktosefrei", true)]
    [InlineData("Bio Sahne, laktosefrei", true)]
    [InlineData("Sahne", false)]
    [InlineData("Laktosefreier Rahm", false)]
    [InlineData("Laktosefreie Milch", false)]
    [InlineData("", false)]
    public void CoversSubstitute_NeedsEveryWordOfTheSubstitute(string pantryName, bool expected) =>
        Assert.Equal(expected, PantryCoverage.CoversSubstitute(pantryName, "Laktosefreie Sahne"));

    [Fact]
    public void CoversSubstitute_ShortWordsMustBeEqual()
    {
        Assert.False(PantryCoverage.CoversSubstitute("Reis", "Reismehl"));
        Assert.True(PantryCoverage.CoversSubstitute("Reismehl", "Reismehl"));
    }
}
