using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// E numbers and their names (e-numbers.json): a label line in either spelling ("e330" or
/// "citronensäure") finds the same entry in every list.
/// </summary>
public class ENumbersTests
{
    private const string SighiFixture = """
        [
          { "name": "Glutamat", "canonical_name": "mononatriumglutamat", "category": "General", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings(SighiFixture, "[]"));

    [Theory]
    [InlineData("e330", "citronensäure")]
    [InlineData("E322", "lecithin")]
    [InlineData(" e1422 ", "modifizierte stärke")]
    [InlineData("e150d", "ammonsulfit-zuckerkulör")]
    public void Resolve_NamesTheAdditive(string code, string name) =>
        Assert.Equal(name, ENumbers.Embedded.Resolve(code));

    [Theory]
    [InlineData("zucker")]
    [InlineData("e9999")] // an E number the table does not know
    [InlineData("e 330")] // not the canonical spelling of ingest
    public void Resolve_LeavesOtherNamesAsTheyAre(string name) =>
        Assert.Equal(name, ENumbers.Embedded.Resolve(name));

    [Theory]
    [InlineData("e420", "E 420", FoodTraits.Sorbitol)] // sorbitol by its number
    [InlineData("e421", "E 421", FoodTraits.Mannitol)]
    [InlineData("e220", "E 220", FoodTraits.Sulphites)] // the sulphites E 220-228, the EU allergen
    [InlineData("e223", "Antioxidationsmittel E 223", FoodTraits.Sulphites)]
    [InlineData("e228", "E 228", FoodTraits.Sulphites)]
    [InlineData("e953", "E 953", FoodTraits.Sorbitol)] // polyols on the sorbitol axis
    [InlineData("e965", "E 965", FoodTraits.Sorbitol)]
    [InlineData("e966", "E 966", FoodTraits.Sorbitol)]
    [InlineData("e967", "E 967", FoodTraits.Sorbitol)]
    public void ENumber_TakesTheTraitsOfItsName(string code, string raw, FoodTraits trait)
    {
        var byNumber = Kb.LookupProfile(code, raw);
        var byName = Kb.LookupProfile(ENumbers.Embedded.Resolve(code));

        Assert.NotNull(byNumber);
        Assert.True(byNumber.Contains.HasFlag(trait));
        Assert.Equal(byName, byNumber);
    }

    [Fact]
    public void EverySulphiteNumber_CarriesTheAllergen()
    {
        string[] codes = ["e220", "e221", "e222", "e223", "e224", "e226", "e227", "e228"];

        Assert.All(codes, code => Assert.True(
            Kb.LookupProfile(code, code)?.Contains.HasFlag(FoodTraits.Sulphites),
            $"{code} ({ENumbers.Embedded.Resolve(code)}) should contain sulphites"));
    }

    [Fact]
    public void Lecithin_ByItsNumber_MayContainSoy_WithTheSourceOpen()
    {
        var profile = Kb.LookupProfile("e322", "E 322");

        Assert.NotNull(profile);
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Soy));
        Assert.False(profile.Contains.HasFlag(FoodTraits.Soy));
    }

    [Fact]
    public void ENumber_FindsTheHistamineEntryOfItsName()
    {
        var profile = Kb.LookupProfile("e621", "Geschmacksverstärker E 621");

        Assert.NotNull(profile);
        Assert.Equal(ToleranceClass.Avoid, profile.Histamine.Class);
    }

    [Theory]
    [InlineData("e300", "E 300")] // ascorbic acid
    [InlineData("e290", "E 290")] // carbon dioxide
    [InlineData("e500", "E 500")] // sodium carbonate
    [InlineData("e1442", "E 1442")] // a modified starch
    public void NeutralAdditive_ByItsNumber_IsNoGap(string code, string raw) =>
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(code, raw));

    [Fact]
    public void UnknownAdditive_StaysAGap_UnderItsReadableName()
    {
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf("e330", "Säuerungsmittel E 330"));
        Assert.Equal("Citronensäure", Kb.DisplayName("e330"));
    }

    [Fact]
    public void Substitutes_OfTheName_StayOnTheLineOfTheNumber()
    {
        var byName = Kb.FindAll("lecithin", "Lecithin", CookingContext.Any);
        var byNumber = Kb.FindAll("e322", "E 322", CookingContext.Any);

        Assert.Equal(byName.Select(s => s.ToDisplay), byNumber.Select(s => s.ToDisplay));
        Assert.All(byNumber, s => Assert.Equal("e322", s.FromCanonical));
    }

    [Fact]
    public void Table_NamesNoENumberTwice_AndNoListKeepsAnENumberOfItsOwn()
    {
        // The table is the one place for E numbers: a neutral entry "e300" next to
        // "ascorbinsäure" would be a second spelling to keep in step.
        Assert.True(ENumbers.Embedded.Names.Count > 50);
        Assert.DoesNotContain(NeutralFoods.Embedded.Names, ENumbers.Embedded.Names.ContainsKey);
        _ = Assert.Throws<InvalidOperationException>(() => ENumbers.LoadFromJson(
            """{"aliases": [{"code": "e330", "name": "citronensäure"}, {"code": "e330", "name": "zitronensäure"}]}"""));
        _ = Assert.Throws<InvalidOperationException>(() => ENumbers.LoadFromJson(
            """{"aliases": [{"code": "E 330", "name": "citronensäure"}]}"""));
    }

    [Fact]
    public void Names_PickUpNoMilkOrGlutenByAccident()
    {
        // "Milchsäure" and "Lactit" carry neither milk protein nor lactose; "Zuckerkulör" no gluten.
        var traits = TraitMatcher.LoadEmbedded();
        var wrong = ENumbers.Embedded.Names.Values
            .Where(name => traits.Match(name, name) is var m
                && ((m.Contains | m.MayContain) & (FoodTraits.Milk | FoodTraits.Gluten | FoodTraits.Egg | FoodTraits.Fish)) != FoodTraits.None)
            .ToList();

        Assert.Empty(wrong);
    }
}
