using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// "X mit Y" is rated by the stricter food, not by the last word. Small fixture with made-up classes, so the
/// tests run without the full list (ADR 0016) and say nothing about it.
/// </summary>
public class CompanyHistamineTests
{
    private const string SighiFixtureJson = """
        [
          { "name": "Tomate", "canonical_name": "tomate", "category": "Other", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Basilikum", "canonical_name": "basilikum", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Reis", "canonical_name": "reis", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Karotte", "canonical_name": "karotte", "category": "Other", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Kürbis", "canonical_name": "kürbis", "category": "Other", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Joghurt", "canonical_name": "joghurt", "category": "Dairy", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Buchweizen", "canonical_name": "buchweizen", "category": "Other", "class": "Uncertain", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Forelle", "canonical_name": "forelle", "category": "Fish", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Rindfleisch", "canonical_name": "rindfleisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Getrocknetes Fleisch", "canonical_name": "getrocknetes fleisch", "category": "MeatEggs", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Hackfleisch vorverpackt", "canonical_name": "hackfleisch vorverpackt", "category": "MeatEggs", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": true },
          { "name": "Alkohol", "canonical_name": "alkohol", "category": "Other", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Kürbis mit Reis", "canonical_name": "kürbis mit reis", "category": "Other", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(SighiFixtureJson, "[]"));

    private static ToleranceClass? Class(string name, string? raw = null) => Kb.LookupProfile(name, raw ?? name)?.Histamine.Class;

    private static bool IsOpen(string name) => Kb.GapOf(name, name) is KnowledgeGap.Histamine or KnowledgeGap.Unknown;

    [Theory]
    [InlineData("tomaten mit basilikum")]
    [InlineData("basilikum mit tomaten")]
    [InlineData("gehackte tomaten mit basilikum")]
    [InlineData("tomaten getrocknet mit basilikum")]
    [InlineData("tomaten ohne haut mit basilikum")]
    [InlineData("tomaten aus der dose mit basilikum")]
    [InlineData("reis gefüllt mit tomaten")]
    [InlineData("tomaten gefüllt mit reis")]
    [InlineData("gefüllte tomaten mit reis")]
    [InlineData("reis mit tomaten mit basilikum")]
    [InlineData("reis und tomaten mit basilikum")]
    [InlineData("tomaten mit basilikum und reis")]
    [InlineData("tomaten mit basilikum in reis")]
    [InlineData("tomaten mit basilikum oder reis")]
    public void StricterFood_RatesTheLine(string name)
    {
        Assert.Equal(ToleranceClass.Avoid, Class(name));
        Assert.False(IsOpen(name));
    }

    [Fact]
    public void WellToleratedFoods_StayWellTolerated()
    {
        Assert.False(IsOpen("reis mit basilikum"));
        Assert.NotEqual(ToleranceClass.Avoid, Class("reis mit basilikum"));
    }

    /// <summary>A checked neutral food has no histamine entry, but it is no unrated food.</summary>
    [Fact]
    public void NeutralFood_LeavesNoGap() => Assert.False(IsOpen("reis mit wasser"));

    [Fact]
    public void NameTheListHasAsAWhole_IsOneFood() => Assert.Equal(ToleranceClass.WellTolerated, Class("kürbis mit reis"));

    [Theory]
    [InlineData("blubber mit basilikum")]
    [InlineData("basilikum mit blubber")]
    [InlineData("reis mit blubber mit basilikum")]
    [InlineData("blubber in öl mit basilikum")]
    [InlineData("forelle mit blubber")]
    [InlineData("forelle gefüllt mit blubber")]
    [InlineData("rotwein mit blubber")]
    [InlineData("forelle oder blubber mit reis")]
    [InlineData("rotwein oder blubber mit basilikum")]
    [InlineData("blubber oder tomaten mit karotte")]
    [InlineData("blubber oder reis mit basilikum")]
    [InlineData("reis mit blubber oder karotte")]
    [InlineData("reis mit karotte oder blubber")]
    public void UnratedFood_LeavesAGap(string name) => Assert.True(IsOpen(name));

    /// <summary>The warning stands, and so does the gap: the other food could be worse.</summary>
    [Theory]
    [InlineData("blubber mit karotte")]
    [InlineData("karotte mit blubber")]
    public void UnratedFoodNextToAWarning_KeepsBoth(string name)
    {
        Assert.Equal(ToleranceClass.Uncertain, Class(name));
        Assert.True(IsOpen(name));
    }

    /// <summary>A fresh pumpkin makes the carrot next to it no better, so "fresh" must not forgive the line. Next to
    /// tomatoes nothing is forgiven anyway, so there the mark stays as the hint to buy the pumpkin fresh.</summary>
    [Theory]
    [InlineData("kürbis mit karotte", false)]
    [InlineData("kürbis mit basilikum", true)]
    [InlineData("joghurt und kürbis mit basilikum", false)]
    [InlineData("reis und kürbis mit basilikum", true)]
    [InlineData("joghurt oder kürbis mit basilikum", false)]
    [InlineData("reis oder kürbis mit basilikum", true)]
    [InlineData("kürbis mit basilikum und joghurt", false)]
    [InlineData("kürbis mit joghurt und basilikum", false)]
    [InlineData("kürbis mit basilikum mit joghurt", false)]
    [InlineData("joghurt und kürbis", false)]
    [InlineData("joghurt oder kürbis", false)]
    [InlineData("kürbis und tomaten", true)]
    [InlineData("kürbis oder tomaten", true)]
    [InlineData("kürbis mit tomaten", true)]
    public void Freshness_ForgivesOnlyWhenEveryFoodOfTheWorstClassHasIt(string name, bool expected) =>
        Assert.Equal(expected, Kb.LookupProfile(name)?.Histamine.FreshnessDependent);

    /// <summary>The parser joins what stands behind a comma with "und", so the bare verb looks like a food.</summary>
    [Theory]
    [InlineData("verquirlt")]
    [InlineData("vermischt")]
    [InlineData("gut verrührt")]
    [InlineData("bestreut")]
    [InlineData("überbacken")]
    [InlineData("fein gehackt")]
    [InlineData("abgeschmeckt")]
    [InlineData("zerdrückt")]
    [InlineData("püriert")]
    [InlineData("gekocht")]
    [InlineData("zusammen")]
    [InlineData("nicht")]
    [InlineData("erhitzt")]
    [InlineData("erwärmt")]
    [InlineData("mitgekocht")]
    [InlineData("weiterverarbeitet")]
    [InlineData("fertig gemixt")]
    [InlineData("erneut verrührt")]
    [InlineData("miteinander")]
    [InlineData("anschliessend")]
    [InlineData("zimmerwarm")]
    [InlineData("bissfest")]
    [InlineData("nicht mariniert")]
    public void Preparation_IsNoUnratedFood(string word)
    {
        foreach (var name in new[] { $"reis und {word} mit basilikum", $"reis {word} mit basilikum", $"reis mit basilikum {word}" })
        {
            Assert.False(IsOpen(name), name);
            Assert.Equal(ToleranceClass.Avoid, Class(name.Replace("reis", "tomaten", StringComparison.Ordinal)));
        }
    }

    /// <summary>These make another food of it, so the line stays open and the food itself still warns.</summary>
    [Theory]
    [InlineData("mariniert")]
    [InlineData("eingelegt")]
    [InlineData("fermentiert")]
    public void StateThatChangesTheFood_CountsForIt(string state)
    {
        foreach (var name in new[] { $"tomaten und {state} mit basilikum", $"tomaten {state} mit basilikum" })
        {
            Assert.True(IsOpen(name), name);
            Assert.Equal(ToleranceClass.Avoid, Class(name));
        }
    }

    /// <summary>Foods that look like a participle, and inflected ones that are meat.</summary>
    [Theory]
    [InlineData("gemüsesaft")]
    [InlineData("gerstenmalzextrakt")]
    [InlineData("vermouth")]
    [InlineData("gewürzen")]
    [InlineData("gebäck")]
    [InlineData("gehacktem")]
    [InlineData("nudelgericht")]
    [InlineData("geramont")]
    [InlineData("gefrierobst")]
    public void FoodThatLooksLikeAPreparation_LeavesAGap(string food) => Assert.True(IsOpen($"reis mit {food}"));

    /// <summary>Two states of one food are no choice between a food and one nobody knows.</summary>
    [Theory]
    [InlineData("frische oder getrocknete tomaten mit reis")]
    [InlineData("rote oder gelbe tomaten mit reis")]
    [InlineData("reis mit frischen oder passierten tomaten")]
    [InlineData("tomaten mit reis gekocht oder roh")]
    public void ChoiceOfStates_IsOneFood(string name)
    {
        Assert.Equal(ToleranceClass.Avoid, Class(name));
        Assert.False(IsOpen(name));
    }

    /// <summary>It is open which food a state at the end is said of, so the meat in front is rated with it too.</summary>
    [Theory]
    [InlineData("rindfleisch mit basilikum getrocknet", ToleranceClass.Avoid)]
    [InlineData("reis mit rindfleisch mit basilikum getrocknet", ToleranceClass.Avoid)]
    [InlineData("rindfleisch mit basilikum frisch oder getrocknet", ToleranceClass.Avoid)]
    [InlineData("rindfleisch mit basilikum gehackt", ToleranceClass.Uncertain)]
    [InlineData("rindfleisch mit basilikum gekocht", ToleranceClass.WellTolerated)]
    public void StateAtTheEnd_CountsForTheMeatInFront(string name, ToleranceClass expected) => Assert.Equal(expected, Class(name));

    [Theory]
    [InlineData("tomaten mit schale")]
    [InlineData("2 forellen mit kopf")]
    [InlineData("rindfleisch mit knochen")]
    [InlineData("reis mit tomaten mit haut")]
    public void PartOfTheFood_IsNoUnratedFood(string name) => Assert.False(IsOpen(name));

    [Fact]
    public void PartOfAnUnratedFood_LeavesTheGap() => Assert.True(IsOpen("blubber mit schale"));

    [Theory]
    [InlineData("tomaten mit buchweizen")]
    [InlineData("tomaten und buchweizen")]
    [InlineData("tomaten gehackt mit buchweizen")]
    [InlineData("tomaten mariniert mit buchweizen")]
    [InlineData("tomaten gehackt und buchweizen")]
    [InlineData("rindfleisch getrocknet mit buchweizen")]
    [InlineData("rindfleisch und getrocknet mit buchweizen")]
    [InlineData("rindfleisch mit buchweizen getrocknet")]
    [InlineData("tomaten mit buchweizen in öl")]
    [InlineData("tomaten mit buchweizen in milch")]
    [InlineData("buchweizen mit tomaten in öl")]
    [InlineData("tomaten gefüllt mit buchweizen in wasser")]
    [InlineData("tomaten gehackt mit buchweizen in öl")]
    public void SwapOfOneFood_DoesNotSettleTheHistamineOfTheOther(string name)
    {
        Assert.Contains(Kb.FindAll("buchweizen", "buchweizen", CookingContext.Any), s => s.Fixes is { Histamine: true });
        Assert.DoesNotContain(Kb.FindAll(name, name, CookingContext.Any), s => s.Fixes is { Histamine: true });
    }

    [Theory]
    [InlineData("buchweizen gekocht mit reis")]
    [InlineData("reis gehackt mit buchweizen")]
    [InlineData("reis mit buchweizen gekocht")]
    [InlineData("reis mit buchweizen in öl")]
    [InlineData("buchweizen mit reis in öl")]
    public void SwapOfTheOnlyFoodThatWarns_SettlesTheLine(string name) =>
        Assert.Contains(Kb.FindAll(name, name, CookingContext.Any), s => s.Fixes is { Histamine: true });

    /// <summary>The curated swaps take another path than those of a trait entry.</summary>
    [Theory]
    [InlineData("tomaten gehackt mit joghurt")]
    [InlineData("tomaten mariniert mit joghurt")]
    [InlineData("tomaten mit joghurt in öl")]
    [InlineData("tomaten mit joghurt in milch")]
    [InlineData("joghurt mit tomaten in öl")]
    public void CuratedSwap_DoesNotSettleTheOtherFood(string name)
    {
        Assert.Contains(Kb.FindAll("reis mit joghurt", "reis mit joghurt", CookingContext.Any), s => s.Fixes is not null);
        Assert.DoesNotContain(Kb.FindAll(name, name, CookingContext.Any), s => s.Fixes is { Histamine: true });
    }

    /// <summary>Onions from a jar lie in vinegar, which nobody rated; the jar belongs to the food next to it.</summary>
    [Theory]
    [InlineData("reis mit zwiebeln im glas")]
    [InlineData("reis mit zwiebeln im grossen glas")]
    [InlineData("reis mit zwiebeln in gläsern")]
    [InlineData("reis mit zwiebeln in scheiben im glas")]
    [InlineData("reis mit basilikum mit artischocken im glas")]
    [InlineData("zwiebeln im glas mit reis")]
    [InlineData("zwiebeln in scheiben im glas mit reis")]
    [InlineData("artischocken im schraubglas mit reis")]
    [InlineData("reis mit zwiebeln im glas in öl")]
    [InlineData("reis mit zwiebeln in streifen im glas in öl")]
    [InlineData("reis mit zwiebeln im glas mit basilikum in öl")]
    [InlineData("zwiebeln im glas in öl")]
    [InlineData("zwiebeln im glas mit reis in milch")]
    public void VegetableFromAPickleJar_LeavesAGap(string name) => Assert.True(IsOpen(name));

    [Theory]
    [InlineData("reis mit tomaten im glas")]
    [InlineData("tomaten im glas mit reis")]
    [InlineData("reis mit tomaten in der dose oder tiefgekühlt")]
    [InlineData("reis mit tomaten in der dose oder frisch")]
    [InlineData("reis mit tomaten aus der dose oder tiefgekühlt")]
    public void PackOfAnotherFood_LeavesNone(string name)
    {
        Assert.Equal(ToleranceClass.Avoid, Class(name));
        Assert.False(IsOpen(name));
    }

    /// <summary>Canned meat is stricter than frozen meat, and the cook may take either.</summary>
    [Fact]
    public void MediumOrState_RatesTheStricterChoice() =>
        Assert.Equal(Class("rindfleisch in wasser aus der dose"), Class("basilikum mit rindfleisch in wasser aus der dose oder tiefgekühlt"));

    /// <summary>The state behind the "oder" is said of the meat, whatever stands in front of it.</summary>
    [Theory]
    [InlineData("reis mit rindfleisch in streifen oder getrocknet", ToleranceClass.Avoid)]
    [InlineData("reis mit rindfleisch in öl oder getrocknet", ToleranceClass.Avoid)]
    [InlineData("reis mit rindfleisch in würfeln oder gehackt", ToleranceClass.Uncertain)]
    [InlineData("rindfleisch mit basilikum in öl oder getrocknet", ToleranceClass.Avoid)]
    [InlineData("rindfleisch in scheiben mit basilikum frisch oder getrocknet", ToleranceClass.Avoid)]
    [InlineData("rindfleisch in scheiben mit basilikum getrocknet", ToleranceClass.Avoid)]
    [InlineData("reis mit rindfleisch getrocknet oder tk", ToleranceClass.Avoid)]
    [InlineData("rindfleisch gehackt oder getrocknet", ToleranceClass.Avoid)]
    public void StateToChoose_CountsForTheMeat(string name, ToleranceClass expected) => Assert.Equal(expected, Class(name));

    [Fact]
    public void StateToChoose_IsShownBehindTheFoods() =>
        Assert.Equal("Reis mit rindfleisch in streifen oder Reis mit rindfleisch, getrocknet",
            Kb.DisplayName("reis mit rindfleisch in streifen oder getrocknet"));

    /// <summary>The states are those of the tomatoes, so no pick may leave them out.</summary>
    [Theory]
    [InlineData("reis in scheiben mit tomaten frisch oder getrocknet")]
    [InlineData("reis in der dose mit tomaten frisch oder gehackt")]
    public void StatesOfTheFoodBehindAMedium_AreNoPicks(string name)
    {
        Assert.Equal(ToleranceClass.Avoid, Class(name));
        Assert.False(IsOpen(name));
        Assert.DoesNotContain(Kb.FindAll(name, name, CookingContext.Any), s => s.Note == KnowledgeBase.EitherOrNote);
    }

    /// <summary>Compounds of a state that makes another food are such a state too.</summary>
    [Theory]
    [InlineData("tomaten sonnengetrocknet mit basilikum")]
    [InlineData("tomaten ofengetrocknet mit basilikum")]
    [InlineData("rindfleisch luftgetrocknet mit basilikum")]
    [InlineData("rindfleisch mit basilikum luftgetrocknet")]
    public void CompoundState_KeepsTheWarning(string name) => Assert.Equal(ToleranceClass.Avoid, Class(name));

    /// <summary>The dried meat is rated, so nobody has to rate dried rice. What lies in a marinade stays open.</summary>
    [Theory]
    [InlineData("reis mit rindfleisch getrocknet", false)]
    [InlineData("reis mit blubber getrocknet", true)]
    [InlineData("reis mit rotwein mariniert", true)]
    public void StateOfARatedFood_LeavesNoGapInFront(string name, bool isOpen) => Assert.Equal(isOpen, IsOpen(name));

    /// <summary>Whatever the cook picks behind the "mit", the tomatoes in front of it stay.</summary>
    [Theory]
    [InlineData("tomaten mit reis oder buchweizen", false)]
    [InlineData("tomaten mit blubber oder buchweizen", false)]
    [InlineData("basilikum mit blubber oder buchweizen", true)]
    public void SwapOfAChoice_DoesNotSettleTheFoodInFront(string name, bool settles)
    {
        var swaps = Kb.FindAll("buchweizen", "buchweizen", CookingContext.Any)
            .Where(s => s.Fixes is { Histamine: true }).Select(s => s.ToDisplay).ToHashSet();
        Assert.Equal(settles, Kb.FindAll(name, name, CookingContext.Any).Any(s => swaps.Contains(s.ToDisplay) && s.Fixes is { Histamine: true }));
    }

    [Fact]
    public void NoteInFrontOfMit_CountsForItsFood() =>
        Assert.Equal(ToleranceClass.Avoid, Class("tomaten mit basilikum", "400 g Tomaten (geschält) mit Basilikum"));

    /// <summary>Every "mit" is read once, however many a line has. The limit is far above what a slow machine
    /// needs: it only catches a number of lookups that doubles with every "mit".</summary>
    [Fact]
    public void ManyFoods_AreRatedInReasonableTime()
    {
        var name = string.Join(" mit ", Enumerable.Repeat("basilikum", 40).Append("tomaten").Append("reis"));
        var time = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal(ToleranceClass.Avoid, Class(name));
        Assert.True(time.Elapsed < TimeSpan.FromSeconds(20));
    }
}
