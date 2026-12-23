using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// "X mit Y" is rated by the stricter food, not by the last word. Small fixture with made-up classes, so the
/// tests run without the full list (ADR 0016) and say nothing about it.
/// </summary>
public class CompanyHistamineTests
{
    private const string SighiFixtureJson = """
        [
          { "name": "Tomate", "canonical_name": "tomate", "category": "Other", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Basilikum", "canonical_name": "basilikum", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Reis", "canonical_name": "reis", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Karotte", "canonical_name": "karotte", "category": "Other", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Kürbis", "canonical_name": "kürbis", "category": "Other", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Kürbis mit Reis", "canonical_name": "kürbis mit reis", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiFixtureJson, "[]"));

    private static ToleranceClass? Class(string name, string? raw = null) => Kb.LookupProfile(name, raw ?? name)?.Histamine.Class;

    private static bool IsOpen(string name) => Kb.GapOf(name, name) is KnowledgeGap.Histamine or KnowledgeGap.Unknown;

    [Theory]
    [InlineData("tomaten mit basilikum")]
    [InlineData("basilikum mit tomaten")]
    [InlineData("gehackte tomaten mit basilikum")]
    [InlineData("tomaten getrocknet mit basilikum")]
    [InlineData("tomaten ohne haut mit basilikum")]
    [InlineData("tomaten aus der dose mit basilikum")]
    [InlineData("reis gefüllt mit tomaten")]
    [InlineData("tomaten gefüllt mit reis")]
    [InlineData("gefüllte tomaten mit reis")]
    [InlineData("reis mit tomaten mit basilikum")]
    [InlineData("reis und tomaten mit basilikum")]
    [InlineData("tomaten mit basilikum und reis")]
    [InlineData("tomaten mit basilikum in reis")]
    [InlineData("tomaten mit basilikum oder reis")]
    public void StricterFood_RatesTheLine(string name)
    {
        Assert.Equal(ToleranceClass.Avoid, Class(name));
        Assert.False(IsOpen(name));
    }

    [Fact]
    public void WellToleratedFoods_StayWellTolerated()
    {
        Assert.False(IsOpen("reis mit basilikum"));
        Assert.NotEqual(ToleranceClass.Avoid, Class("reis mit basilikum"));
    }

    /// <summary>A checked neutral food has no histamine entry, but it is no unrated food.</summary>
    [Fact]
    public void NeutralFood_LeavesNoGap() => Assert.False(IsOpen("reis mit wasser"));

    [Fact]
    public void NameTheListHasAsAWhole_IsOneFood() => Assert.Equal(ToleranceClass.WellTolerated, Class("kürbis mit reis"));

    [Theory]
    [InlineData("blubber mit basilikum")]
    [InlineData("basilikum mit blubber")]
    [InlineData("reis mit blubber mit basilikum")]
    [InlineData("blubber in öl mit basilikum")]
    public void UnratedFood_LeavesAGap(string name) => Assert.True(IsOpen(name));

    /// <summary>The warning stands, and so does the gap: the other food could be worse.</summary>
    [Theory]
    [InlineData("blubber mit karotte")]
    [InlineData("karotte mit blubber")]
    public void UnratedFoodNextToAWarning_KeepsBoth(string name)
    {
        Assert.Equal(ToleranceClass.Uncertain, Class(name));
        Assert.True(IsOpen(name));
    }

    /// <summary>A fresh pumpkin makes the carrot next to it no better, so "fresh" must not forgive the line.</summary>
    [Theory]
    [InlineData("kürbis mit karotte", false)]
    [InlineData("kürbis mit basilikum", true)]
    public void Freshness_CountsOnlyWhenEveryFoodOfTheWorstClassHasIt(string name, bool expected) =>
        Assert.Equal(expected, Kb.LookupProfile(name)?.Histamine.FreshnessDependent);

    [Fact]
    public void NoteInFrontOfMit_CountsForItsFood() =>
        Assert.Equal(ToleranceClass.Avoid, Class("tomaten mit basilikum", "400 g Tomaten (geschält) mit Basilikum"));

    /// <summary>Every "mit" is read once, however many a line has.</summary>
    [Fact]
    public void ManyFoods_AreRatedInReasonableTime()
    {
        var name = string.Join(" mit ", Enumerable.Repeat("basilikum", 40).Append("tomaten").Append("reis"));
        var time = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal(ToleranceClass.Avoid, Class(name));
        Assert.True(time.Elapsed < TimeSpan.FromSeconds(20));
    }
}
