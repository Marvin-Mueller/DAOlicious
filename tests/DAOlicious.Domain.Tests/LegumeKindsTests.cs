namespace DAOlicious.Domain.Tests;

/// <summary>
/// Single pulses under "legumes": a named pulse is a legume too, generic legumes may be any pulse,
/// and a person who avoids only one is not bothered by the others.
/// </summary>
public class LegumeKindsTests
{
    private static readonly IntoleranceSettings Nothing = new(false, false, true);
    private static readonly IntoleranceSettings NoLegumes = Nothing with { Avoid = FoodTraits.Legumes };
    private static readonly IntoleranceSettings NoPeas = Nothing with { Avoid = FoodTraits.Pea };

    private static FlaggedIngredient Flag(FoodTraits contains, FoodTraits may = FoodTraits.None) =>
        new("x", StructuralRole.Defining, ToleranceClass.WellTolerated, HistamineMechanisms.None, false,
            LactoseLoad.None, null, contains, may, []);

    [Theory]
    [InlineData(FoodTraits.Pea, FoodTraits.None, FoodTraits.Pea | FoodTraits.Legumes, FoodTraits.None)]
    [InlineData(FoodTraits.None, FoodTraits.Fenugreek, FoodTraits.None, FoodTraits.Fenugreek | FoodTraits.Legumes)]
    [InlineData(FoodTraits.Chickpea, FoodTraits.Bean, FoodTraits.Chickpea | FoodTraits.Legumes, FoodTraits.Bean)]
    [InlineData(FoodTraits.Legumes, FoodTraits.None, FoodTraits.Legumes, LegumeKinds.Pulses)]
    [InlineData(FoodTraits.None, FoodTraits.Legumes, FoodTraits.None, FoodTraits.Legumes | LegumeKinds.Pulses)]
    [InlineData(FoodTraits.Soy, FoodTraits.Milk, FoodTraits.Soy, FoodTraits.Milk)]
    public void Normalize_KeepsParentAndKindsConsistent(FoodTraits contains, FoodTraits may, FoodTraits all, FoodTraits maybe) =>
        Assert.Equal((all, maybe), LegumeKinds.Normalize((contains, may)));

    [Theory]
    [InlineData(FoodTraits.Legumes, FoodTraits.None, LegumeKinds.All)]
    [InlineData(FoodTraits.None, FoodTraits.Legumes, FoodTraits.Legumes | LegumeKinds.All)]
    [InlineData(FoodTraits.Legumes | FoodTraits.Lentil, FoodTraits.None, FoodTraits.None)]
    [InlineData(FoodTraits.Soy, FoodTraits.None, FoodTraits.None)]
    public void FromStored_LegumesWithoutAKind_MayBeAny(FoodTraits contains, FoodTraits may, FoodTraits maybe) =>
        Assert.Equal((contains, maybe), LegumeKinds.FromStored(contains, may));

    [Fact]
    public void Settled_LegumesGo_OnlyWithTheirLastKind()
    {
        Assert.Equal(FoodTraits.Celery, LegumeKinds.Settled(FoodTraits.Celery | FoodTraits.Legumes));
        Assert.Equal(FoodTraits.Legumes | FoodTraits.Bean, LegumeKinds.Settled(FoodTraits.Legumes | FoodTraits.Bean));
    }

    [Theory]
    [InlineData(FoodTraits.Legumes | FoodTraits.Pea | FoodTraits.TreeNuts, FoodTraits.Pea | FoodTraits.TreeNuts)]
    [InlineData(FoodTraits.TreeNuts | FoodTraits.Almond | FoodTraits.Legumes, FoodTraits.Almond | FoodTraits.Legumes)]
    public void Narrowest_DropsOnlyTheParentOfANamedKind(FoodTraits traits, FoodTraits expected) =>
        Assert.Equal(expected, TraitFamilies.Narrowest(traits));

    [Fact]
    public void WithKinds_LegumesMeanEveryKind()
    {
        Assert.Equal(FoodTraits.Legumes | LegumeKinds.All, LegumeKinds.WithKinds(FoodTraits.Legumes));
        Assert.Equal(FoodTraits.Pea, LegumeKinds.WithKinds(FoodTraits.Pea));
    }

    [Fact]
    public void NoPeas_LentilsAndSoyAreGreen_PeasAreRed()
    {
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([Flag(FoodTraits.Legumes | FoodTraits.Lentil)], NoPeas).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([Flag(FoodTraits.Soy)], NoPeas).Verdict);
        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([Flag(FoodTraits.Legumes | FoodTraits.Pea)], NoPeas).Verdict);
        Assert.NotEqual(Verdict.Green, VerdictRule.Evaluate([Flag(FoodTraits.Legumes, FoodTraits.Pea)], NoPeas).Verdict);
    }

    [Fact]
    public void NoLegumes_CatchesEveryKind() =>
        Assert.All(
            Enum.GetValues<FoodTraits>().Where(t => t != FoodTraits.None && LegumeKinds.All.HasFlag(t)),
            kind => Assert.Equal(Verdict.Red, VerdictRule.Evaluate([Flag(FoodTraits.Legumes | kind)], NoLegumes).Verdict));

    [Fact]
    public void Traces_OfOnePulse_ConcernOnlyWhoAvoidsIt_AndOfLegumesEveryone()
    {
        Assert.Equal(FoodTraits.Lentil, TraceRule.For(FoodTraits.Lentil, NoLegumes).Avoided);
        Assert.Equal(FoodTraits.None, TraceRule.For(FoodTraits.Lentil, NoPeas).Avoided);
        Assert.Equal(FoodTraits.Legumes, TraceRule.For(FoodTraits.Legumes, NoPeas).Avoided);
    }

    [Fact]
    public void AllergyCard_LegumesLine_TakesOverTheTracesOfASinglePulse()
    {
        var strictPeas = NoPeas with { TracesToo = FoodTraits.Pea };

        var line = AllergyCard.Compose([strictPeas, NoLegumes]).Single(i => i.Key == AllergyCard.TraitKey(FoodTraits.Legumes));

        Assert.True(line.TracesToo);
    }

    [Fact]
    public void AllergyCard_NamesTheSinglePulse_UnlessLegumesCoverIt()
    {
        var one = AllergyCard.Compose([NoPeas]).Select(i => i.Key).ToList();
        var both = AllergyCard.Compose([NoPeas, NoLegumes]).Select(i => i.Key).ToList();

        Assert.Contains(AllergyCard.TraitKey(FoodTraits.Pea), one);
        Assert.DoesNotContain(AllergyCard.TraitKey(FoodTraits.Legumes), one);
        Assert.Contains(AllergyCard.TraitKey(FoodTraits.Legumes), both);
        Assert.DoesNotContain(AllergyCard.TraitKey(FoodTraits.Pea), both);
    }
}
