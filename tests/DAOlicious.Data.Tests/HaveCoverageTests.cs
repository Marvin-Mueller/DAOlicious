namespace DAOlicious.Data.Tests;

/// <summary>"Ich habe noch" (wish 28b, docs/features/leftovers.md): typed words through the pantry's coverage rule.</summary>
public sealed class HaveCoverageTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);

    [Fact]
    public void Of_TypedWords_CoverWholeNamesAndCompoundHeads()
    {
        var match = PantryCoverage.Of(["basmatireis", "zucchini", "ingwer", "salz"], [], ["Reis", "Zucchini"]);

        Assert.Equal(["basmatireis", "zucchini"], match.Covered);
        Assert.Equal(["ingwer"], match.Missing);
    }

    [Fact]
    public void Of_PantryRow_StillDoesNotCoverTheLongerCompound()
    {
        // A pantry row names the exact product: "Reis" at home is not basmati rice.
        Assert.False(PantryCoverage.Of(["basmatireis"], ["Reis"], []).Counts);
        Assert.True(PantryCoverage.Of(["basmatireis"], [], ["Reis"]).Counts);
    }

    [Fact]
    public void Of_PantryAndWords_CountTogether()
    {
        var match = PantryCoverage.Of(["reis", "zwiebel", "lachs"], ["Zwiebeln"], ["Lachs"]);

        Assert.Equal(["reis"], match.Missing);
        Assert.Equal(["zwiebel", "lachs"], match.Covered);
    }

    [Fact]
    public void Of_ShortWords_MatchOnlyWholeWords()
    {
        // "Eis" must not count for "reis" (TasteRule's compound minimum).
        Assert.False(PantryCoverage.Of(["reis"], [], ["Eis"]).Counts);
    }

    [Fact]
    public void Of_PantryItemsOverload_IsUnchanged()
    {
        var pantry = new PantryItem("reis", "Reis", [], "other", Monday);

        Assert.Equal(PantryCoverage.Of(["reis", "dill"], [pantry]).Missing, PantryCoverage.Of(["reis", "dill"], ["Reis"], []).Missing);
    }

    [Theory]
    [InlineData("Hähnchen", "hähnchenschenkel", true)]
    [InlineData("Tomaten", "tomatenmark", true)]
    [InlineData("Reis", "basmatireis", true)]
    [InlineData("Ei", "eiweiss", false)]
    [InlineData("Brust", "hähnchenbrust", true)]
    [InlineData("Lachs", "reis", false)]
    public void CoversWord_WholeHeadOrStartOfACompound(string word, string name, bool expected) =>
        Assert.Equal(expected, PantryCoverage.CoversWord(word, name));

    [Fact]
    public void CoversWord_EmptyWord_IsFalse() => Assert.False(PantryCoverage.CoversWord(" ", "reis"));
}
