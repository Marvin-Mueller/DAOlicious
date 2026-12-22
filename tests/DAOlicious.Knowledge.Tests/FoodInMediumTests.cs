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
    [InlineData("speisestärke in milch angerührt", new[] { "speisestärke", "milch" })]
    [InlineData("fisch in würzigem sud", new[] { "fisch", "würzigem sud" })]
    public void Parts_AreTheFoodAndWhatItLiesIn(string canonical, string[] expected) =>
        Assert.Equal(expected, FoodInMedium.Parts(canonical));

    [Theory]
    [InlineData("kichererbsen im glas", "kichererbsen")]
    [InlineData("mais in der dose", "mais")]
    [InlineData("feta in salzlake", "feta")]
    [InlineData("ananas im eigenen saft", "ananas")]
    [InlineData("karotten in feine würfel geschnitten", "karotten")]
    [InlineData("eier in grösse m", "eier")]
    [InlineData("milch in bio-qualität", "milch")]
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
    public void Parts_LeaveOutPacksCutsAndGrades(string canonical, string food) =>
        Assert.Equal([food], FoodInMedium.Parts(canonical));

    [Theory]
    [InlineData("tomaten")]
    [InlineData("ingwer")] // "in" inside a word
    [InlineData("in öl eingelegte tomaten")] // the medium describes the food after it
    [InlineData("frische in scheiben geschnittene champignons")]
    [InlineData("tomaten in 2")]
    public void Parts_KeepOtherNamesWhole(string canonical) =>
        Assert.Empty(FoodInMedium.Parts(canonical));

    [Theory]
    [InlineData("tomaten in olivenöl", ToleranceClass.Avoid)]
    [InlineData("rohschinken in butter", ToleranceClass.Avoid)]
    [InlineData("gurken in tomaten", ToleranceClass.Avoid)] // the worse of both, also when it is the medium
    [InlineData("gurken in rotwein", ToleranceClass.Avoid)]
    [InlineData("gurken in rotwein-sirup", ToleranceClass.Avoid)]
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
    [InlineData(new[] { "mais in der dose", "tiefgekühlt" }, new[] { "mais in der dose", "tiefgekühlte mais" })]
    [InlineData(new[] { "erbsen in der dose", "tk" }, new[] { "erbsen in der dose", "tk erbsen" })]
    [InlineData(new[] { "erbsen in der dose", "frische bohnen" }, new[] { "erbsen in der dose", "frische bohnen" })]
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
    [InlineData("gurken in der dose oder getrocknet")]
    public void StateAfterOder_LeavesNoGap(string canonical) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));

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
}
