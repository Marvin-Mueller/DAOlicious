namespace DAOlicious.Domain.Tests;

/// <summary>Whether anything set for a person can speak against a food (<see cref="IntoleranceSettings.HasRestrictions"/>).</summary>
public class HasRestrictionsTests
{
    private static readonly IntoleranceSettings Nothing = IntoleranceSettings.Unrestricted;

    [Fact]
    public void AnyChoice_IsARestriction() =>
        Assert.All<IntoleranceSettings>(
            [
                Nothing with { HistamineActive = true },
                Nothing with { LactoseActive = true },
                Nothing with { Avoid = FoodTraits.Gluten },
                Nothing with { Diet = Diet.Vegetarian, AllowAnimalRennet = true },
                Nothing with { NotTolerated = ["knoblauch"] },
            ],
            settings => Assert.True(settings.HasRestrictions()));

    [Fact]
    public void NothingChosen_AndToleratedFoods_AreNone()
    {
        Assert.False(Nothing.HasRestrictions());
        Assert.False((Nothing with { NotTolerated = [], Tolerated = ["tomate"] }).HasRestrictions());
    }

    [Fact]
    public void Unrestricted_KeepsTheFinerSwitchesOfTheDefault() =>
        Assert.Equal(IntoleranceSettings.Default, Nothing with { HistamineActive = true, LactoseActive = true });
}
