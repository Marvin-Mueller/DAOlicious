using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// A note in brackets keeps its allergen next to an "oder" ("Essiggurken (mit Sellerie) oder Tomaten") and does not
/// cut one kept meat in two ("gehacktes (mageres) Rindfleisch"); foods in front of a kept meat keep their histamine.
/// </summary>
public class NotesOfChoicesAndKeptMeatTests
{
    private const string SighiFixture = """
        [
          { "name": "Tomate", "canonical_name": "tomate", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Gurke", "canonical_name": "gurke", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Essiggurke", "canonical_name": "essiggurke", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Apfel", "canonical_name": "apfel", "category": "FruitsNutsSeeds", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Zucchini", "canonical_name": "zucchini", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Milch", "canonical_name": "milch", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Rindfleisch (frisch)", "canonical_name": "rindfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Geflügelfleisch (frisch)", "canonical_name": "geflügelfleisch frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Hackfleisch", "canonical_name": "hackfleisch vorverpackt", "category": "MeatEggs", "class": "Uncertain", "mechanisms": [], "freshness_dependent": true },
          { "name": "Mariniertes Fleisch", "canonical_name": "mariniertes fleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings(SighiFixture, "[]"));

    private static readonly RecipeScorer Scorer = new(Kb, Kb);

    private static FlaggedIngredient FlagFor(string raw, string canonical) =>
        Assert.Single(Scorer.CollectFlags([new RecipeIngredient(raw, canonical, null, StructuralRole.Supporting, CookingContext.Any)]));

    private static HashSet<string> SwapsOf(FlaggedIngredient flag) => [.. flag.Alternatives!.Select(s => s.ToDisplay)];

    private static FoodTraits PickOf(string raw, string canonical, string pick) =>
        FlagFor(raw, canonical).Alternatives!.Single(s => s.ToDisplay == pick).Remaining?.Contains ?? FoodTraits.None;

    [Theory]
    [InlineData("Gurken aus dem Glas (mit Sellerie) oder Tomaten", "gurken aus dem glas oder tomaten")]
    [InlineData("Essiggurken (mit Sellerie) oder Tomaten", "essiggurken oder tomaten")]
    [InlineData("Essiggurken (mit Sellerie)/Tomaten", "essiggurke oder tomate")]
    [InlineData("Essiggurken (mit Sellerie) bzw. Tomaten", "essiggurke oder tomate")]
    [InlineData("Tomaten oder Essiggurken (mit Sellerie)", "tomaten oder essiggurken")]
    [InlineData("Tomaten oder Essiggurken, mit Sellerie", "tomaten oder essiggurken")]
    [InlineData("(mit Sellerie) Essiggurken oder Tomaten", "essiggurken oder tomaten")]
    [InlineData("Tomaten (mit Sellerie) in Öl oder frisch", "tomaten in öl oder frisch")] // the second one is not in the line
    public void NoteNextToOder_KeepsItsAllergen(string raw, string canonical) =>
        Assert.True(Kb.LookupProfile(canonical, raw)!.Contains.HasFlag(FoodTraits.Celery));

    [Fact]
    public void Pick_KeepsTheNoteOfItsOwnAlternativeOnly()
    {
        const string Raw = "Gurken (mit Sellerie) oder Zucchini";
        const string Canonical = "gurken oder zucchini";

        Assert.Equal(FoodTraits.Celery | FoodTraits.BirchPollenFoods | FoodTraits.MugwortPollenFoods | FoodTraits.RagweedPollenFoods, PickOf(Raw, Canonical, "Gurken"));
        Assert.Equal(FoodTraits.RagweedPollenFoods, PickOf(Raw, Canonical, "Zucchini"));
    }

    [Theory]
    [InlineData("Zucchini (oder 1 Dose Mais) und Gurken", "zucchini und gurken oder mais", "Mais")]
    [InlineData("Zucchini (oder 1 Dose Mais) + Gurken", "zucchini und gurken oder mais", "Mais")]
    [InlineData("Zucchini (oder Mais (Dose)) und Gurken", "zucchini und gurken oder mais", "Mais")]
    [InlineData("Zucchini (oder Milch oder 1 Dose Mais) und Gurken", "zucchini und gurken oder milch oder mais", "Mais")]
    public void ChoiceInsideAnUndLine_KeepsWhatItsOwnTextSays(string raw, string canonical, string pick)
    {
        Assert.True(FlagFor(raw, canonical).Contains.HasFlag(FoodTraits.Nickel));
        Assert.True(PickOf(raw, canonical, pick).HasFlag(FoodTraits.Nickel));
        Assert.False(PickOf(raw, canonical, "Zucchini und gurken").HasFlag(FoodTraits.Nickel));
    }

    [Theory]
    [InlineData("Zucchini (oder Mais) und Gurken, mit Sellerie", "zucchini und gurken oder mais", FoodTraits.Celery)]
    [InlineData("Zucchini (oder Mais) und Gurken (mit Sellerie)", "zucchini und gurken oder mais", FoodTraits.Celery)]
    [InlineData("Gurken (mit Sellerie) und Zucchini (oder Mais) und Reis", "gurken und zucchini und reis oder mais", FoodTraits.Celery)]
    [InlineData("Zucchini (oder Mais) und 1 Dose Gurken", "zucchini und gurken oder mais", FoodTraits.Nickel)]
    public void ChoiceInsideAnUndLine_KeepsTheNotesOfTheFoodsThatStay(string raw, string canonical, FoodTraits noted) =>
        Assert.True(PickOf(raw, canonical, "Mais").HasFlag(noted));

    [Fact]
    public void ChoiceInsideAnUndLine_LeavesTheNoteOfTheReplacedFood() =>
        Assert.False(PickOf("Gurken (mit Sellerie) (oder Mais) und Zucchini", "gurken und zucchini oder mais", "Mais").HasFlag(FoodTraits.Celery));

    [Fact]
    public void ChoiceInsideAnUndLine_NoteThatFreesAnotherFood_LeavesThePickItsLactose() =>
        Assert.Equal(
            LactoseLoad.High,
            FlagFor("Zucchini (oder Milch) und Gurken (laktosefrei)", "zucchini und gurken oder milch")
                .Alternatives!.Single(s => s.ToDisplay == "Milch").Remaining!.Lactose);

    [Theory]
    [InlineData("wahlweise")]
    [InlineData("ersatzweise")]
    [InlineData("beziehungsweise")]
    [InlineData("oder wahlweise")]
    public void WordForAChoice_StartsThePieceOfTheNextFood(string joiner)
    {
        var raw = $"Zucchini ({joiner} 1 Dose Mais)";

        Assert.True(PickOf(raw, "zucchini oder mais", "Mais").HasFlag(FoodTraits.Nickel));
        Assert.False(PickOf(raw, "zucchini oder mais", "Zucchini").HasFlag(FoodTraits.Nickel));
    }

    /// <summary>The parser writes every one of these joiners as "und".</summary>
    [Theory]
    [InlineData("Reis oder eine Dose Mais und Gurken")]
    [InlineData("Reis oder eine Dose Mais + Gurken")]
    [InlineData("Reis oder zwei Dosen Mais plus 100 g Gurken")]
    [InlineData("Reis bzw. 1 Dose Mais sowie Gurken")]
    [InlineData("Reis / 1 Dose à 400 g Mais + Gurken")]
    [InlineData("Reis oder eine Dose Mais, Gurken")]
    public void ChoiceOfFoodsJoinedAnyWay_KeepsItsCan(string raw)
    {
        const string canonical = "reis oder mais und gurken";

        Assert.True(FlagFor(raw, canonical).Contains.HasFlag(FoodTraits.Nickel));
        Assert.True(PickOf(raw, canonical, "Mais und gurken").HasFlag(FoodTraits.Nickel));
        Assert.False(PickOf(raw, canonical, "Reis").HasFlag(FoodTraits.Nickel));
    }

    /// <summary>The parser writes these as "mit".</summary>
    [Theory]
    [InlineData("mit")]
    [InlineData("samt")]
    [InlineData("nebst")]
    [InlineData("inkl.")]
    public void ChoiceOfAFoodWithAnother_KeepsItsCan(string joiner) =>
        Assert.True(FlagFor($"Reis oder eine Dose Mais {joiner} Gurken", "reis oder mais mit gurken").Contains.HasFlag(FoodTraits.Nickel));

    [Fact]
    public void ChoiceInsideAnUndLine_WithAnUnfoundFood_CountsEveryNote() =>
        Assert.True(FlagFor("Zucchini (oder Zuckermais, Dose) und Gurken", "zucchini und gurken oder mais").Contains.HasFlag(FoodTraits.Nickel));

    [Fact]
    public void NoteBehindAComma_CountsForEveryPick() =>
        Assert.True(PickOf("Gurken oder Zucchini, mit Sellerie", "gurken oder zucchini", "Gurken").HasFlag(FoodTraits.Celery));

    [Theory]
    [InlineData("1/2 Essiggurke, mit Sellerie, oder Tomaten", "essiggurke oder tomate", "Essiggurke", "Tomate")] // the slash joins nothing
    [InlineData("1/2 Glas Essiggurken, mit Sellerie, oder 2 Tomaten", "essiggurke oder tomate", "Essiggurke", "Tomate")]
    [InlineData("Gurken, mit Dill oder Sellerie, oder Tomaten", "gurken oder tomaten", "Gurken", "Tomaten")]
    [InlineData("Gurken (mit Dill oder Sellerie) oder Tomaten", "gurken oder tomaten", "Gurken", "Tomaten")]
    [InlineData("Tomaten oder (mit Sellerie) Essiggurken", "tomaten oder essiggurken", "Essiggurken", "Tomaten")]
    [InlineData("Tomaten/(mit Sellerie) Essiggurken", "tomate oder essiggurke", "Essiggurke", "Tomate")]
    [InlineData("Zucchini oder (mit Sellerie) Gurken", "zucchini oder gurken", "Gurken", "Zucchini")]
    [InlineData("Gurken (mit Sellerie) (oder Zucchini)", "gurken oder zucchini", "Gurken", "Zucchini")]
    [InlineData("Äpfel (mit Sellerie) oder Tomaten", "apfel oder tomate", "Apfel", "Tomate")]
    public void Note_StaysWithItsFoodAlone(string raw, string canonical, string noted, string other)
    {
        Assert.True(PickOf(raw, canonical, noted).HasFlag(FoodTraits.Celery));
        Assert.False(PickOf(raw, canonical, other).HasFlag(FoodTraits.Celery));
    }

    [Theory]
    [InlineData("Gurken (oder Zucchini) mit Sellerie", "gurken oder zucchini")]
    [InlineData("Gurken (oder Zucchini oder Milch) mit Sellerie", "gurken oder zucchini oder milch")]
    public void NoteBehindAnAlternativeInBrackets_CountsForTheFoodInFront(string raw, string canonical) =>
        Assert.True(PickOf(raw, canonical, "Gurken").HasFlag(FoodTraits.Celery));

    [Fact]
    public void OptionalNote_IsOnlyPossible() =>
        Assert.True(FlagFor("Gurken, mit oder ohne Sellerie, oder Tomaten", "gurken oder tomaten")
            .Alternatives!.Single(s => s.ToDisplay == "Gurken").Remaining!.MayContain.HasFlag(FoodTraits.Celery));

    [Theory]
    [InlineData("2 Äpfel, geschält, oder 1 Handvoll Walnüsse", "apfel oder walnuss", FoodTraits.TreeNuts)]
    [InlineData("3 Äpfel, gerieben, oder Milch", "apfel oder milch", FoodTraits.Milk)]
    [InlineData("2 Äpfel, gerieben, oder Sellerie", "apfel oder sellerie", FoodTraits.Celery)]
    [InlineData("3 Boskoop, gerieben, oder Milch", "apfel oder milch", FoodTraits.Milk)] // the line spells the apple differently
    [InlineData("1,5 kg Boskoop oder Milch", "apfel oder milch", FoodTraits.Milk)] // no comma of a note
    [InlineData("3 Boskoop, gerieben, oder Vollmilch", "apfel oder milch", FoodTraits.Milk)]
    public void Pick_CarriesNothingOfTheOtherFood(string raw, string canonical, FoodTraits others)
    {
        Assert.False(PickOf(raw, canonical, "Apfel").HasFlag(others));
        Assert.True(Kb.LookupProfile(canonical, raw)!.Contains.HasFlag(others));
    }

    [Fact]
    public void NoteOfAFoodTheLineSpellsDifferently_CountsForEveryPick() =>
        Assert.True(PickOf("3 Boskoop, mit Zimt oder Sellerie, oder Milch", "apfel oder milch", "Apfel").HasFlag(FoodTraits.Celery));

    [Fact]
    public void Pick_BringsTheLactoseOfItsOwnNote() =>
        Assert.Equal(
            LactoseLoad.Low,
            FlagFor("Gurken (mit Butter) oder Milch", "gurken oder milch").Alternatives!.Single(s => s.ToDisplay == "Gurken").Remaining!.Lactose);

    [Fact]
    public void AlternativeInBrackets_IsNoNoteOfTheOther() =>
        Assert.False(PickOf("Zucchini (oder Milch)", "zucchini oder milch", "Zucchini").HasFlag(FoodTraits.Milk));

    [Theory]
    [InlineData("Gurken oder Milch, laktosefrei")] // may be meant for the milk alone or for nothing at all
    [InlineData("Gurken (laktosefrei) oder Milch")]
    public void NoteThatFrees_TakesNothingAway(string raw) =>
        Assert.Equal(LactoseLoad.High, Kb.LookupProfile("gurken oder milch", raw)!.Lactose.Load);

    [Theory]
    [InlineData("500 g gehacktes (mageres) Rindfleisch", "gehacktes rindfleisch", FoodTraits.None)]
    [InlineData("Pouletbrust (in Milch) mariniert", "pouletbrust mariniert", FoodTraits.Milk)]
    public void NoteInsideOneKeptMeat_KeepsItsSwaps(string raw, string canonical, FoodTraits fromNote)
    {
        var noted = FlagFor(raw, canonical);
        var plain = FlagFor(canonical, canonical);

        Assert.Equal(plain.Contains | fromNote, noted.Contains);
        Assert.Equal(plain.MayContain, noted.MayContain);
        Assert.Superset(SwapsOf(plain), SwapsOf(noted));
        Assert.All(noted.Alternatives!, s => Assert.True(s.LabelCheck || s.Remaining!.Contains.HasFlag(fromNote) || s.ToDisplay.EndsWith("drink", StringComparison.Ordinal)));
    }

    [Fact]
    public void NoteOfTheFoodInFront_StillLeavesTheMeatAndTheMilk() =>
        Assert.Equal(
            FoodTraits.Milk | FoodTraits.Meat,
            Kb.LookupProfile("eingelegte milch + mariniertes pouletbrust", "eingelegte (vegan) Milch + mariniertes Pouletbrust")!.Contains
                & (FoodTraits.Milk | FoodTraits.Meat));

    [Theory]
    [InlineData("nudeln ohne ei und sellerie im glas", true)]
    [InlineData("nudeln ohne ei und sellerie aus dem glas", true)]
    [InlineData("nudeln ohne ei und sellerie", false)] // left out, as before
    public void FoodWithItsOwnPackBehindOhne_IsShown(string canonical, bool isShown) =>
        Assert.Equal(isShown, Kb.LookupProfile(canonical, canonical)!.Contains.HasFlag(FoodTraits.Celery));

    [Theory]
    [InlineData("tomaten + gehacktes rindfleisch")]
    [InlineData("tomaten in milch + gehacktes rindfleisch")]
    [InlineData("tomaten sowie gehacktes rindfleisch")]
    [InlineData("zucchini + tomaten + gehacktes rindfleisch")]
    [InlineData("tomaten + zucchini + gehacktes rindfleisch")]
    [InlineData("tomaten + jackfruit + gehacktes rindfleisch")]
    public void FoodInFrontOfAKeptMeat_KeepsItsHistamine(string canonical)
    {
        var flag = FlagFor(canonical, canonical);

        Assert.Equal(ToleranceClass.Avoid, flag.HistamineClass);
        Assert.All(flag.Alternatives!, s => Assert.Equal(ToleranceClass.Avoid, s.Remaining?.Histamine));
    }

    [Fact]
    public void HarmlessFoodInFrontOfAKeptMeat_ChangesNothing() =>
        Assert.Equal(ToleranceClass.Uncertain, Kb.LookupProfile("zucchini + gehacktes rindfleisch", "Zucchini + gehacktes Rindfleisch")!.Histamine.Class);
}
