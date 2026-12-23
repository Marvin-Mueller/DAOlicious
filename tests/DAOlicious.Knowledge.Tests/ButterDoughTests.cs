using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Ready doughs with butter (backlog lactose-butter-doughs): a butter dough carries milk and a
/// low lactose load like butter itself, and has a vegan dough as swap; shortcrust and Swiss
/// "Kuchenteig" are sold with butter or vegetable fat, so they keep milk as "depends on the
/// product" but still carry the low load. Plain puff pastry stays without a lactose load.
/// </summary>
public class ButterDoughTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("butterblätterteig", "1 Butterblätterteig, rechteckig ausgewallt")]
    [InlineData("butter-blätterteig", "1 Rolle Butter-Blätterteig")]
    [InlineData("blätterteig mit butter", "1 Rolle Blätterteig mit Butter")]
    [InlineData("butterkuchenteig", "1 Butterkuchenteig, rund ausgewallt")]
    [InlineData("kuchenteig mit butter", "1 Kuchenteig mit Butter")]
    [InlineData("butter-mürbeteig", "300 g Butter-Mürbeteig")]
    public void ButterDough_ContainsMilkWithLowLactose(string canonical, string raw)
    {
        var load = Kb.LookupProfile(canonical, raw)!;

        Assert.True(load.Contains.HasFlag(FoodTraits.Milk));
        Assert.Equal(LactoseLoad.Low, load.Lactose.Load);
    }

    [Theory]
    [InlineData("mürbeteig", "1 Mürbeteig")]
    [InlineData("kuchenteig", "1 Kuchenteig, rund ausgewallt")]
    public void PlainShortcrust_MayHoldMilkWithLowLactose(string canonical, string raw)
    {
        var load = Kb.LookupProfile(canonical, raw)!;

        Assert.False(load.Contains.HasFlag(FoodTraits.Milk));
        Assert.True(load.MayContain.HasFlag(FoodTraits.Milk));
        Assert.Equal(LactoseLoad.Low, load.Lactose.Load);
    }

    [Fact]
    public void PlainPuffPastry_HasNoLactoseLoad()
    {
        var load = Kb.LookupProfile("blätterteig", "1 Rolle Blätterteig")!;

        Assert.True(load.MayContain.HasFlag(FoodTraits.Milk));
        Assert.NotEqual(LactoseLoad.Low, load.Lactose.Load);
    }

    [Theory]
    [InlineData("Butterblätterteig", "butterblätterteig", "Veganer Blätterteig")]
    [InlineData("Butterkuchenteig", "butterkuchenteig", "Veganer Kuchenteig")]
    [InlineData("Butter-Mürbeteig", "butter-mürbeteig", "Veganer Mürbeteig")]
    [InlineData("Butter-Blätterteig", "butter-blätterteig", "Veganer Blätterteig")]
    [InlineData("Butter Kuchenteig", "butter kuchenteig", "Veganer Kuchenteig")]
    [InlineData("Rolle Blätterteig mit Butter", "blätterteig mit butter", "Veganer Blätterteig")]
    [InlineData("Rolle Blätterteig (mit Butter)", "blätterteig", "Veganer Blätterteig")]
    [InlineData("Rolle Kuchenteig mit Butter", "kuchenteig mit butter", "Veganer Kuchenteig")]
    [InlineData("Rolle Mürbeteig mit Butter", "mürbeteig mit butter", "Veganer Mürbeteig")]
    public void MilkAvoider_GetsTheVeganDough(string ingredient, string canonical, string expected)
    {
        var settings = new IntoleranceSettings(false, false, true) with { Avoid = FoodTraits.Milk };
        var line = new RecipeIngredient("1 " + ingredient, canonical, null, StructuralRole.Supporting, CookingContext.Baking);
        var assessment = new RecipeScorer(Kb, Kb).Score([line], settings);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        var swap = VerdictRule.ChooseSubstitution(assessment.Flags.Single(), [settings]);
        Assert.Equal(expected, swap?.ToDisplay);
        Assert.Equal(FoodTraits.None, swap!.Remaining!.AnyTraits & FoodTraits.Milk);
        Assert.Equal(LactoseLoad.None, swap.Remaining.Lactose);
        Assert.True(swap.Remaining.Contains.HasFlag(FoodTraits.Gluten));
    }

    /// <summary>A vegan dough does not take away butter that is spread on it, and egg stays open as in every ready dough.</summary>
    [Theory]
    [InlineData("blätterteig", "1 Rolle Blätterteig, mit Butter bestrichen")]
    [InlineData("kuchenteig mit butter und zucker", "1 Rolle Kuchenteig mit Butter und Zucker")]
    public void ButterNextToTheDough_IsNotSettledByAVeganDough(string canonical, string raw) =>
        Assert.DoesNotContain(Kb.FindAll(canonical, raw, CookingContext.Baking), s => s.ToDisplay.StartsWith("Vegane", StringComparison.Ordinal));

    /// <summary>
    /// The names are what the ingest parser makes of the lines. It cuts what follows a comma or "zum", so the
    /// name alone would be a butter dough.
    /// </summary>
    public static TheoryData<string, string> LinesWithButterOfItsOwn()
    {
        var data = new TheoryData<string, string>();
        foreach (var (dough, name) in new[] { ("Blätterteig", "blätterteig"), ("Kuchenteig", "kuchenteig"), ("Mürbeteig", "mürbeteig") })
        {
            foreach (var amount in new[] { "1 Rolle", "1" })
            {
                data.Add(name, $"{amount} {dough}, mit Butter eingepinselt");
                data.Add(name, $"{amount} {dough}, mit Butter gut bestrichen");
                data.Add(name, $"{amount} {dough} (mit Butter eingefettet)");
                data.Add($"{name} mit butter", $"{amount} {dough} mit Butter zum Bestreichen");
                data.Add($"{name} mit butter", $"{amount} {dough} mit Butter, bestrichen");
                data.Add($"{name} mit butter", $"{amount} {dough} mit Butter, Zimt und Zucker");
                data.Add($"{name} mit butter", $"{amount} {dough} mit Butter (50 g)");
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(LinesWithButterOfItsOwn))]
    public void ButterOfItsOwn_IsWhatTheMilkAvoiderSwaps(string canonical, string raw)
    {
        var swaps = Kb.FindAll(canonical, raw, CookingContext.Baking);

        Assert.DoesNotContain(swaps, s => s.ToDisplay.StartsWith("Vegane", StringComparison.Ordinal));
        Assert.Contains(swaps, s => s.ToDisplay == "Pflanzenbutter (Block)");
        if (canonical?.EndsWith("butter", StringComparison.Ordinal) == true)
        {
            Assert.Contains(swaps, s => s.ToDisplay == "Laktosefreie Butter");
        }
    }

    [Theory]
    [InlineData("blätterteig mit butter", "1 Rolle Blätterteig mit Butter, ausgerollt")]
    [InlineData("blätterteig mit butter", "1 Rolle Blätterteig mit Butter (aus dem Kühlregal)")]
    public void NoteOnTheDough_KeepsItAButterDough(string canonical, string raw) =>
        Assert.Contains(Kb.FindAll(canonical, raw, CookingContext.Baking), s => s.ToDisplay == "Veganer Blätterteig");

    [Theory]
    [InlineData("blätterteig mit butter", "1 Rolle Blätterteig mit Butter")]
    [InlineData("kuchenteig mit butter", "1 Rolle Kuchenteig mit Butter")]
    [InlineData("mürbeteig mit butter", "1 Rolle Mürbeteig mit Butter")]
    public void DoughWithButter_MayStillHoldEgg(string canonical, string raw) =>
        Assert.True(Kb.LookupProfile(canonical, raw)!.MayContain.HasFlag(FoodTraits.Egg));
}
