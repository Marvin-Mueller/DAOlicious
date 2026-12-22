using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// The last word part of a joined name counts next to the filling (filled-bakery-names, sources.md
/// FBW): a "Nussgipfel" is a wheat pastry, not just nuts. The names themselves are in the golden set.
/// </summary>
public class FilledBakeryNamesTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("butter", "100 g Butter für den Kuchen")]
    [InlineData("butter", "100 g Butter (für die Torte)")]
    [InlineData("butter", "Butter fürs Bestreichen, für einen Apfelstrudel")]
    [InlineData("butter", "Butter für den Teig")]
    [InlineData("butter für einen kuchen", "100 g Butter für einen Kuchen")]
    [InlineData("butter für kuchen", "Butter für Kuchen")]
    [InlineData("butter für 1 kuchen", "Butter für 1 Kuchen")]
    [InlineData("butter für einen kleinen kuchen", "Butter für einen kleinen Kuchen")]
    [InlineData("butter", "Butter für die Strudelblätter")]
    [InlineData("öl", "Öl für die Nuggets")]
    public void Bake_NamedAsThePurpose_IsNoIngredient(string canonical, string line) =>
        Assert.False(Contains(canonical, line).HasFlag(FoodTraits.Gluten), line);

    [Theory]
    [InlineData("backmischung für schokokuchen", "500 g Backmischung für Schokokuchen")]
    [InlineData("backmischung", "500 g Backmischung für den Schokokuchen")]
    [InlineData("kuchen", "1 Kuchen für die Gäste")]
    [InlineData("teig", "1 Teig für den Apfelstrudel")]
    [InlineData("boden", "1 Boden für die Torte")]
    public void Bake_NamedAsTheProduct_Counts(string canonical, string line) =>
        Assert.True(Contains(canonical, line).HasFlag(FoodTraits.Gluten | FoodTraits.Wheat), line);

    [Theory]
    [InlineData("kuchen")]
    [InlineData("zimtschnecken")]
    [InlineData("nussgipfel")]
    public void Bake_CarriesLowLactose_BecauseOfButterOrMargarine(string canonical) =>
        Assert.Equal(LactoseLoad.Low, Kb.LookupProfile(canonical, canonical)?.Lactose.Load);

    /// <summary>Gluten-free wheat starch is still wheat (sources.md LAEKH), so the swap must not claim to fix it.</summary>
    [Fact]
    public void GlutenFreeBake_MayStillContainWheat()
    {
        var profile = Kb.LookupProfile("glutenfreier nussgipfel", "1 glutenfreier Nussgipfel");
        Assert.False(profile!.Contains.HasFlag(FoodTraits.Gluten));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Wheat));
        Assert.DoesNotContain(Kb.FindAll("cookies", "100 g Cookies", CookingContext.Baking),
            s => s.ToDisplay == "Glutenfreie Cookies" && s.Fixes?.Traits.HasFlag(FoodTraits.Wheat) == true);
    }

    /// <summary>The coating is known, the food in it is not: the line must stay a gap.</summary>
    [Fact]
    public void BreadedUnknownFood_StaysUnknown()
    {
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf("panierte quorndinger", "200 g panierte Quorndinger"));
        Assert.True(Contains("panierte quorndinger", "200 g panierte Quorndinger").HasFlag(FoodTraits.Gluten));
    }

    [Fact]
    public void GlutenFreeCookies_AreTheSwapForCookies() =>
        Assert.Contains(Kb.FindAll("cookies", "100 g Cookies", CookingContext.Baking),
            s => s.ToDisplay == "Glutenfreie Cookies" && s.Fixes?.Traits.HasFlag(FoodTraits.Gluten) == true);

    private static FoodTraits Contains(string canonical, string line) =>
        Kb.LookupProfile(canonical, line)?.Contains ?? FoodTraits.None;
}
