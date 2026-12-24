using DAOlicious.Domain;
using Xunit;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// "Reis, gekocht, mit Tomaten": the name ends at the first comma or bracket, but the food behind the "mit" is in the
/// line and rated like in "Reis mit Tomaten".
/// </summary>
public sealed class CompanyBehindCommaTests
{
    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("Reis, mit Tomaten")]
    [InlineData("Reis, gekocht, mit Tomaten")]
    [InlineData("reis, gekocht, mit tomaten")]
    [InlineData("Reis, gekocht, abgekühlt, mit Tomaten, gehackt")]
    [InlineData("200 g Reis, gekocht, mit 100 g Tomaten")]
    [InlineData("Reis, gekocht, mit etwas Tomaten vermischt")]
    [InlineData("Reis, gekocht, mit Butter und Tomaten")]
    [InlineData("Reis, gekocht, mit Butter, mit Tomaten")]
    [InlineData("Reis (mit Tomaten)")]
    [InlineData("Reis (gekocht, mit Tomaten)")]
    public void FoodBehindACommaOrBracket_WarnsLikeInTheName(string line)
    {
        Assert.Equal(ToleranceClass.Avoid, Knowledge.LookupProfile("reis mit tomaten", "Reis mit Tomaten")?.Histamine.Class);
        Assert.Equal(ToleranceClass.Avoid, Knowledge.LookupProfile("reis", line)?.Histamine.Class);
    }

    [Theory]
    [InlineData("reis oder kartoffeln", "Reis oder Kartoffeln, gekocht, mit Tomaten")]
    [InlineData("reis und kartoffeln", "Reis und Kartoffeln, gekocht, mit Tomaten")]
    public void FoodBehindSeveral_IsInTheLineWhicheverIsTaken(string name, string line) =>
        Assert.Equal(ToleranceClass.Avoid, Knowledge.LookupProfile(name, line)?.Histamine.Class);

    [Theory]
    [InlineData("kartoffel", "Kartoffeln, gekocht, mit Butter")]
    [InlineData("kartoffel", "Kartoffeln, gewaschen, mit Schale")]
    [InlineData("kartoffel", "Kartoffeln, gekocht, mit der Gabel zerdrückt")]
    [InlineData("kartoffel", "Kartoffeln, mitgekocht")]
    [InlineData("sahne", "Sahne (mit 30 % Fett)")]
    [InlineData("sahne", "Sahne, mit mind. 30 % Fettgehalt")]
    [InlineData("sahne", "Sahne (mit hohem Fettanteil)")]
    [InlineData("butter", "Butter (mit 82% Milchfett)")]
    public void WhatNamesNoLoad_LeavesTheLineAsItIs(string name, string line)
    {
        Assert.Equal(ToleranceClass.WellTolerated, Knowledge.LookupProfile(name, line)?.Histamine.Class);
        Assert.Equal(Knowledge.GapOf(name, name), Knowledge.GapOf(name, line));
    }

    [Fact]
    public void FoodThatIsNotRated_LeavesTheHistamineOpen() =>
        Assert.True(Knowledge.GapOf("reis", "Reis, gekocht, mit veganem Käse").HasFlag(KnowledgeGap.Histamine));

    [Fact]
    public void SwapForTheFoodInFront_KeepsTheHistamineBehindIt()
    {
        var swaps = Knowledge.LookupSubstitutions("crème fraîche", "Crème fraîche, verrührt, mit Tomaten", CookingContext.Cold);

        Assert.NotEmpty(swaps);
        Assert.DoesNotContain(swaps, s => s.Fixes is { Histamine: true });
    }
}
