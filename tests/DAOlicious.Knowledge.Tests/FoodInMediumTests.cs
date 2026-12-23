using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// "Tomaten in Olivenöl" are tomatoes: the food before "in" is rated, and with it what it lies
/// in when that is a food of its own.
/// </summary>
public class FoodInMediumTests
{
    private const string SighiFixture = """
        [
          { "name": "Tomate", "canonical_name": "tomate", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Gurke", "canonical_name": "gurke", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Rohschinken", "canonical_name": "rohschinken", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Butter", "canonical_name": "butter", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Pflanzenöl", "canonical_name": "pflanzenöl", "category": "FatsOils", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Alkohol", "canonical_name": "alkohol", "category": "Beverages", "class": "Avoid", "mechanisms": ["DaoInhibitor"], "freshness_dependent": false },
          { "name": "Lachs", "canonical_name": "lachs", "category": "Fish", "class": "Uncertain", "mechanisms": [], "freshness_dependent": true },
          { "name": "Fischkonserven", "canonical_name": "fischkonserven", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings(SighiFixture, "[]"));

    [Theory]
    [InlineData("getrocknete tomaten in olivenöl", new[] { "getrocknete tomaten", "olivenöl" })]
    [InlineData("rosa thon im wasser", new[] { "rosa thon", "wasser" })]
    [InlineData("rosinen in rum eingelegt", new[] { "rosinen", "rum" })]
    [InlineData("gurken in einer marinade", new[] { "gurken", "marinade" })]
    [InlineData("sardinen in zitronensaft", new[] { "sardinen", "zitronensaft" })]
    [InlineData("tomaten in scheiben in öl", new[] { "tomaten", "öl" })]
    [InlineData("pfirsiche in rum-sirup", new[] { "pfirsiche", "rum-sirup" })] // the hyphen hides no food
    [InlineData("pfirsiche in rum sirup", new[] { "pfirsiche", "rum sirup" })]
    [InlineData("hähnchen in tomaten saft", new[] { "hähnchen", "tomaten saft" })]
    [InlineData("gurken in tomaten-würfeln", new[] { "gurken", "tomaten-würfeln" })]
    [InlineData("hähnchen in tomaten-saft", new[] { "hähnchen", "tomaten-saft" })]
    [InlineData("früchte im eisbecher", new[] { "früchte", "eisbecher" })] // a sundae, no pack
    [InlineData("speisestärke in milch angerührt", new[] { "speisestärke", "milch" })]
    [InlineData("fisch in würzigem sud", new[] { "fisch", "würzigem sud" })]
    [InlineData("rindfleisch in rotwein aus der flasche", new[] { "rindfleisch", "rotwein" })]
    [InlineData("hähnchen in tomaten aus der dose", new[] { "hähnchen", "tomaten" })]
    [InlineData("hähnchen in tomaten aus der konservendose", new[] { "hähnchen", "tomaten" })]
    [InlineData("nudeln in tomatensauce aus dem glas", new[] { "nudeln", "tomatensauce" })]
    [InlineData("gurken in tomaten würfeln", new[] { "gurken", "tomaten" })]
    [InlineData("gurken in feine tomaten würfel geschnitten", new[] { "gurken", "feine tomaten" })]
    [InlineData("datteln in speck scheiben", new[] { "datteln", "speck" })]
    [InlineData("rindfleisch in rotwein bester qualität", new[] { "rindfleisch", "rotwein" })]
    [InlineData("tomaten in aufgelöster butter", new[] { "tomaten", "aufgelöster butter" })] // the butter is what was melted
    [InlineData("tomaten in gehackter petersilie", new[] { "tomaten", "gehackter petersilie" })]
    [InlineData("tomaten in fein gehackter petersilie", new[] { "tomaten", "fein gehackter petersilie" })]
    [InlineData("tomaten in frischer gehackter petersilie", new[] { "tomaten", "frischer gehackter petersilie" })]
    [InlineData("speck in gebratenen kartoffeln", new[] { "speck", "gebratenen kartoffeln" })]
    [InlineData("thon in öl abgetropft", new[] { "thon", "öl" })]
    [InlineData("thunfisch in nativem olivenöl extra", new[] { "thunfisch", "nativem olivenöl" })]
    [InlineData("tomaten in olivenöl extra vergine", new[] { "tomaten", "olivenöl" })]
    [InlineData("thunfisch in wasser mit salz", new[] { "thunfisch", "wasser", "salz" })]
    [InlineData("feta in öl mit kräutern", new[] { "feta", "öl", "kräutern" })]
    [InlineData("kartoffeln in würfeln mit schale", new[] { "kartoffeln" })]
    [InlineData("gurken in grösse m rotwein", new[] { "gurken", "grösse m rotwein" })] // a grade hides no food
    [InlineData("gurken in rotwein-qualität", new[] { "gurken", "rotwein-qualität" })]
    [InlineData("tomaten in olivenöl mit gehackter petersilie", new[] { "tomaten", "olivenöl", "gehackter petersilie" })]
    [InlineData("tomaten in butter mit fein gehacktem knoblauch", new[] { "tomaten", "butter", "fein gehacktem knoblauch" })]
    [InlineData("thunfisch in wasser ohne salz", new[] { "thunfisch", "wasser" })]
    [InlineData("safran in 2 el wasser", new[] { "safran", "wasser" })]
    [InlineData("tomaten in ca. 2 el olivenöl", new[] { "tomaten", "olivenöl" })]
    public void Parts_AreTheFoodAndWhatItLiesIn(string canonical, string[] expected) =>
        Assert.Equal(expected, FoodInMedium.Parts(canonical));

    [Theory]
    [InlineData("kichererbsen im glas", "kichererbsen")]
    [InlineData("mais in der dose", "mais")]
    [InlineData("feta in salzlake", "feta")]
    [InlineData("ananas im eigenen saft", "ananas")]
    [InlineData("karotten in feine würfel geschnitten", "karotten")]
    [InlineData("eier in grösse m", "eier")]
    [InlineData("eier in grösse m-l", "eier")]
    [InlineData("eier in grösse xl", "eier")]
    [InlineData("milch in bio-qualität", "milch")]
    [InlineData("lachs in sushi-qualität", "lachs")]
    [InlineData("pfirsiche in leicht gezuckertem sirup", "pfirsiche")]
    [InlineData("butter in flöckchen", "butter")]
    [InlineData("parmesan im stück", "parmesan")]
    [InlineData("parmesan in spänen", "parmesan")]
    [InlineData("huhn im ganzen", "huhn")]
    [InlineData("äpfel in spalten", "äpfel")]
    [InlineData("mandeln in blättchen", "mandeln")]
    [InlineData("schokolade in raspeln", "schokolade")]
    [InlineData("pizzatomaten im tetra pak", "pizzatomaten")]
    [InlineData("mozzarella in stücke gezupft", "mozzarella")]
    [InlineData("karotten in 2-cm-würfel", "karotten")]
    [InlineData("thunfisch im eigenen sud", "thunfisch")]
    [InlineData("thunfisch in eigenem aufguss", "thunfisch")]
    [InlineData("peperoni in feinen streifen", "peperoni")]
    [InlineData("kartoffeln in 1 cm dicken scheiben", "kartoffeln")]
    [InlineData("karotten in ca. 2 cm grosse stücke geschnitten", "karotten")]
    [InlineData("karotten in würfel von 2 cm", "karotten")]
    [InlineData("poulet in mundgerechten stücken", "poulet")]
    [InlineData("rindfleisch in bester qualität", "rindfleisch")]
    [InlineData("ananas in eigenem saft aus der dose", "ananas")]
    [InlineData("äpfel in zwei hälften", "äpfel")]
    [InlineData("karotten in julienne", "karotten")]
    [InlineData("karotten in rädchen", "karotten")]
    [InlineData("karotten in rauten", "karotten")]
    [InlineData("lauch in halbringen", "lauch")]
    [InlineData("gelatine in blättern", "gelatine")]
    [InlineData("wurst in rädli", "wurst")]
    [InlineData("schweinefleisch in mocken", "schweinefleisch")]
    [InlineData("thunfisch in seinem saft", "thunfisch")]
    [InlineData("tomaten in ihrem eigenen saft", "tomaten")]
    [InlineData("petersilie im bund", "petersilie")]
    [InlineData("rosmarin im topf", "rosmarin")]
    [InlineData("poulet in teilen", "poulet")]
    [InlineData("butter in zimmertemperatur", "butter")]
    [InlineData("eier in freilandhaltung", "eier")]
    [InlineData("mozzarella in stücke gerissen", "mozzarella")]
    [InlineData("quark im becher", "quark")]
    [InlineData("quark in einem grossen becher", "quark")]
    [InlineData("reis im kochbeutel", "reis")]
    [InlineData("kichererbsen im schraubglas", "kichererbsen")]
    [InlineData("milch in pet-flaschen", "milch")]
    public void Parts_LeaveOutPacksCutsAndGrades(string canonical, string food) =>
        Assert.Equal([food], FoodInMedium.Parts(canonical));

    [Theory]
    [InlineData("tomaten")]
    [InlineData("ingwer")] // "in" inside a word
    [InlineData("in öl eingelegte tomaten")] // the medium describes the food after it
    [InlineData("frische in öl mit knoblauch eingelegte tomaten")]
    [InlineData("frische in scheiben geschnittene champignons")]
    [InlineData("frische in feine scheiben geschnittene champignons")]
    [InlineData("tomaten in 2")]
    public void Parts_KeepOtherNamesWhole(string canonical) =>
        Assert.Empty(FoodInMedium.Parts(canonical));

    [Theory]
    [InlineData("tomaten in olivenöl", ToleranceClass.Avoid)]
    [InlineData("rohschinken in butter", ToleranceClass.Avoid)]
    [InlineData("tomaten in aufgelöster butter", ToleranceClass.Avoid)]
    [InlineData("rohschinken in butter mit gehackter petersilie", ToleranceClass.Avoid)]
    [InlineData("tomaten in olivenöl mit gehackter petersilie", ToleranceClass.Avoid)]
    [InlineData("tomaten in olivenöl mit gehacktem knoblauch", ToleranceClass.Avoid)]
    [InlineData("lachskonserve in olivenöl", ToleranceClass.Avoid)]
    [InlineData("gurken in öl mit tomaten", ToleranceClass.Avoid)]
    [InlineData("gurken in tomaten", ToleranceClass.Avoid)] // the worse of both, also when it is the medium
    [InlineData("gurken in rotwein", ToleranceClass.Avoid)]
    [InlineData("gurken in rotwein-sirup", ToleranceClass.Avoid)]
    [InlineData("gurken in rotwein aus der flasche", ToleranceClass.Avoid)]
    [InlineData("gurken in tomaten aus der dose", ToleranceClass.Avoid)]
    [InlineData("gurken in tomaten würfeln", ToleranceClass.Avoid)]
    [InlineData("gurken in olivenöl", ToleranceClass.WellTolerated)]
    [InlineData("gurken und tomaten in öl", ToleranceClass.Avoid)]
    [InlineData("tomaten in öl und gurken", ToleranceClass.Avoid)]
    [InlineData("lachs in olivenöl", ToleranceClass.Uncertain)]
    [InlineData("lachs in der dose", ToleranceClass.Avoid)] // canned fish has an entry of its own
    public void Histamine_IsTheWorseOfFoodAndMedium(string canonical, ToleranceClass expected) =>
        Assert.Equal(expected, Kb.LookupProfile(canonical, canonical)?.Histamine.Class);

    [Theory]
    [InlineData("tomaten in olivenöl", KnowledgeGap.None)]
    [InlineData("gurken im glas", KnowledgeGap.None)]
    [InlineData("asant in olivenöl", KnowledgeGap.Unknown)] // a known medium does not make the food known
    [InlineData("gurken in blubber", KnowledgeGap.Unknown)] // nor the other way round
    [InlineData("gurken in blubber aus dem glas", KnowledgeGap.Unknown)]
    [InlineData("gurken in blubber scheiben", KnowledgeGap.Unknown)]
    [InlineData("gurken in öl mit blubber", KnowledgeGap.Unknown)]
    [InlineData("gurken in nativem olivenöl extra", KnowledgeGap.None)]
    [InlineData("gurken in olivenöl abgetropft", KnowledgeGap.None)]
    [InlineData("gurken in feinen streifen", KnowledgeGap.None)]
    [InlineData("gurken in 1 cm dicken scheiben", KnowledgeGap.None)]
    public void Gap_CountsFoodAndMedium(string canonical, KnowledgeGap expected) =>
        Assert.Equal(expected, Kb.GapOf(canonical, canonical));

    [Theory]
    [InlineData("tomaten in öl oder wasser")]
    [InlineData("tomaten in öl oder in wasser")]
    public void SecondMedium_IsNoSwapForTheFood(string canonical)
    {
        var picks = Kb.FindAll(canonical, canonical, CookingContext.Any)
            .Where(s => s.Note == KnowledgeBase.EitherOrNote)
            .Select(s => s.Fixes?.SubstituteKey);

        Assert.Equal(["tomaten in öl", "tomaten in wasser"], picks);
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile("tomaten in wasser", string.Empty)?.Histamine.Class);
    }

    [Theory]
    [InlineData(new[] { "butter in stückchen", "öl" }, new[] { "butter in stückchen", "öl" })]
    [InlineData(new[] { "speck in würfeln", "rapsöl" }, new[] { "speck in würfeln", "rapsöl" })]
    [InlineData(new[] { "speck in würfeln", "in öl eingelegte tomaten" }, new[] { "speck in würfeln", "in öl eingelegte tomaten" })]
    [InlineData(new[] { "in öl eingelegte tomaten", "wasser" }, new[] { "in öl eingelegte tomaten", "wasser" })]
    [InlineData(new[] { "thunfisch im eigenen saft", "öl" }, new[] { "thunfisch im eigenen saft", "thunfisch in öl" })]
    [InlineData(new[] { "thunfisch in öl eingelegt", "wasser" }, new[] { "thunfisch in öl eingelegt", "thunfisch in wasser" })]
    [InlineData(new[] { "mais im glas", "dose" }, new[] { "mais im glas", "mais in dose" })]
    [InlineData(new[] { "bohnen im glas", "in der dose" }, new[] { "bohnen im glas", "bohnen in der dose" })]
    [InlineData(new[] { "mais in der dose", "tiefgekühlt" }, new[] { "mais in der dose", "tiefgekühlte mais" })]
    [InlineData(new[] { "erbsen in der dose", "tk" }, new[] { "erbsen in der dose", "tk erbsen" })]
    [InlineData(new[] { "erbsen in der dose", "frische bohnen" }, new[] { "erbsen in der dose", "frische bohnen" })]
    [InlineData(new[] { "thunfisch in öl", "lachs in öl" }, new[] { "thunfisch in öl", "lachs in öl" })]
    [InlineData(new[] { "thunfisch in öl", "kichererbsen in wasser" }, new[] { "thunfisch in öl", "kichererbsen in wasser" })]
    [InlineData(new[] { "getrocknete tomaten in öl", "artischocken in öl" }, new[] { "getrocknete tomaten in öl", "artischocken in öl" })]
    [InlineData(new[] { "thunfisch in öl", "thunfisch in wasser" }, new[] { "thunfisch in öl", "thunfisch in wasser" })]
    [InlineData(new[] { "thunfisch in öl", "lachs mit öl" }, new[] { "thunfisch in öl", "lachs mit öl" })]
    [InlineData(new[] { "thunfisch in öl", "wasser aus der dose" }, new[] { "thunfisch in öl", "thunfisch in wasser aus der dose" })]
    [InlineData(new[] { "thunfisch in öl", "wasser im glas" }, new[] { "thunfisch in öl", "thunfisch in wasser im glas" })]
    [InlineData(new[] { "karotten in scheiben", "feinen streifen" }, new[] { "karotten in scheiben", "karotten in feinen streifen" })]
    [InlineData(new[] { "zimt in stangen", "pulver" }, new[] { "zimt in stangen", "zimt in pulver" })]
    [InlineData(new[] { "tomaten in stücken", "passiert" }, new[] { "tomaten in stücken", "passierte tomaten" })]
    public void Alternatives_CarryTheFoodOnlyToItsOwnMediumOrState(string[] alternatives, string[] expected) =>
        Assert.Equal(expected, FoodInMedium.Alternatives(alternatives));

    [Theory]
    [InlineData("butter in stückchen oder öl", "öl")]
    [InlineData("rohschinken in würfeln oder rapsöl", "rapsöl")]
    public void OilAfterACut_StaysAChoice(string canonical, string pick) =>
        Assert.Contains(pick, Kb.FindAll(canonical, "", CookingContext.Any).Select(s => s.Fixes?.SubstituteKey));

    [Theory]
    [InlineData("gurken in der dose oder tiefgekühlt")]
    [InlineData("gurken in der dose oder frisch")]
    [InlineData("gurken in der dose oder gekocht")]
    [InlineData("gurken in der dose oder vorgekocht")]
    [InlineData("gurken in der dose oder vorgegart")]
    [InlineData("gurken in stücken oder passiert")]
    [InlineData("gurken in stücken oder püriert")]
    [InlineData("gurken in scheiben oder ungeschält")]
    [InlineData("gurken in scheiben oder gemahlen")]
    [InlineData("gurken in scheiben oder gerieben")]
    [InlineData("gurken in scheiben oder gehackt")]
    [InlineData("gurken in stangen oder pulver")]
    public void StateAfterOder_LeavesNoGap(string canonical) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));

    [Fact]
    public void DriedAfterOder_LeavesTheAllergensOpen() =>
        // Dried food is often sulphited.
        Assert.Equal(KnowledgeGap.Allergens, Kb.GapOf("gurken in der dose oder getrocknet", "Gurken in der Dose oder getrocknet"));

    [Fact]
    public void StateAfterOder_IsShownBehindTheFood()
    {
        var shown = Kb.FindAll("gurken in der dose oder tiefgekühlt", "", CookingContext.Any).Select(s => s.ToDisplay);

        Assert.Contains("Gurken, tiefgekühlt", shown);
    }

    [Fact]
    public void StateTheRecipeNamesFirst_StaysInFront()
    {
        var shown = Kb.FindAll("getrocknete tomaten in öl oder wasser aus dem glas", "", CookingContext.Any).Select(s => s.ToDisplay);

        Assert.Contains("Getrocknete tomaten in wasser aus dem glas", shown);
    }

    [Fact]
    public void AnotherFoodAfterOder_StaysAChoice()
    {
        var picks = Kb.FindAll("tomaten in öl oder gurken", "", CookingContext.Any).Select(s => s.Fixes?.SubstituteKey);

        Assert.Contains("gurken", picks);
    }

    [Fact]
    public void Swaps_ComeFromTheFood_WhenTheMediumIsHarmless()
    {
        var expected = Kb.FindAll("rohschinken", "", CookingContext.Any).Where(s => !s.LabelCheck).Select(s => s.ToDisplay).ToList();

        Assert.NotEmpty(expected);
        Assert.Subset(
            Kb.FindAll("rohschinken in öl", "", CookingContext.Any).Select(s => s.ToDisplay).ToHashSet(),
            expected.ToHashSet());
        Assert.All(Kb.FindAll("rohschinken in öl", "", CookingContext.Any), s => Assert.Equal("rohschinken in öl", s.FromCanonical));
    }

    [Fact]
    public void Swaps_ThatClearHistamine_AreNotOffered_WhenTheMediumKeepsIt() =>
        Assert.DoesNotContain(
            Kb.FindAll("rohschinken in rotwein", "", CookingContext.Any),
            s => s.Fixes is { Histamine: true });

    [Theory]
    [InlineData("300 g Köhler in Öl", "köhler in öl", FoodTraits.Fish)]
    [InlineData("300 g Köhler in Streifen", "köhler in streifen", FoodTraits.Fish)]
    [InlineData("300 g Köhler in Salzwasser", "köhler in salzwasser", FoodTraits.Fish)]
    [InlineData("500 g gemischtes Gemüse in kleinen Würfeln", "gemischtes gemüse in kleinen würfeln", FoodTraits.Celery | FoodTraits.Soy)]
    [InlineData("500 g Wurzelgemüse in Streifen", "wurzelgemüse in streifen", FoodTraits.Celery)]
    [InlineData("12 Schnecken in Öl", "schnecken in öl", FoodTraits.Molluscs)]
    [InlineData("12 Schnecken im Glas", "schnecken im glas", FoodTraits.Molluscs)]
    [InlineData("600 g Filet in Streifen", "filet in streifen", FoodTraits.Meat | FoodTraits.Fish)]
    [InlineData("1 Zunge in Salzwasser", "zunge in salzwasser", FoodTraits.Meat)]
    [InlineData("600 g Wild in Rotwein", "wild in rotwein", FoodTraits.Meat | FoodTraits.Alcohol)]
    [InlineData("3 EL Essig in Wasser", "essig in wasser", FoodTraits.Sulphites)]
    [InlineData("4 Schnitzel in veganer Sauce", "schnitzel in veganer sauce", FoodTraits.Meat)] // only the sauce is vegan
    public void Traits_OfTheFoodInFront_AreInTheLine(string raw, string canonical, FoodTraits expected)
    {
        var profile = Kb.LookupProfile(canonical, raw);

        Assert.Equal(expected, expected & ((profile?.Contains | profile?.MayContain) ?? FoodTraits.None));
    }

    [Theory]
    [InlineData("Gemüse in Streifen ohne Sellerie", "gemüse in streifen ohne sellerie", FoodTraits.Celery)]
    [InlineData("Gemüse in Streifen (ohne Sellerie)", "gemüse in streifen", FoodTraits.Celery)]
    [InlineData("Wurst in Scheiben (vegan)", "wurst in scheiben", FoodTraits.Meat)]
    [InlineData("vegane Wurst in Öl", "vegane wurst in öl", FoodTraits.Meat)]
    [InlineData("Filet in Streifen (Rind)", "filet in streifen", FoodTraits.Fish)]
    [InlineData("Filet in Streifen vom Rind", "filet in streifen vom rind", FoodTraits.Fish | FoodTraits.Pork)]
    [InlineData("Hackfleisch in Stücken vom Rind", "hackfleisch in stücken vom rind", FoodTraits.Pork)]
    public void Traits_TheLineRulesOut_StayOut(string raw, string canonical, FoodTraits excluded)
    {
        var profile = Kb.LookupProfile(canonical, raw);

        Assert.Equal(FoodTraits.None, excluded & ((profile?.Contains | profile?.MayContain) ?? FoodTraits.None));
    }

    [Theory]
    [InlineData("1 Mozzarella in Lake (laktosefrei)", "mozzarella in lake")]
    [InlineData("200 ml Milch in der Flasche (laktosefrei)", "milch in der flasche")]
    [InlineData("200 g Joghurt im Glas (laktosefrei)", "joghurt im glas")]
    [InlineData("100 g Butter in Flöckchen (laktosefrei)", "butter in flöckchen")]
    [InlineData("100 g Butter (laktosefrei) in Flöckchen", "butter in flöckchen")]
    [InlineData("200 g Feta in Lake, laktosefrei", "feta in lake")]
    [InlineData("200 g Käse in Streifen (vegan)", "käse in streifen")]
    [InlineData("200 g Butter (vegan) in Stückchen", "butter in stückchen")]
    public void Lactose_TheLineRulesOut_StaysOut(string raw, string canonical)
    {
        var kb = KnowledgeBase.Create(TestSighi.Load());

        Assert.NotEqual(LactoseLoad.None, kb.LookupProfile(canonical, canonical)?.Lactose.Load);
        Assert.Equal(LactoseLoad.None, kb.LookupProfile(canonical, raw)?.Lactose.Load);
    }

    [Theory]
    [InlineData("500 g Nudeln (glutenfrei) in Salzwasser", "nudeln in salzwasser", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("200 g Käse (vegan) in Streifen", "käse in streifen", FoodTraits.Milk)]
    [InlineData("200 g Butter (vegan) in Stückchen", "butter in stückchen", FoodTraits.Milk)]
    [InlineData("Schnitzel (vegan) in Streifen", "schnitzel in streifen", FoodTraits.Meat)]
    [InlineData("Filet (Rind) in Streifen", "filet in streifen", FoodTraits.Fish | FoodTraits.Pork)]
    public void NoteInFrontOfIn_HoldsForItsFood(string raw, string canonical, FoodTraits excluded)
    {
        var profile = Kb.LookupProfile(canonical, raw);

        Assert.Equal(FoodTraits.None, excluded & ((profile?.Contains | profile?.MayContain) ?? FoodTraits.None));
    }

    [Fact]
    public void NoteOfTheFood_DoesNotClearItsMedium()
    {
        var kb = KnowledgeBase.Create(TestSighi.Load());
        var profile = kb.LookupProfile("schnitzel in butter", "Schnitzel (vegan) in Butter");

        Assert.Equal(FoodTraits.Milk, profile!.Contains & (FoodTraits.Milk | FoodTraits.Meat));
        Assert.Equal(LactoseLoad.Low, profile.Lactose.Load);
    }

    [Theory]
    [InlineData("nudeln in sauce", "Nudeln (glutenfrei) in Sauce", " (glutenfrei), ", ", ")]
    [InlineData("nudeln in sauce", "100 g (glutenfreie) Nudeln in Sauce (vegan)", " (glutenfreie),  (vegan)", ",  (vegan)")]
    [InlineData("nudeln in sauce", "Nudeln (in Bio-Qualität) in Sauce", " (in Bio-Qualität), ", ", ")]
    [InlineData("nudeln in veganer sauce", "Nudeln in veganer Soße", "", "")] // a word is missing: nothing is read
    [InlineData("nudeln in sauce", "", "", "")]
    public void Notes_BelongToTheFoodTheyFollow(string canonical, string raw, string food, string medium) =>
        Assert.Equal([food, medium], FoodNotes.Of(canonical, raw, FoodInMedium.Parts(canonical)));

    /// <summary>Ingest writes the joining words as "und" and drops a later amount.</summary>
    [Theory]
    [InlineData("Nudeln (glutenfrei) in Salzwasser + Lachs", " (glutenfrei), ", ", ")]
    [InlineData("Nudeln (glutenfrei) in Salzwasser sowie Lachs", " (glutenfrei), ", ", ")]
    [InlineData("Nudeln (glutenfrei) in Salzwasser und Lachs", " (glutenfrei), ", ", ")]
    [InlineData("Nudeln (glutenfrei) in Salzwasser, Lachs", " (glutenfrei), ", ", ")]
    [InlineData("Nudeln in Salzwasser + 1 Pck. (glutenfrei) Lachs", ", ", " (glutenfrei), ")]
    public void Notes_StayWithTheirFoodWhateverJoinsTheLine(string raw, string first, string last)
    {
        var notes = FoodNotes.Of("nudeln in salzwasser und lachs", raw, ["nudeln", "salzwasser", "lachs"]);

        Assert.Equal([first, ", ", last], notes);
    }

    /// <summary>Behind an "ohne" ingest writes the joining word as "mit".</summary>
    [Theory]
    [InlineData("Brot ohne Hefe + 1 Pck. (glutenfrei) Nudeln")]
    [InlineData("Brot ohne Hefe sowie 1 Pck. (glutenfrei) Nudeln")]
    [InlineData("Brot ohne Hefe mit (glutenfrei) Nudeln")]
    public void Notes_StayWithTheFoodBehindAnExclusion(string raw) =>
        Assert.Equal([", ", " (glutenfrei), "], FoodNotes.Of("brot ohne hefe mit nudeln", raw, ["brot", "nudeln"]));

    [Theory]
    [InlineData("nudeln in salzwasser und lachs", "Nudeln (glutenfrei) in Salzwasser + Lachs", false)]
    [InlineData("nudeln in salzwasser und tofu", "Nudeln in Salzwasser + 1 Pck. (glutenfrei) Tofu", true)]
    public void GlutenFreeNote_ClearsOnlyItsOwnFood(string canonical, string raw, bool hasGluten)
    {
        var traits = KnowledgeBase.Create(TestSighi.Load()).LookupProfile(canonical, raw)!.Contains;

        Assert.Equal(hasGluten, traits.HasFlag(FoodTraits.Gluten));
    }

    [Theory]
    [InlineData("zwiebeln in öl eingelegt")]
    [InlineData("paprika in öl eingelegt")]
    public void PickledInAMedium_LeavesTheHistamineOpen(string canonical)
    {
        var kb = KnowledgeBase.Create(TestSighi.Load());

        Assert.True(kb.GapOf(canonical, canonical) is KnowledgeGap.Histamine or KnowledgeGap.Unknown);
    }

    [Theory]
    [InlineData("gurken in öl eingelegt", true)]
    [InlineData("gurken in öl", false)]
    [InlineData("eingelegte gurken in öl", false)] // the name says it
    [InlineData("in öl eingelegt", false)]
    public void IsPickled_SeesTheWordBehindTheMedium(string canonical, bool expected) =>
        Assert.Equal(expected, FoodInMedium.IsPickled(canonical));

    private static readonly string[] CheckedMedia = ["in öl", "in salzwasser", "in feinen streifen"];

    /// <summary>
    /// An entry for a bare name answers for the food in front of "in", so the line must carry what
    /// the entry says, or stay unchecked.
    /// </summary>
    [Fact]
    public void EveryBareNameEntry_KeepsItsTraitsOrTheGap_InAMedium()
    {
        var traits = TraitMatcher.LoadEmbedded();
        var names = traits.Entries.Where(e => e.Mode == TraitMatchMode.Name).Select(e => e.Key).Distinct().ToList();
        var lost =
            from name in names
            from medium in CheckedMedia
            let line = $"{name} {medium}"
            where Kb.GapOf(line, line) is not (KnowledgeGap.Allergens or KnowledgeGap.Unknown)
            let alone = traits.Match(name)
            let profile = Kb.LookupProfile(line, line)
            where (alone.Contains & ~(profile?.Contains ?? FoodTraits.None)) != FoodTraits.None
                || (alone.MayContain & ~((profile?.Contains | profile?.MayContain) ?? FoodTraits.None)) != FoodTraits.None
            select line;

        Assert.NotEmpty(names);
        Assert.Empty(lost);
    }

    [Fact]
    public void FishNamedBehindTheCut_IsRatedAsFish()
    {
        var kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(
            """[{ "name": "Frischfisch", "canonical_name": "frischfisch ladenregal", "category": "Fish", "class": "Uncertain", "mechanisms": [], "freshness_dependent": true }]""",
            "[]"));

        Assert.Equal(ToleranceClass.Uncertain, kb.LookupProfile("filet in streifen", "Filet in Streifen (Lachs)")?.Histamine.Class);
    }

    [Fact]
    public void FishRatedByHowItIsKept_StillRatesItsMedium()
    {
        const string entries = """
            [
              { "name": "Tomate", "canonical_name": "tomate", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
              { "name": "Gesalzene Fische", "canonical_name": "gesalzene fische", "category": "Fish", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
              { "name": "Fischkonserven", "canonical_name": "fischkonserven", "category": "Fish", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false }
            ]
            """;
        var kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(entries, "[]"));

        Assert.Equal(ToleranceClass.Uncertain, kb.LookupProfile("matjes", "")?.Histamine.Class);
        Assert.Equal(ToleranceClass.Avoid, kb.LookupProfile("matjes in tomaten", "")?.Histamine.Class);
        Assert.Equal(ToleranceClass.Avoid, kb.LookupProfile("matjes in der dose", "")?.Histamine.Class); // the can counts, not the name
        Assert.Equal(KnowledgeGap.Unknown, kb.GapOf("matjes in blubber", "matjes in blubber"));
    }

    [Theory]
    [InlineData("tomaten in olivenöl extra vergine oder wasser", "wasser")]
    [InlineData("tomaten in nativem olivenöl extra oder wasser", "wasser")]
    [InlineData("tomaten in wasser oder olivenöl extra vergine", "olivenöl extra vergine")]
    public void SecondMedium_IsNoSwap_AlsoWithTheGradeOfAnOil(string canonical, string medium)
    {
        var picks = Kb.FindAll(canonical, canonical, CookingContext.Any)
            .Where(s => s.Note == KnowledgeBase.EitherOrNote)
            .Select(s => s.Fixes?.SubstituteKey).ToList();

        Assert.NotEmpty(picks);
        Assert.DoesNotContain(medium, picks);
    }

    [Theory]
    [InlineData("salami in rotwein")]
    [InlineData("speck in rotwein")]
    [InlineData("sauerkraut in weisswein")]
    public void SwapOfOneFood_DoesNotClearTheHistamineOfTheOther(string canonical)
    {
        var kb = KnowledgeBase.Create(TestSighi.Load());
        if (kb.GapOf(canonical, canonical) != KnowledgeGap.None)
        {
            Assert.False(TestSighi.HasFullList); // the demo list does not know every food here
            return;
        }

        Assert.DoesNotContain(kb.FindAll(canonical, canonical, CookingContext.Any), s => s.Fixes is { Histamine: true });
    }

    [Theory]
    [InlineData("rohschinken in schweineschmalz")]
    [InlineData("speck in schweineschmalz")]
    [InlineData("salami in schweineschmalz")]
    public void SwapOfTheFood_LeavesThePorkOfItsFat(string canonical)
    {
        // The lard has no load on its own, so the swaps of the food are offered, but they do not settle the pork.
        var kb = KnowledgeBase.Create(TestSighi.Load());

        Assert.DoesNotContain(
            kb.FindAll(canonical, canonical, CookingContext.Any),
            s => !s.LabelCheck && s.Fixes is { } f && (f.Traits & (FoodTraits.Pork | FoodTraits.MammalMeat)) != FoodTraits.None);
    }

    [Fact]
    public void SwapOfOneFood_DoesNotClearTheTraitsOfTheOther()
    {
        // The ham can go, the bacon it lies in stays.
        Assert.Contains(Kb.FindAll("rohschinken", "", CookingContext.Any), s => s.Fixes?.Traits.HasFlag(FoodTraits.Pork) == true);
        Assert.DoesNotContain(
            Kb.FindAll("rohschinken in schweinefleisch", "", CookingContext.Any),
            s => !s.LabelCheck && s.Fixes?.Traits.HasFlag(FoodTraits.Pork) == true);
    }
}
