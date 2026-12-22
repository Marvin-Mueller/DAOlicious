using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// The last word part of a joined name counts next to the filling (filled-bakery-names, sources.md
/// FBW): a "Nussgipfel" is a wheat pastry, not just nuts. The names themselves are in the golden set.
/// </summary>
public class FilledBakeryNamesTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private static readonly string[] Pastries =
        ["ecken", "stangen", "gipfel", "hoernchen", "schnecken", "kuchen", "strudel", "kipferl", "cookies"];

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
    [InlineData("butter", "Butter für den Apfel-Kuchen")]
    [InlineData("butter", "Butter für Schoko-Cookies")]
    [InlineData("butter", "Butter für den Teig und den Kuchen")]
    [InlineData("butter", "Butter für die Form und den Kuchen")]
    [InlineData("marzipan", "Marzipan für Torten und Kuchen")]
    [InlineData("butter für zwei kuchen", "Butter für zwei Kuchen")]
    [InlineData("butter", "Butter für meinen Kuchen")]
    [InlineData("butter", "Butter für den veganen Kuchen")]
    [InlineData("hähnchenbrust", "Hähnchenbrust für Chicken Nuggets")]
    [InlineData("butter", "Butter für den Teig für den Kuchen")]
    [InlineData("butter", "Butter für den Teig, für den Kuchen")]
    [InlineData("nuss-mischung", "Nuss-Mischung für den Kuchen")]
    [InlineData("zucker-mischung", "Zucker-Mischung für den Kuchen")]
    [InlineData("gewürz-mischung für kuchen", "Gewürz-Mischung für Kuchen")]
    [InlineData("butter", "Für den Kuchen: 100 g Butter")]
    [InlineData("torten-guss", "1 Pck. Torten-Guss")]
    [InlineData("kuchen-glasur", "Kuchen-Glasur")]
    public void Bake_NamedAsThePurpose_IsNoIngredient(string canonical, string line) =>
        Assert.False(Contains(canonical, line).HasFlag(FoodTraits.Gluten), line);

    [Theory]
    [InlineData("backmischung für schokokuchen", "500 g Backmischung für Schokokuchen")]
    [InlineData("backmischung", "500 g Backmischung für den Schokokuchen")]
    [InlineData("kuchen", "1 Kuchen für die Gäste")]
    [InlineData("teig", "1 Teig für den Apfelstrudel")]
    [InlineData("boden", "1 Boden für die Torte")]
    [InlineData("dinkel-backmischung", "Dinkel-Backmischung für Kuchen")]
    [InlineData("mischung", "1 Mischung für Kuchen")]
    [InlineData("für die gäste kuchen", "Für die Gäste Kuchen")]
    [InlineData("kuchen", "Kuchen, in Stücken")]
    [InlineData("kuchen-reste", "200 g Kuchen-Reste")]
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

    /// <summary>A pastry key must never swallow the longer name of a nut: "Erdnussecken" hold peanut.</summary>
    [Fact]
    public void NutPastry_KeepsTheNutItNames()
    {
        const FoodTraits nuts = FoodTraits.Peanut | FoodTraits.TreeNuts | TreeNutKinds.All;
        var matcher = TraitMatcher.LoadEmbedded();
        var lost =
            from entry in matcher.Entries
            where (entry.Contains & nuts) != FoodTraits.None
                && (entry.Key.EndsWith("nuss", StringComparison.Ordinal) || entry.Key is "mandel" or "cashew" or "pekan" or "pistazie" or "macadamia")
            from pastry in Pastries
            from name in new[] { entry.Key + pastry, $"{entry.Key}-{pastry}" }
            where (entry.Contains & nuts & ~matcher.Match(name).Contains) != FoodTraits.None
            select name;
        Assert.Empty(lost);
    }

    [Theory]
    [InlineData("zimtschnecken", false)]
    [InlineData("nussschnecken", false)]
    [InlineData("heidelbeerschnecken", false)]
    [InlineData("mondschnecken", true)]
    [InlineData("kegelschnecke", true)]
    public void Snail_NobodyListed_MayBeAMollusc(string canonical, bool mollusc) =>
        Assert.Equal(mollusc, Kb.LookupProfile(canonical, canonical)!.MayContain.HasFlag(FoodTraits.Molluscs));

    [Fact]
    public void GlutenFreeCookies_AreNoSwapForThemselves()
    {
        var swaps = Kb.FindAll("glutenfreie cookies", "200 g glutenfreie Cookies", CookingContext.Baking);
        Assert.True(Assert.Single(swaps).LabelCheck);
    }

    private static FoodTraits Contains(string canonical, string line) =>
        Kb.LookupProfile(canonical, line)?.Contains ?? FoodTraits.None;
}
