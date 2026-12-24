using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// The combined ingest knowledge base (ADR 0007): profiles with traits, substitution
/// candidates with their remaining load as computed by <see cref="RecipeScorer"/>.
/// SIGHI data comes from a small fixture (the real list is not public).
/// </summary>
public class KnowledgeBaseTests
{
    private const string SighiFixture = """
        [
          { "name": "Crème fraîche", "canonical_name": "crème fraîche", "category": "Dairy", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Sahne", "canonical_name": "sahne", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Apfelessig", "canonical_name": "apfelessig", "category": "Spices", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Alkohol", "canonical_name": "alkohol", "category": "Beverages", "class": "Avoid", "mechanisms": ["DaoInhibitor"], "freshness_dependent": false },
          { "name": "Brühe", "canonical_name": "brühe", "category": "Spices", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Tomate", "canonical_name": "tomate", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Nüsse", "canonical_name": "nüsse", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Macadamianuss", "canonical_name": "macadamianuss", "category": "FruitsNutsSeeds", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Bohne", "canonical_name": "bohne", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings(SighiFixture, "[]"));

    private static readonly RecipeScorer Scorer = new(Kb, Kb);

    private static FlaggedIngredient FlagFor(string raw, string canonical, CookingContext context = CookingContext.Any,
        StructuralRole role = StructuralRole.Defining) =>
        Assert.Single(Scorer.CollectFlags([new RecipeIngredient(raw, canonical, null, role, context)]));

    [Fact]
    public void Profile_FromCompound_WhenNoExactEntry()
    {
        var profile = Kb.LookupProfile("hühnerbrühepulver", "2 TL, gestr. Hühnerbrühepulver");

        Assert.NotNull(profile);
        Assert.Equal(FoodTraits.Meat, profile.Contains);
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Celery));
    }

    [Fact]
    public void Profile_UsesRawText_WhenCanonicalIsBroken()
    {
        var profile = Kb.LookupProfile(string.Empty, "1 TL, gehäuft Paniermehl");
        Assert.Equal(FoodTraits.Gluten | FoodTraits.Fructans | FoodTraits.Wheat, profile?.Contains);
    }

    [Theory]
    [InlineData("rotwein", ToleranceClass.Avoid)]
    [InlineData("kirschwasser", ToleranceClass.Avoid)]
    [InlineData("gemüsebrühe", ToleranceClass.Avoid)]
    [InlineData("hühnerbrühepulver", ToleranceClass.Avoid)]
    [InlineData("gemüsebrühwürfel", ToleranceClass.Avoid)]
    [InlineData("hühnerbrühpulver", ToleranceClass.Avoid)]
    [InlineData("kirschtomaten", ToleranceClass.Avoid)]
    [InlineData("pekannüsse", ToleranceClass.Avoid)]
    [InlineData("macadamianüsse", ToleranceClass.WellTolerated)]
    [InlineData("kidneybohnen", ToleranceClass.Avoid)]
    [InlineData("vanilleschote", ToleranceClass.WellTolerated)]
    [InlineData("vanillebohne", ToleranceClass.WellTolerated)]
    public void Histamine_ForCompoundsAndDrinks(string canonical, ToleranceClass expected) =>
        Assert.Equal(expected, Kb.LookupProfile(canonical, canonical)?.Histamine.Class ?? ToleranceClass.WellTolerated);

    [Fact]
    public void UnknownIngredient_HasNoProfile() =>
        Assert.Null(Kb.LookupProfile("radieschen", "2 Radieschen"));

    [Fact]
    public void Milk_Candidates_CarryTheirOwnLoad()
    {
        var flag = FlagFor("500 ml Milch", "milch");
        var byName = flag.Candidates.ToDictionary(c => c.ToDisplay);

        Assert.Equal(FoodTraits.Milk, byName["Laktosefreie Milch"].Remaining!.Contains);
        Assert.Equal(LactoseLoad.None, byName["Laktosefreie Milch"].Remaining!.Lactose);
        Assert.True(byName["Haferdrink"].Remaining!.Contains.HasFlag(FoodTraits.Gluten));
        Assert.Equal(FoodTraits.Soy | FoodTraits.Nickel | FoodTraits.BirchPollenFoods, byName["Sojadrink"].Remaining!.Contains);
        Assert.Equal("Laktosefreie Milch", flag.Candidates[0].ToDisplay);
    }

    [Fact]
    public void LactoseFreeCremeFraiche_KeepsHistamine()
    {
        var flag = FlagFor("150 g Crème fraîche", "crème fraîche", CookingContext.Sauce);
        var lactoseFree = flag.Candidates.Single(c => c.ToDisplay == "Laktosefreie Crème fraîche");
        var coconut = flag.Candidates.Single(c => c.ToDisplay.StartsWith("Kokosmilch", StringComparison.Ordinal));

        Assert.Equal(ToleranceClass.Uncertain, lactoseFree.Remaining!.Histamine);
        Assert.Equal(ToleranceClass.WellTolerated, coconut.Remaining!.Histamine);
        Assert.Equal(FoodTraits.None, coconut.Remaining.Contains);
    }

    [Fact]
    public void Wine_Substitute_GrapeJuiceSolvesAlcoholAndHistamine()
    {
        var flag = FlagFor("200 ml Rotwein", "rotwein", CookingContext.Sauce);
        var juice = Assert.Single(flag.Candidates, c => c.ToDisplay == "Traubensaft");

        // Grapes are high in salicylates too, so the juice does not solve that trait.
        Assert.Equal(FoodTraits.Salicylates, juice.Remaining!.Contains);
        Assert.Equal(ToleranceClass.WellTolerated, juice.Remaining.Histamine);
    }

    [Fact]
    public void WhiteWine_Substitute_LightGrapeJuiceInAnyContext()
    {
        var flag = FlagFor("100 ml trockener Weißwein", "trockener weißwein");
        var juice = Assert.Single(flag.Candidates);

        Assert.Equal("Heller Traubensaft", juice.ToDisplay);
        Assert.Equal(FoodTraits.Salicylates, juice.Remaining!.Contains);
        Assert.Equal(ToleranceClass.WellTolerated, juice.Remaining.Histamine);
    }

    [Fact]
    public void RedWine_KeepsDarkGrapeJuice()
    {
        var flag = FlagFor("200 ml Rotwein", "rotwein", CookingContext.Sauce);

        Assert.DoesNotContain(flag.Candidates, c => c.ToDisplay == "Heller Traubensaft");
    }

    [Theory]
    [InlineData(CookingContext.Sauce)]
    [InlineData(CookingContext.RawTopping)]
    public void Butter_LactoseFreeButterSolvesOnlyLactose(CookingContext context)
    {
        var flag = FlagFor("30 g Butter", "butter", context);
        var butter = flag.Candidates[0];

        Assert.Equal("Laktosefreie Butter", butter.ToDisplay);
        Assert.Equal(LactoseLoad.None, butter.Remaining!.Lactose);
        Assert.Equal(FoodTraits.Milk, butter.Remaining.Contains);
    }

    [Fact]
    public void Butter_Searing_StillPrefersOil()
    {
        var flag = FlagFor("2 EL Butter", "butter", CookingContext.Searing);

        Assert.StartsWith("Pflanzenöl", flag.Candidates[0].ToDisplay, StringComparison.Ordinal);
        Assert.Contains(flag.Candidates, c => c.ToDisplay == "Laktosefreie Butter");
    }

    [Fact]
    public void Honey_MapleSyrupSolvesHoneyFructoseAndSalicylates()
    {
        var flag = FlagFor("2 EL Honig", "honig");
        var maple = Assert.Single(flag.Candidates, c => c.ToDisplay == "Ahornsirup");

        Assert.Equal(FoodTraits.Honey | FoodTraits.Fructose | FoodTraits.Salicylates, flag.Contains);
        Assert.Equal(FoodTraits.None, maple.Remaining!.AnyTraits);
    }

    [Fact]
    public void Salicylates_TomatoPasteCarriesTheTrait_WithoutAnyOtherConcern()
    {
        var flag = FlagFor("2 EL Tomatenmark", "tomatenmark");

        Assert.Equal(FoodTraits.Salicylates | FoodTraits.Nightshades | FoodTraits.GrassPollenFoods | FoodTraits.LtpFoods, flag.Contains);
        Assert.Equal(FoodTraits.None, flag.MayContain);
    }

    [Fact]
    public void AgaveSyrup_MapleSyrupSolvesFructose()
    {
        var flag = FlagFor("3 EL Agavendicksaft", "agavendicksaft");
        var maple = Assert.Single(flag.Candidates, c => c.ToDisplay == "Ahornsirup");

        Assert.Equal(FoodTraits.Fructose, flag.Contains);
        Assert.Equal(FoodTraits.None, maple.Remaining!.AnyTraits);
    }

    [Fact]
    public void Fructose_DextroseIsOffered()
    {
        var flag = FlagFor("50 g Fruktose", "fruktose");

        _ = Assert.Single(flag.Candidates, c => c.ToDisplay == "Traubenzucker");
    }

    [Theory]
    [InlineData("100 g Fruktose-Glukose-Sirup", "fruktose-glukose-sirup")]
    [InlineData("2 EL Glukose-Fruktose-Sirup", "glukose-fruktose-sirup")]
    public void FructoseSyrups_GlucoseSyrupSolvesFructose(string line, string canonical)
    {
        var flag = FlagFor(line, canonical);
        var glucose = Assert.Single(flag.Candidates, c => c.ToDisplay == "Glukosesirup");

        Assert.Equal(FoodTraits.None, glucose.Remaining!.AnyTraits);
    }

    [Fact]
    public void Garlic_GarlicOilSolvesFructans()
    {
        var flag = FlagFor("2 Knoblauchzehen", "knoblauchzehe");
        var oil = Assert.Single(flag.Candidates, c => c.ToDisplay == "Knoblauchöl");

        Assert.Equal(FoodTraits.Fructans, flag.Contains);
        Assert.Equal(FoodTraits.None, oil.Remaining!.AnyTraits);
    }

    [Fact]
    public void Onion_SpringOnionGreenSolvesFructans()
    {
        var flag = FlagFor("1 Zwiebel", "zwiebel");
        var green = Assert.Single(flag.Candidates, c => c.ToDisplay == "Frühlingszwiebelgrün");

        Assert.Equal(FoodTraits.None, green.Remaining!.AnyTraits);
    }

    [Fact]
    public void Flour_GlutenFreeMixSolvesGlutenAndFructans()
    {
        var flag = FlagFor("200 g Mehl", "mehl");
        var mix = Assert.Single(flag.Candidates, c => c.ToDisplay == "Glutenfreie Mehlmischung");

        Assert.Equal(FoodTraits.Gluten | FoodTraits.Fructans | FoodTraits.Wheat, flag.Contains);
        Assert.Equal(FoodTraits.None, mix.Remaining!.AnyTraits & (FoodTraits.Gluten | FoodTraits.Fructans));
    }

    [Fact]
    public void Lentils_AsMeatSubstitute_BringGosAlong()
    {
        var own = Kb.LookupProfile("linse", "Rote Linsen")!;

        Assert.Equal(FoodTraits.Gos | FoodTraits.Legumes | FoodTraits.Lentil | FoodTraits.Nickel, own.Contains);
    }

    [Fact]
    public void AppleSauce_AsSubstitute_BringsFructoseAndSorbitolAlong()
    {
        var own = Kb.LookupProfile("apfelmus", "Apfelmus")!;

        Assert.Equal(FoodTraits.Fructose | FoodTraits.Sorbitol | FoodTraits.BirchPollenFoods | FoodTraits.LtpFoods, own.Contains);
    }

    [Fact]
    public void MayContain_GetsLabelCheckCandidate()
    {
        var flag = FlagFor("1 TL Gemüsebrühe", "gemüsebrühe");
        var check = Assert.Single(flag.Candidates, c => c.LabelCheck);

        Assert.Equal(KnowledgeBase.LabelCheckNote, check.Note);
        Assert.Equal(FoodTraits.None, check.Remaining!.AnyTraits);
    }

    [Fact]
    public void Sauce_PrefersStarchOverFlourMix()
    {
        var flag = FlagFor("1 EL Mehl", "mehl", CookingContext.Sauce, StructuralRole.Supporting);
        Assert.Equal("Speisestärke", flag.Candidates[0].ToDisplay);
    }

    [Fact]
    public void Evaluate_VeganAndCeliac_PicksSoyDrink()
    {
        var flag = FlagFor("500 ml Milch", "milch");
        var vegan = new IntoleranceSettings(false, false, true, Diet: Diet.Vegan);
        var celiac = new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Gluten);

        var result = VerdictRule.Evaluate([flag], [vegan, celiac]);

        Assert.Equal("Sojadrink", result.Flags[0].SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void EverySubstitution_DeclaresFixes()
    {
        var all = SubstitutionRepository.LoadFromJson(ReadEmbedded("substitutions.json"));
        Assert.All(all, e => Assert.NotNull(e.Fixes));
    }

    private static string ReadEmbedded(string name)
    {
        using var stream = typeof(KnowledgeBase).Assembly.GetManifestResourceStream($"DAOlicious.Knowledge.data.{name}")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
