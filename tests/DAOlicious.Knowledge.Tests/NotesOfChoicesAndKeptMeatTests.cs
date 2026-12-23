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

        Assert.Equal(FoodTraits.Celery | FoodTraits.BirchPollenFoods | FoodTraits.MugwortPollenFoods, PickOf(Raw, Canonical, "Gurken"));
        Assert.Equal(FoodTraits.None, PickOf(Raw, Canonical, "Zucchini"));
    }

    [Fact]
    public void NoteBehindAComma_CountsForEveryPick() =>
        Assert.True(PickOf("Gurken oder Zucchini, mit Sellerie", "gurken oder zucchini", "Gurken").HasFlag(FoodTraits.Celery));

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
