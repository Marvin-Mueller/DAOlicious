using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// The histamine list files "Filet" under meat and rates any "…filet" by it, so a fish the trait
/// list does not know passes as a checked food and the recipe is Green for a fish allergy.
/// </summary>
public partial class FishNameTests
{
    private const FoodTraits MeatOrFish = FoodTraits.Meat | FoodTraits.Fish | FoodTraits.Molluscs | FoodTraits.Crustaceans;

    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    private static readonly SighiProfileRepository Sighi = SighiProfileRepository.LoadFromJsonStrings(
        """
        [
          { "name": "Filet", "canonical_name": "filet", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Frischfisch", "canonical_name": "frischfisch ladenregal", "category": "Fish", "class": "Uncertain", "mechanisms": [], "freshness_dependent": true },
          { "name": "Getrocknete Fische", "canonical_name": "getrocknete fische", "category": "Fish", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Gesalzene Fische", "canonical_name": "gesalzene fische", "category": "Fish", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Sojasauce", "canonical_name": "sojasauce", "category": "Other", "class": "Avoid", "mechanisms": [], "freshness_dependent": false }
        ]
        """,
        "[]");

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(Sighi);

    /// <summary>Roe is sold as such, never as a fillet.</summary>
    private static readonly string[] Roe = ["rogen", "tobiko", "ikura", "masago"];

    /// <summary>Every single-word fish of the trait list; entries for a cut are covered by their fish.</summary>
    public static TheoryData<string> FishKeys()
    {
        var keys = Matcher.Entries.Where(e => e.Contains == FoodTraits.Fish && !e.Key.Contains(' ', StringComparison.Ordinal))
            .Select(e => e.Key)
            .ToHashSet(StringComparer.Ordinal);
        return [.. keys.Where(k => !Roe.Contains(k, StringComparer.Ordinal) && !IsCut(k))];
    }

    private static bool IsCut(string key) =>
        key.EndsWith("filet", StringComparison.Ordinal) || key.EndsWith("steak", StringComparison.Ordinal);

