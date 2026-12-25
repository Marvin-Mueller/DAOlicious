namespace DAOlicious.Domain.Tests;

/// <summary>Whether anything set for a person can speak against a food (<see cref="IntoleranceSettings.HasRestrictions"/>).</summary>
public class HasRestrictionsTests
{
    private static readonly IntoleranceSettings Nothing = IntoleranceSettings.Unrestricted;

    public static TheoryData<IntoleranceSettings> Restricted =>
    [
        Nothing with { HistamineActive = true },
        Nothing with { LactoseActive = true },
        Nothing with { Avoid = FoodTraits.Gluten },
        Nothing with { Diet = Diet.Vegetarian, AllowAnimalRennet = true },
        Nothing with { NotTolerated = ["knoblauch"] },
    ];

    [Theory]
    [MemberData(nameof(Restricted))]
    public void AnyChoice_IsARestriction(IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Assert.True(settings.HasRestrictions);
    }

    [Fact]
    public void NothingChosen_AndToleratedFoods_AreNone()
    {
        Assert.False(Nothing.HasRestrictions);
        Assert.False((Nothing with { NotTolerated = [], Tolerated = ["tomate"] }).HasRestrictions);
    }

    [Fact]
    public void Unrestricted_KeepsTheFinerSwitchesOfTheDefault() =>
        Assert.Equal(IntoleranceSettings.Default, Nothing with { HistamineActive = true, LactoseActive = true });
}
