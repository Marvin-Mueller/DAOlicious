using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// "A oder B" lines: each alternative is rated, the line carries the worst of them, and every
/// alternative is offered as a substitute of its own (accuracy audit: 8 of 100 recipes).
/// </summary>
public class EitherOrLineTests
{
    private const string SighiFixture = """
        [
          { "name": "Tomate", "canonical_name": "tomate", "category": "VegetablesMushrooms", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Gurke", "canonical_name": "gurke", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Zucchini", "canonical_name": "zucchini", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Milch", "canonical_name": "milch", "category": "Dairy", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings(SighiFixture, "[]"));

    private static readonly RecipeScorer Scorer = new(Kb, Kb);

    private static readonly IntoleranceSettings Histamine = new(true, false, false);

    private static readonly IntoleranceSettings Lactose = new(false, true, false);

    private static FlaggedIngredient FlagFor(string raw, string canonical, StructuralRole role = StructuralRole.Defining) =>
        Assert.Single(Scorer.CollectFlags([new RecipeIngredient(raw, canonical, null, role, CookingContext.Any)]));

    [Fact]
    public void SecondAlternative_NoLongerHidesTheFirst()
    {
        // Before: the last word decided ("gurke"), and the tomato's histamine was gone.
        var profile = Kb.LookupProfile("tomate oder gurke", "2 Tomaten oder Gurken");

        Assert.Equal(ToleranceClass.Avoid, profile?.Histamine.Class);
        Assert.Equal(HistamineMechanisms.HistamineLiberator, profile?.Histamine.Mechanisms);
    }

    [Theory]
    [InlineData("tomate oder soppressata oder gurke")]
    [InlineData("gurke oder tomate oder soppressata oder zucchini")]
    [InlineData("gurke und tomate oder soppressata oder zucchini")]
    public void AnUnknownAlternativeInTheMiddle_HidesNoOther(string canonical)
    {
        // The last word alone is known and harmless, so the whole name would look harmless too.
        var profile = Kb.LookupProfile(canonical, canonical);

        Assert.Equal(ToleranceClass.Avoid, profile?.Histamine.Class);
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf(canonical, canonical));
    }

    [Fact]
    public void Line_TakesTheWorstOfItsAlternatives_OnEveryAxis()
    {
        var profile = Kb.LookupProfile("gurke oder milch", "Gurke oder Milch");

        Assert.Equal(ToleranceClass.WellTolerated, profile?.Histamine.Class);
        Assert.Equal(LactoseLoad.High, profile?.Lactose.Load);
        Assert.True(profile?.Contains.HasFlag(FoodTraits.Milk));
    }

    [Fact]
    public void EveryAlternative_IsOfferedFirst_AsTheRecipesOwnChoice()
    {
        var all = Kb.FindAll("tomate oder gurke", "2 Tomaten oder Gurken", CookingContext.Any);

        Assert.Equal(["Tomate", "Gurke"], all.Take(2).Select(s => s.ToDisplay));
        Assert.All(all.Take(2), s => Assert.Equal(KnowledgeBase.EitherOrNote, s.Note));
        Assert.All(all, s => Assert.Equal("tomate oder gurke", s.FromCanonical));
    }

    [Fact]
    public void Verdict_PicksTheAlternativeThatFits_InsteadOfRed()
    {
        var flag = FlagFor("2 Tomaten oder Gurken", "tomate oder gurke");

        var result = VerdictRule.Evaluate([flag], Histamine);

        Assert.Equal(Verdict.Yellow, result.Verdict);
        Assert.Equal("Gurke", result.Flags[0].SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void Verdict_StaysGreen_ForSomeoneBothAlternativesSuit()
    {
        var flag = FlagFor("2 Tomaten oder Gurken", "tomate oder gurke");

        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([flag], Lactose).Verdict);
    }

    [Fact]
    public void PickedAlternative_KeepsItsOwnLoad()
    {
        var flag = FlagFor("Gurke oder Milch", "gurke oder milch");
        var milk = flag.Alternatives!.Single(s => s.ToDisplay == "Milch");
        var cucumber = flag.Alternatives!.Single(s => s.ToDisplay == "Gurke");

        Assert.Equal(LactoseLoad.High, milk.Remaining?.Lactose);
        Assert.Equal(LactoseLoad.None, cucumber.Remaining?.Lactose);
        Assert.Equal(FoodTraits.RagweedPollenFoods, cucumber.Remaining?.Contains);
    }

    [Fact]
    public void BothAlternativesProblematic_StaysFlaggedWithBothNamed()
    {
        var flag = FlagFor("Tomaten oder Milch", "tomate oder milch");

        Assert.Equal("Tomate oder Milch", flag.DisplayName);
        Assert.Equal(ToleranceClass.Avoid, flag.HistamineClass);
        Assert.Equal(LactoseLoad.High, flag.Lactose);
    }

    [Theory]
    [InlineData("frische oder getrocknete tomate")] // states of one food, "frische" is no food
    [InlineData("tomate oder so")]
    [InlineData("oder tomate")]
    public void NotTwoKnownFoods_IsReadAsOneName(string canonical)
    {
        var all = Kb.FindAll(canonical, canonical, CookingContext.Any);

        Assert.DoesNotContain(all, s => s.Note == KnowledgeBase.EitherOrNote);
    }

    [Fact]
    public void Gap_IsTheWorstOfTheAlternatives()
    {
        Assert.Equal(KnowledgeGap.None, Kb.GapOf("tomate oder gurke", "Tomate oder Gurke"));
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf("gurke oder weizenmehl", "Gurke oder Weizenmehl"));
    }

    [Fact]
    public void UnknownAlternative_DoesNotHideTheKnownOne()
    {
        // "Tomaten (oder Jackfruit)": before, the joined name was one unknown food and the
        // tomato's histamine was gone. The known part is rated, the line keeps the unknown gap.
        var profile = Kb.LookupProfile("tomate oder jackfruit", "Tomaten (oder Jackfruit)");

        Assert.Equal(ToleranceClass.Avoid, profile?.Histamine.Class);
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf("tomate oder jackfruit", "Tomaten (oder Jackfruit)"));
        Assert.Equal("Tomate oder Jackfruit", Kb.DisplayName("tomate oder jackfruit"), ignoreCase: true);
    }

    [Fact]
    public void UnknownAlternative_IsNeverOfferedAsAPick()
    {
        var all = Kb.FindAll("tomate oder jackfruit", "Tomaten (oder Jackfruit)", CookingContext.Any);

        Assert.DoesNotContain(all, s => s.Note == KnowledgeBase.EitherOrNote);
    }
}
