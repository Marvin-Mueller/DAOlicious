using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>The substitute sheet's "fits whom" (docs/features/substitutes.md): same rules as the choice of the substitute.</summary>
public sealed class SubstituteFitTests
{
    private static readonly IntoleranceSettings LactoseOnly = new(false, true, true);
    private static readonly IntoleranceSettings MilkAllergy = new(false, false, true, Avoid: FoodTraits.Milk);

    private static SubstitutionDto Sub(string to, string[]? contains = null, bool legacy = false) =>
        new(to, "Any", "Acceptable", "",
            legacy ? null : new LoadDto("WellTolerated", false, "None", contains ?? [], []));

    private static readonly SubstitutionDto LactoseFree = Sub("Laktosefreie Sahne", ["Milk"]);
    private static readonly SubstitutionDto OatCream = Sub("Hafersahne");

    private static FlaggedIngredientDto Cream(params SubstitutionDto[] candidates) =>
        new("Sahne", "Supporting", "WellTolerated", [], false, "High", candidates[0],
            Contains: ["Milk"], Alternatives: candidates, CanonicalName: "sahne");

    [Fact]
    public void FitsEveryone_NoConcerns()
    {
        var fit = SubstituteFit.For(Cream(OatCream, LactoseFree), OatCream, [LactoseOnly, MilkAllergy]);

        Assert.True(fit.FitsAll);
        Assert.Null(fit.Concerns);
    }

    [Fact]
    public void NotForTheMilkAllergy_NamesThePositionAndTheMilk()
    {
        var fit = SubstituteFit.For(Cream(OatCream, LactoseFree), LactoseFree, [LactoseOnly, MilkAllergy]);

        Assert.Equal([1], fit.NotFor);
        Assert.NotNull(fit.Concerns);
        Assert.Equal(FoodTraits.Milk, fit.Concerns.Traits);
        Assert.False(fit.Concerns.Lactose);
    }

    [Fact]
    public void OwnExperienceAgainstTheSubstitute_NotForThatPerson()
    {
        var dislikesOat = LactoseOnly with { NotTolerated = ["Hafersahne"] };

        var fit = SubstituteFit.For(Cream(OatCream), OatCream, [LactoseOnly, dislikesOat]);

        Assert.Equal([1], fit.NotFor);
        Assert.Null(fit.Concerns);
    }

    [Fact]
    public void LegacyCandidateWithoutLoad_CountsAsFitting()
    {
        var legacy = Sub("Hafersahne", legacy: true);

        Assert.True(SubstituteFit.For(Cream(legacy), legacy, [MilkAllergy]).FitsAll);
        Assert.Null(SubstituteFit.RemainingAsFlag(legacy));
    }

    [Fact]
    public void RemainingAsFlag_CarriesTheStoredLoad()
    {
        var flag = SubstituteFit.RemainingAsFlag(LactoseFree);

        Assert.NotNull(flag);
        Assert.Equal("Laktosefreie Sahne", flag.DisplayName);
        Assert.Equal(["Milk"], flag.Contains);
    }
}