    /// <summary>The cut decides nothing: not the allergen, and a fish steak is no meat either.</summary>
    [Theory]
    [MemberData(nameof(FishKeys))]
    public void CutOfAKnownFish_IsFishAndNoMeat(string fish)
    {
        ArgumentNullException.ThrowIfNull(fish);
        // "Renke" links with an n: "Renkenfilet".
        var stem = fish.EndsWith('e', StringComparison.Ordinal) ? fish + "n" : fish;
        foreach (var cut in (string[])["filet", "filets", "steak", "steaks"])
        {
            Assert.All((string[])[stem + cut, $"{fish} {cut}"], name =>
            {
                var match = Matcher.Match(name, $"500 g {name}");
                Assert.True(match.Contains.HasFlag(FoodTraits.Fish), name);
                Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (FoodTraits.Meat | FoodTraits.MammalMeat));
            });
        }
    }

    /// <summary>A "…filet" the knowledge base names itself says which animal it is, or that it may be either.</summary>
    [Fact]
    public void EveryFilletOfTheKnowledgeBase_CarriesFishOrMeat()
    {
        var assembly = typeof(TraitMatcher).Assembly;
        var fillets = assembly.GetManifestResourceNames()
            .Where(n => n.EndsWith(".json", StringComparison.Ordinal))
            .SelectMany(n =>
            {
                using var reader = new StreamReader(assembly.GetManifestResourceStream(n)!);
                return FilletName().Matches(reader.ReadToEnd()).Select(m => m.Value);
            })
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        Assert.NotEmpty(fillets);
        Assert.All(fillets, name =>
        {
            var match = Matcher.Match(name, name);
            Assert.True(((match.Contains | match.MayContain) & MeatOrFish) != FoodTraits.None, name);
        });
    }

    [Theory]
    [InlineData("hechtfilet")]
    [InlineData("limandesfilet")]
    [InlineData("rotzunge")]
    [InlineData("rochenflügel")]
    [InlineData("steinbeisser")]
    [InlineData("seehasenrogen")]
    [InlineData("marlinsteak")]
    [InlineData("störsteak")]
    [InlineData("köhler filet")]
    [InlineData("welssteak")]
    [InlineData("hairückenfilet")]
    [InlineData("haie")]
    [InlineData("lottefilet")]
    [InlineData("colinfilet")]
    [InlineData("meerbarbe")]
    [InlineData("goldbuttfilet")]
    [InlineData("kretzerfilet")]
    [InlineData("fogosch")]
    [InlineData("brosmenfilet")]
    [InlineData("brosmen filet")]
    [InlineData("brosmen-filet")]
    [InlineData("brosmenrückenfilet")]
    [InlineData("brosmenloin")]
    [InlineData("köhlerrückenfilet")]
    [InlineData("köhler rückenfilet")]
    [InlineData("raubwelsfilet")]
    [InlineData("silberwelsfilet")]
    [InlineData("welsbäckchen")]
    [InlineData("störbäckchen")]
    [InlineData("räucherstör")]
    [InlineData("räucherstörfilet")]
    [InlineData("blauhaifilet")]
    [InlineData("dornhai")]
    [InlineData("brachsenfilet")]
    [InlineData("brachsmen")]
    [InlineData("turbotfilet")]
    [InlineData("glattbuttfilet")]
    [InlineData("barbenfilet")]
    [InlineData("flussbarbe")]
    [InlineData("rouget")]
    [InlineData("meeraal")]
    [InlineData("plötzenfilet")]
    [InlineData("kingklip")]
    [InlineData("kingfishfilet")]
    [InlineData("kingfish steaks")]
    [InlineData("sushi")]
    [InlineData("gemischtes sushi")]
    [InlineData("sashimi")]
    public void FishAllergy_IsNeverGreen(string name)
    {
        var settings = new IntoleranceSettings(HistamineActive: false, LactoseActive: false, AssumeFresh: true, Avoid: FoodTraits.Fish);
        var line = new RecipeIngredient($"250 g {name}", name, null, StructuralRole.Supporting, CookingContext.Any);
        Assert.NotEqual(Verdict.Green, new RecipeScorer(Kb, Kb).Score([line], settings).Verdict);
    }

    /// <summary>The cream horn is filled with whipped cream, some sushi with cream cheese; roe spread holds little milk, if any.</summary>
    [Theory]
    [InlineData("schillerlocken", LactoseLoad.High)]
    [InlineData("taramas", LactoseLoad.Low)]
    [InlineData("taramosalata", LactoseLoad.Low)]
    [InlineData("sushi", LactoseLoad.High)]
    public void ProductThatMayHoldMilk_CarriesItsLactose(string name, LactoseLoad load) =>
        Assert.Equal(load, Matcher.Match(name, $"250 g {name}").Lactose);

    [Theory]
    [InlineData("4 Schillerlocken", "schillerlocken")]
    [InlineData("12 Stück Sushi", "sushi")]
    public void ProductWithACreamFilling_IsNeverGreenForLactose(string raw, string name)
    {
        var settings = new IntoleranceSettings(HistamineActive: false, LactoseActive: true, AssumeFresh: true, Avoid: FoodTraits.None);
        var line = new RecipeIngredient(raw, name, null, StructuralRole.Supporting, CookingContext.Any);
        Assert.NotEqual(Verdict.Green, new RecipeScorer(Kb, Kb).Score([line], settings).Verdict);
    }

    /// <summary>Swiss breadcrumbs share their name with the fish Brosme.</summary>
    [Theory]
    [InlineData("brosmen")]
    [InlineData("brotbrosmen")]
    [InlineData("zwiebackbrosmen")]
    [InlineData("brosmen (1 stück)")]
    public void Breadcrumbs_AreGlutenAndNoFish(string name)
    {
        var match = Matcher.Match(name, $"3 EL {name}");
        Assert.True(match.Contains.HasFlag(FoodTraits.Gluten | FoodTraits.Wheat));
        Assert.False(match.Contains.HasFlag(FoodTraits.Fish));
    }

    [Theory]
    [InlineData("brosmen filet")]
    [InlineData("brosmenrückenfilet")]
    [InlineData("brosmenloin")]
    public void CutOfBrosme_IsNoBreadcrumbs(string name)
    {
        var match = Matcher.Match(name, $"300 g {name}");
        Assert.Equal(FoodTraits.Fish, match.Contains);
        Assert.Equal(FoodTraits.None, match.MayContain);
    }

    /// <summary>Gluten-free crumbs may be made with gluten-free wheat starch.</summary>
    [Theory]
    [InlineData("glutenfreie brosmen")]
    [InlineData("glutenfreie brotbrosmen")]
    [InlineData("brosmen, glutenfrei")]
    [InlineData("brotbrosmen (glutenfrei)")]
    [InlineData("glutenfreie semmelbrösel")]
    [InlineData("glutenfreie brösmeli")]
    [InlineData("glutenfreie brösel")]
    [InlineData("glutenfreies weckmehl")]
    [InlineData("glutenfreies panko")]
    [InlineData("paniermehl, glutenfrei")]
    public void GlutenFreeBreadcrumbs_MayStillHoldWheat(string name)
    {
        var match = Matcher.Match(name, $"3 EL {name}");
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.Gluten));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Wheat));
    }

    [Theory]
    [InlineData("garnelenrogen", FoodTraits.Crustaceans)]
    [InlineData("hummerrogen", FoodTraits.Crustaceans)]
    [InlineData("jakobsmuschelrogen", FoodTraits.Molluscs)]
    [InlineData("seeigelrogen", FoodTraits.None)]
    public void RoeOfShellfish_IsNoFish(string name, FoodTraits animal)
    {
        var match = Matcher.Match(name, $"50 g {name}");
        Assert.Equal(animal, (match.Contains | match.MayContain) & (FoodTraits.Fish | FoodTraits.Crustaceans | FoodTraits.Molluscs));
    }

    [Theory]
    [InlineData("störrückensteak")]
    [InlineData("köhlerrückensteak")]
    [InlineData("lachsrückensteak")]
    public void StackedCutOfAFish_IsNoMeat(string name)
    {
        var match = Matcher.Match(name, $"2 {name}");
        Assert.True(match.Contains.HasFlag(FoodTraits.Fish));
        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (FoodTraits.Meat | FoodTraits.MammalMeat));
    }

    [Theory]
    [InlineData("unagi-sauce")]
    [InlineData("unagisoße")]
    [InlineData("unagi sosse")]
    [InlineData("unagi tare")]
    [InlineData("aal-sauce")]
    [InlineData("aalsauce")]
    public void EelGlaze_HasTheHistamineRatingOfSoySauce(string name) =>
        Assert.Equal(ToleranceClass.Avoid, Sighi.HistamineOfCommonName(name)?.Class);

    [Fact]
    public void Goldbutter_IsMilkAndNoFish()
    {
        var match = Matcher.Match("goldbutter", "100 g Goldbutter");
        Assert.True(match.Contains.HasFlag(FoodTraits.Milk));
        Assert.False(match.Contains.HasFlag(FoodTraits.Fish));
    }

    /// <summary>"…sen" before a word with f holds the letters of "senf"; mustard itself brings its own f.</summary>
    [Theory]
    [InlineData("brachsenfilet", false)]
    [InlineData("gemsenfilet", false)]
    [InlineData("hasenfilets", false)]
    [InlineData("hülsenfrüchte", false)]
    [InlineData("honigsenffilet", true)]
    [InlineData("feigensenffrüchte", true)]
    [InlineData("senffilet", true)]
    [InlineData("senfilet", true)]
    [InlineData("dijonsenf", true)]
    [InlineData("rosenfilet mit senf", true)]
    public void Mustard_IsOnlyWhereTheWordSaysSo(string name, bool mustard) =>
        Assert.Equal(mustard, Matcher.Match(name, $"200 g {name}").Contains.HasFlag(FoodTraits.Mustard));

    /// <summary>Game sausage is commonly made with pork or its fat: naming the game must not hide that.</summary>
    [Theory]
    [InlineData("gamssalami")]
    [InlineData("gamssalsiz")]
    [InlineData("gemssalami")]
    [InlineData("hirschsalsiz")]
    [InlineData("hirschsalami")]
    public void GameSausage_MayHoldPork(string name)
    {
        var match = Matcher.Match(name, $"100 g {name}");
        Assert.True(match.Contains.HasFlag(FoodTraits.MammalMeat));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Pork));
    }

    [Theory]
    [InlineData("gemspfeffer", true)]
    [InlineData("gemsfilet", true)]
    [InlineData("gems-rücken", true)]
    [InlineData("gemsen", true)]
    [InlineData("gämse", true)]
    [InlineData("gams", true)]
    [InlineData("little gems", false)]
    [InlineData("baby-gems", false)]
    [InlineData("gemswurz", false)]
    [InlineData("gamswurz", false)]
    [InlineData("gämswurz", false)]
    public void Chamois_IsGameAndNoLettuceOrPlant(string name, bool game) =>
        Assert.Equal(game, Matcher.Match(name, $"2 {name}").Contains.HasFlag(FoodTraits.MammalMeat));

    /// <summary>A lettuce next to mince says nothing about the mince.</summary>
    [Fact]
    public void LittleGemsWithMince_MayStillHoldPork() =>
        Assert.True(Matcher.Match("little gems", "2 Little Gems mit Hackfleisch").MayContain.HasFlag(FoodTraits.Pork));

    /// <summary>Sushi names no filling: whatever is common in it may be, and no more is claimed.</summary>
    [Theory]
    [InlineData("sushi")]
    [InlineData("gemischtes sushi")]
    public void Sushi_MayHoldWhatIsCommonInIt(string name)
    {
        const FoodTraits common = FoodTraits.Fish | FoodTraits.Crustaceans | FoodTraits.Molluscs | FoodTraits.Egg
            | FoodTraits.Milk | FoodTraits.Soy | FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Sesame | FoodTraits.Mustard
            | FoodTraits.LatexFruits | FoodTraits.RagweedPollenFoods;
        var match = Matcher.Match(name, $"12 Stück {name}");
        Assert.Equal(FoodTraits.None, match.Contains);
        Assert.Equal(common, match.MayContain);
    }

    [Theory]
    [InlineData("sushi-reis")]
    [InlineData("sushireis")]
    [InlineData("reis für sushi")]
    public void RiceForSushi_IsNoSushi(string name) =>
        Assert.Equal(FoodTraits.None, Matcher.Match(name, $"300 g {name}").MayContain);

    /// <summary>Fish livers are no mammal meat, butterfish no butter.</summary>
    [Theory]
    [InlineData("dorschleber", FoodTraits.Meat | FoodTraits.MammalMeat)]
    [InlineData("quappenleber", FoodTraits.Meat | FoodTraits.MammalMeat)]
    [InlineData("butterfisch", FoodTraits.Milk)]
    [InlineData("buttermakrele", FoodTraits.Milk)]
    public void FishName_BringsNoOtherAnimal(string name, FoodTraits other)
    {
        var match = Matcher.Match(name, $"200 g {name}");
        Assert.True(match.Contains.HasFlag(FoodTraits.Fish));
        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & other);
    }

    [Theory]
    [InlineData("bacalao")]
    [InlineData("baccalà")]
    [InlineData("baccala")]
    [InlineData("bottarga")]
    [InlineData("taramas")]
    [InlineData("taramosalata")]
    [InlineData("ikura")]
    [InlineData("rogen")]
    [InlineData("seehasenrogen")]
    [InlineData("forellenrogen")]
    public void SaltedOrDriedFish_RatesLikeIt(string name) =>
        Assert.Equal(ToleranceClass.Avoid, Sighi.HistamineOfFish(name)?.Class);

    [Theory]
    [InlineData("angebrochene packung nudeln")]
    [InlineData("schleierkraut")]
    [InlineData("hokkaido")]
    [InlineData("welschriesling")]
    [InlineData("thaifilet")]
    [InlineData("köhler senf")]
    [InlineData("störung")]
    [InlineData("schalotte")]
    [InlineData("charlotte")]
    [InlineData("ammerland butter")]
    [InlineData("schlemmerland käse")]
    [InlineData("rhabarber")]
    [InlineData("barbecuesauce")]
    [InlineData("barbera")]
    [InlineData("berliner krapfen")]
    [InlineData("turbotomaten")]
    [InlineData("kingfisher bier")]
    [InlineData("plötzlich")]
    [InlineData("grapefruit (kerne entfernen, falls sie stören)")]
    [InlineData("unagi-sauce")]
    public void WordThatOnlyHoldsAFishName_IsNoFish(string name) =>
        Assert.False(Matcher.Match(name, $"1 {name}").Contains.HasFlag(FoodTraits.Fish));

    /// <summary>The glaze for eel is a soy sauce: naming the eel must not make it a checked fish without soy.</summary>
    [Theory]
    [InlineData("unagi-sauce")]
    [InlineData("unagi sauce")]
    [InlineData("unagisauce")]
    [InlineData("unagisoße")]
    [InlineData("aal-sauce")]
    public void EelGlaze_IsASoySauce(string name)
    {
        var match = Matcher.Match(name, $"2 EL {name}");
        const FoodTraits soySauce = FoodTraits.Soy | FoodTraits.Gluten | FoodTraits.Wheat;
        Assert.Equal(soySauce, match.Contains & soySauce);
        Assert.True(match.MayContain.HasFlag(FoodTraits.Fish), name);
    }

    [GeneratedRegex(@"[\p{L}-]+[Ff]ilets?(?![\p{L}])")]
    private static partial Regex FilletName();
}
