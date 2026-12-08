using System.Numerics;

namespace DAOlicious.Domain.Tests;

/// <summary>
/// Trait bits (ADR 0007): parallel PRs add traits at the same time, and C# accepts two enum
/// members with the same value silently. A collision would make <c>HasFlag</c> true for the
/// wrong trait, so every named trait must be its own single bit.
/// </summary>
public class FoodTraitsTests
{
    [Fact]
    public void EveryNamedTrait_IsADistinctSingleBit()
    {
        var names = Enum.GetNames<FoodTraits>().Where(n => n != nameof(FoodTraits.None)).ToList();
        var values = names.ConvertAll(n => (long)Enum.Parse<FoodTraits>(n));

        Assert.All(names.Zip(values), p => Assert.True(BitOperations.PopCount((ulong)p.Second) == 1, $"{p.First} is not a single bit"));
        Assert.Equal(values.Count, values.Distinct().Count());
    }
}
