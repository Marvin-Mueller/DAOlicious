using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>Menu dishes (wish 14c) are rated from stored flags like recipes, then narrowed to two answers.</summary>
public sealed class DishRatingTests
{
    /// <summary>Tomato is load-bearing and histamine "Avoid" without a substitute; parmesan is only likely.</summary>
    private const string Flags = """
        [{"display_name": "Tomate", "canonical_name": "tomate", "role": "defining", "histamine_class": "Avoid", "lactose": "None"},
         {"display_name": "Parmesan", "canonical_name": "Parmesan", "role": "supporting", "histamine_class": "Avoid", "lactose": "Low"}]
        """;

    [Fact]
    public void DescribedLoadBearingProblem_IsProbablyNot_WithLikelyPointsMarked()
    {
        var result = DishRating.For(Flags, ["Parmesan"], [IntoleranceSettings.Default]);

        Assert.Equal(DishAnswer.ProbablyNot, result.Answer);
        Assert.Equal([new("tomate", false, true), new("Parmesan", true)], result.Points);
    }

    [Fact]
    public void SameFlagOnlyLikely_IsAsk_AndNoFlagsAtAllIsAskToo()
    {
        Assert.Equal(DishAnswer.Ask, DishRating.For(Flags, ["tomate", "Parmesan"], []).Answer);
        Assert.Equal(DishAnswer.Ask, DishRating.For("[]", [], []).Answer);
    }
}
