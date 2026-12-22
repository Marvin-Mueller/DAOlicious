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
    [InlineData("für den kuchen butter", "Für den Kuchen Butter")]
    [InlineData("für einen kleinen kuchen butter", "Für einen kleinen Kuchen Butter")]
    [InlineData("für 1 kuchen 3 eier", "Für 1 Kuchen 3 Eier")]
    [InlineData("für kuchen butter", "für kuchen butter")]
    [InlineData("eier", "Teig: 3 Eier für den Kuchen")]
    [InlineData("eier", "3 Eier (Teig) für den Kuchen")]
    [InlineData("öl", "Öl für die panierten Schnitzel")]
    [InlineData("bratwurstschnecken", "2 Bratwurstschnecken")]
    [InlineData("grillschnecke", "1 Grillschnecke")]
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
    [InlineData("kuchen", "Für die Gäste Kuchen, in Stücken")]
    [InlineData("backmischung", "Backmischung (hell) für den Schokokuchen")]
    [InlineData("schnitzel", "4 Schnitzel für 4 Personen paniert")]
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
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf("panierte jackfruitdinger", "200 g panierte Jackfruitdinger"));
        Assert.True(Contains("panierte jackfruitdinger", "200 g panierte Jackfruitdinger").HasFlag(FoodTraits.Gluten));
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf("jackfruit-nuggets", "200 g Jackfruit-Nuggets"));
        Assert.NotEqual(KnowledgeGap.Unknown, Kb.GapOf("chicken nuggets", "200 g Chicken Nuggets"));
    }

    [Fact]
    public void GlutenFreeCookies_AreTheSwapForCookies() =>
        Assert.Contains(Kb.FindAll("cookies", "100 g Cookies", CookingContext.Baking),
            s => s.ToDisplay == "Glutenfreie Cookies" && s.Fixes?.Traits.HasFlag(FoodTraits.Gluten) == true);

    /// <summary>
    /// A pastry key must never swallow the longer name of another food: "Erdnussecken" hold peanut,
    /// a "Leberkäsestange" may hold pork.
    /// </summary>
    [Fact]
    public void Pastry_KeepsTheAllergensAndMeatOfItsFilling()
    {
        const FoodTraits stated = FoodTraits.Peanut | FoodTraits.TreeNuts | TreeNutKinds.All | FoodTraits.Milk | FoodTraits.Egg
            | FoodTraits.Soy | FoodTraits.Fish | FoodTraits.Crustaceans | FoodTraits.Molluscs | FoodTraits.Celery | FoodTraits.Mustard
            | FoodTraits.Sesame | FoodTraits.Lupin | FoodTraits.Meat | MeatKinds.All;
        var matcher = TraitMatcher.LoadEmbedded();
        var lost =
            from entry in matcher.Entries
            where ((entry.Contains | entry.MayContain) & stated) != FoodTraits.None && !entry.Bake
            from start in new[] { entry.Key, $"{entry.Key}-" }
            let alone = matcher.Match(start + "xxx") // what the filling says in front of a word nobody knows
            from pastry in Pastries
            let name = start + pastry
            let filled = matcher.Match(name)
            where (alone.Contains & stated & ~filled.Contains) != FoodTraits.None
                || (alone.MayContain & stated & ~(filled.Contains | filled.MayContain)) != FoodTraits.None
            select name;
        Assert.Equal("", string.Join(" ", lost.Distinct()));
    }

    [Theory]
    [InlineData("zimtschnecken", false)]
    [InlineData("nussschnecken", false)]
    [InlineData("heidelbeerschnecken", false)]
    [InlineData("butterschnecken", false)]
    [InlineData("kräuterschnecken", true)]
    [InlineData("kräuterbutterschnecken", true)]
    [InlineData("knoblauchschnecken", true)]
    [InlineData("mondschnecken", true)]
    [InlineData("kegelschnecke", true)]
    public void Snail_NobodyListed_MayBeAMollusc(string canonical, bool mollusc) =>
        Assert.Equal(mollusc, Kb.LookupProfile(canonical, canonical)!.MayContain.HasFlag(FoodTraits.Molluscs));

    /// <summary>The line names the swap next to the food it replaces, and still holds the gluten.</summary>
    [Theory]
    [InlineData("bulgur mit quinoa", "200 g Bulgur mit Quinoa", "Quinoa")]
    [InlineData("couscous und hirse", "Couscous und Hirse", "Hirse")]
    public void Swap_NamedNextToTheFoodItReplaces_StaysOffered(string canonical, string line, string swap) =>
        Assert.Contains(Kb.FindAll(canonical, line, CookingContext.Any), s => s.ToDisplay == swap && !s.LabelCheck);

    [Fact]
    public void GlutenFreeCookies_AreNoSwapForThemselves()
    {
        var swaps = Kb.FindAll("glutenfreie cookies", "200 g glutenfreie Cookies", CookingContext.Baking);
        Assert.True(Assert.Single(swaps).LabelCheck);
    }

    private static FoodTraits Contains(string canonical, string line) =>
        Kb.LookupProfile(canonical, line)?.Contains ?? FoodTraits.None;
}
