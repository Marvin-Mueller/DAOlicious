namespace DAOlicious.Data.Tests;

/// <summary>"Cook with what I have": which recipe names the pantry covers.</summary>
public sealed class PantryCoverageTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);

    private static PantryItem[] At(params string[] names) =>
        [.. names.Select(n => new PantryItem(ShoppingList.KeyOf(n), n, [], "other", Monday))];

    [Fact]
    public void Of_SplitsCoveredAndMissing_InRecipeOrder()
    {
        var match = PantryCoverage.Of(["Zwiebel", "Rahm", "Tomate", "Basilikum"], At("Tomaten", "rote Zwiebeln"));

        Assert.Equal(["Zwiebel", "Tomate"], match.Covered);
        Assert.Equal(["Rahm", "Basilikum"], match.Missing);
        Assert.True(match.Counts);
        Assert.True(match.Almost);
        Assert.False(match.Complete);
    }

    [Fact]
    public void Of_LeavesStaplesOut_SoTheyNeverMissing()
    {
        var match = PantryCoverage.Of(["Salz", "pfeffer", "Olivenöl", "Wasser", "Reis"], At("Reis"));

        Assert.Equal(["Reis"], match.Covered);
        Assert.Empty(match.Missing);
        Assert.True(match.Complete);
    }

    [Fact]
    public void Of_CountsEachNameOnce_CaseIgnored()
    {
        var match = PantryCoverage.Of(["Milch", "milch", " Milch "], At("Milch laktosefrei"));

        Assert.Equal(["Milch"], match.Covered);
    }

    [Fact]
    public void Of_WithoutPantryOrNames_IsNoMatch()
    {
        Assert.False(PantryCoverage.Of(["Reis"], []).Counts);
        Assert.False(PantryCoverage.Of(null, At("Reis")).Counts);
        Assert.False(PantryCoverage.Of(["Salz"], At("Salz")).Counts);
    }

    [Fact]
    public void Of_OnlyMissing_DoesNotCount()
    {
        var match = PantryCoverage.Of(["Lachs", "Dill"], At("Reis"));

        Assert.False(match.Counts);
        Assert.False(match.Almost);
        Assert.Equal(["Lachs", "Dill"], match.Missing);
    }

    [Theory]
    [InlineData("Tomaten", "Tomate", true)]
    [InlineData("Milch laktosefrei", "Milch", true)]
    [InlineData("Olivenöl extra vergine", "Olivenöl", true)]
    [InlineData("Basmatireis", "reis", true)]
    [InlineData("Reis", "Basmatireis", false)]
    [InlineData("Reis", "Eis", false)]
    [InlineData("Tomaten", "getrocknete Tomate", false)]
    [InlineData("", "Reis", false)]
    public void Covers_MatchesNamesWordsAndCompoundHeads(string pantryName, string canonical, bool expected) =>
        Assert.Equal(expected, PantryCoverage.Covers(pantryName, canonical));

    [Theory]
    [InlineData("Klementinen", "clementine", true)]
    [InlineData("Brokkoli", "broccoliröschen", true)]
    [InlineData("Rosé", "rosenkohl", false)]
    [InlineData("Brokk", "brokkoli", true)] // a shortened word, too short to be folded
    [InlineData("Klement", "klementine", true)]
    public void CoversWord_MeetsOtherSpellings(string word, string canonical, bool expected) =>
        Assert.Equal(expected, PantryCoverage.CoversWord(word, canonical));

    [Fact]
    public void CoversSubstitute_MeetsOtherSpellings() =>
        Assert.True(PantryCoverage.CoversSubstitute("Yoghurt laktosefrei", "Laktosefreier Joghurt"));
}
