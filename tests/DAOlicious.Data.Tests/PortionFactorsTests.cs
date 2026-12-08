using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>Portion factors per age band (docs/plans/kids.md): data with its source, recomputable.</summary>
public sealed class PortionFactorsTests
{
    [Fact]
    public void EveryStoredFactor_MatchesItsGuideValues()
    {
        var table = PortionFactors.Default;

        Assert.Equal(4, table.Bands.Count);
        Assert.All(table.Bands.Values, band => Assert.Equal(table.Computed(band), band.Factor));
    }

    [Fact]
    public void Factors_AdultsOne_ChildrenLess_SmallestLeast()
    {
        var table = PortionFactors.Default;

        Assert.Equal(1.0, table.For(AgeGroup.Adult));
        Assert.Equal(0.5, table.For(AgeGroup.Toddler));
        Assert.True(table.For(AgeGroup.Small) <= table.For(AgeGroup.School));
        Assert.True(table.For(AgeGroup.School) <= table.For(AgeGroup.Older));
    }

    [Fact]
    public void Sum_TwoAdultsAToddlerAndAGuest()
    {
        PersonProfile[] people =
        [
            new("a", "A", IntoleranceSettings.Default),
            new("b", "B", IntoleranceSettings.Default),
            new("c", "C", IntoleranceSettings.Default) { AgeGroup = AgeGroup.Toddler },
        ];

        Assert.Equal(3.5, PortionFactors.Default.Sum(people, guests: 1));
        Assert.Equal(3.5 / 4, Portions.Factor(4, PortionFactors.Default.Sum(people, guests: 1)));
    }

    [Theory]
    [InlineData("""{ "adult": { "kcalMale": 2000, "kcalFemale": 2000 }, "bands": { "Adult": { "kcalMale": 1, "kcalFemale": 1, "factor": 1 } } }""")]
    [InlineData("""{ "adult": { "kcalMale": 2000, "kcalFemale": 2000 }, "bands": { "Baby": { "kcalMale": 1, "kcalFemale": 1, "factor": 0.25 } } }""")]
    [InlineData("""{ "adult": { "kcalMale": 2000, "kcalFemale": 2000 }, "bands": { "Toddler": { "kcalMale": 1, "kcalFemale": 1, "factor": 1.5 } } }""")]
    public void LoadFromJson_RejectsBadBands(string json) =>
        Assert.Throws<InvalidOperationException>(() => PortionFactors.LoadFromJson(json));
}
