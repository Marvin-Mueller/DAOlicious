using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>
/// Household experience only reorders the stored substitutes (docs/features/substitutes.md decision 5):
/// the verdict never changes, ties keep the knowledge-base order, a substitute that did not
/// work is still chosen when it is the only one that works, and the nutrition per candidate
/// moves along.
/// </summary>
public sealed class SubstituteRankingTests
{
    private static readonly IntoleranceSettings LactoseOnly = new(false, true, true);
    private static readonly IntoleranceSettings MilkAllergy = new(false, false, true, Avoid: FoodTraits.Milk);

    private static readonly SubstitutionDto LactoseFreeCream = new(
        "Laktosefreie Sahne", "Any", "Equivalent", "",
        Remaining: new LoadDto("WellTolerated", false, "None", ["Milk"], []));

    private static readonly SubstitutionDto OatCream = new(
        "Haferrahm", "Any", "Acceptable", "",
        Remaining: new LoadDto("WellTolerated", false, "None", [], []));

    private static readonly SubstitutionDto SoyCream = new(
        "Sojasahne", "Any", "Acceptable", "",
        Remaining: new LoadDto("WellTolerated", false, "None", ["Soy"], []));

    private static readonly Nutrients LactoseFreeValues = Nutrients.Zero with { EnergyKcal = 100m };
    private static readonly Nutrients OatValues = Nutrients.Zero with { EnergyKcal = 80m };

    private static RecipeDetail Gratin(params SubstitutionDto[] alternatives) => new(
        "gratin",
        "Kartoffelgratin",
        "manual",
        Verdict.Yellow,
        HasUnfixableCore: false,
        Ingredients:
        [
            new("800 g Kartoffeln", "kartoffel", 800, "g", "Defining"),
            new("200 ml Sahne", "sahne", 200, "ml", "Supporting"),
        ],
        Flags:
        [
            new("Sahne", "supporting", "WellTolerated", [], false, "High",
                alternatives.FirstOrDefault(), Contains: ["Milk"], Alternatives: alternatives, CanonicalName: "sahne"),
        ],
        Instructions: [],
        Nutrition: new StoredNutrition(1m,
            [new StoredNutritionLine(1, 200m, Nutrients.Zero with { EnergyKcal = 400m }, Flag: 0, Swaps: [LactoseFreeValues, OatValues])],
            [], []));

    private static SubstituteRanking.Balance Answers(params (string Substitute, int Balance)[] answers) =>
        (original, substitute) => original == "sahne"
            ? answers.Where(a => a.Substitute == substitute).Sum(a => a.Balance)
            : 0;

    private static RecipeDetail Ranked(RecipeDetail recipe, SubstituteRanking.Balance balance) =>
        SubstituteRanking.Apply(recipe, SubstituteRanking.Orders(recipe, balance));

    [Fact]
    public void WithoutExperience_NothingMoves()
    {
        var recipe = Gratin(LactoseFreeCream, OatCream);

        Assert.All(SubstituteRanking.Orders(recipe, Answers()), Assert.Null);
        Assert.Same(recipe, Ranked(recipe, Answers()));
    }

    /// <summary>The stored score counts the default's substitute: it stays right for the party that still takes that one, wherever it moved.</summary>
    [Fact]
    public void StoredScorePicks_FollowTheirCandidate()
    {
        var recipe = Gratin(LactoseFreeCream, OatCream) with { Scores = new RecipeScores(new('D', PlateParts.None, false), new('B', PlateParts.None, false), [0]) };

        var ranked = Ranked(recipe, Answers(("Haferrahm", 1)));

        Assert.Equal([1], ranked.Scores!.DefaultPicks);
        Assert.Equal(new RecipeScore('D', PlateParts.None, WithoutSubstitute: true), ranked.Scores.For(ranked.Flags, [LactoseOnly]));
        Assert.Equal('B', recipe.Scores!.For(recipe.Flags, [LactoseOnly]).NutriScore);
    }

    /// <summary>Values that do not belong to the candidates one by one stay where they are; a wrong number would be worse.</summary>
    [Fact]
    public void NutritionThatDoesNotMatchTheCandidates_IsLeftAlone()
    {
        var recipe = Gratin(LactoseFreeCream, OatCream);
        var answers = Answers(("Laktosefreie Sahne", -1));
        var line = recipe.Nutrition!.Lines[0];
        StoredNutritionLine[] lines =
            [line with { Swaps = [OatValues] }, line with { Swaps = null }, line with { Flag = null }, line with { Flag = -1 }, line with { Flag = 7 }];

        var ranked = Ranked(recipe with { Nutrition = recipe.Nutrition with { Lines = lines } }, answers);

        Assert.Equal("Haferrahm", ranked.Flags[0].Alternatives![0].ToDisplay);
        Assert.Equal(lines, ranked.Nutrition!.Lines);
        Assert.Null(Ranked(recipe with { Nutrition = null }, answers).Nutrition);
    }

    [Fact]
    public void OrdersOfAnotherRecipe_ChangeNothing()
    {
        var recipe = Gratin(LactoseFreeCream, OatCream);

        Assert.Same(recipe, SubstituteRanking.Apply(recipe, [[1, 0], [1, 0]]));
        Assert.Equal(recipe.Flags, SubstituteRanking.Apply(recipe, [[2, 1, 0]]).Flags);
    }

    [Fact]
    public void ASuggestionThatIsNotTheFirstCandidate_Stays()
    {
        var recipe = Gratin(LactoseFreeCream, OatCream);
        var own = recipe with { Flags = [recipe.Flags[0] with { SuggestedSubstitution = SoyCream }] };

        Assert.Equal("Sojasahne", Ranked(own, Answers(("Laktosefreie Sahne", -1))).Flags[0].SuggestedSubstitution!.ToDisplay);
    }

    [Fact]
    public void DidNotWork_TheNextWorkingCandidateIsChosen()
    {
        var ranked = Ranked(Gratin(LactoseFreeCream, OatCream), Answers(("Laktosefreie Sahne", -1)));

        Assert.Equal(["Haferrahm", "Laktosefreie Sahne"], ranked.Flags[0].Alternatives!.Select(a => a.ToDisplay));
        Assert.Equal("Haferrahm", ranked.Flags[0].SuggestedSubstitution!.ToDisplay);
        var evaluated = ranked.EvaluatedFor([LactoseOnly]);
        Assert.Equal("Haferrahm", Assert.Single(evaluated.Flags).SuggestedSubstitution!.ToDisplay);
        Assert.Equal(Verdict.Yellow, evaluated.Verdict);
    }

    [Fact]
    public void Worked_MovesUp_TiesKeepTheStoredOrder()
    {
        var recipe = Gratin(LactoseFreeCream, OatCream, SoyCream);

        Assert.Equal([2, 0, 1], SubstituteRanking.Order(recipe.Flags[0], Answers(("Sojasahne", 2)))!);
        Assert.Equal([1, 0, 2], SubstituteRanking.Order(recipe.Flags[0], Answers(("Laktosefreie Sahne", -1), ("Sojasahne", -1)))!);
    }

    [Fact]
    public void TheOnlyWorkingCandidate_IsStillChosenAfterANo()
    {
        // Milk allergy: only oat cream works; it did not work last time, it is still offered.
        var ranked = Ranked(Gratin(LactoseFreeCream, OatCream), Answers(("Haferrahm", -3)));

        var evaluated = ranked.EvaluatedFor([MilkAllergy]);
        Assert.Equal("Haferrahm", Assert.Single(evaluated.Flags).SuggestedSubstitution!.ToDisplay);
        Assert.Equal(Verdict.Yellow, evaluated.Verdict);
    }

    [Fact]
    public void VerdictNeverChanges()
    {
        var recipe = Gratin(LactoseFreeCream, OatCream, SoyCream);
        SubstituteRanking.Balance[] balances =
        [
            Answers(("Laktosefreie Sahne", -2)),
            Answers(("Haferrahm", -2)),
            Answers(("Sojasahne", 5), ("Haferrahm", -1)),
        ];
        IReadOnlyList<IntoleranceSettings>[] parties = [[LactoseOnly], [MilkAllergy], [LactoseOnly, MilkAllergy], [IntoleranceSettings.Default]];

        foreach (var balance in balances)
        {
            foreach (var party in parties)
            {
                Assert.Equal(recipe.EvaluatedFor(party).Verdict, Ranked(recipe, balance).EvaluatedFor(party).Verdict);
            }
        }
    }

    [Fact]
    public void NutritionPerCandidate_MovesAlong()
    {
        var ranked = Ranked(Gratin(LactoseFreeCream, OatCream), Answers(("Laktosefreie Sahne", -1)));

        Assert.Equal([OatValues, LactoseFreeValues], ranked.Nutrition!.Lines[0].Swaps!);
        var evaluated = ranked.EvaluatedFor([LactoseOnly]);
        Assert.Equal(0, evaluated.ChosenCandidates![0]);
        Assert.Same(OatValues, ranked.Nutrition.Lines[0].Swaps![evaluated.ChosenCandidates[0]!.Value]);
    }

    [Fact]
    public void OrdersFromTheGermanDetail_ApplyToATranslatedOne()
    {
        var german = Gratin(LactoseFreeCream, OatCream);
        var english = german with
        {
            Flags = [german.Flags[0] with { Alternatives = [LactoseFreeCream with { ToDisplay = "Lactose-free cream" }, OatCream with { ToDisplay = "Oat cream" }] }],
        };

        var ranked = SubstituteRanking.Apply(english, SubstituteRanking.Orders(german, Answers(("Laktosefreie Sahne", -1))));

        Assert.Equal(["Oat cream", "Lactose-free cream"], ranked.Flags[0].Alternatives!.Select(a => a.ToDisplay));
    }

    [Fact]
    public void Pick_ComesFirst_BeforeTheBalance()
    {
        var recipe = Gratin(LactoseFreeCream, OatCream, SoyCream);
        static string? Soy(string original)
        {
            return original == "sahne" ? "sojasahne" : null;
        }

        Assert.Equal([2, 0, 1], SubstituteRanking.Order(recipe.Flags[0], Answers(), Soy)!);
        Assert.Equal([2, 1, 0], SubstituteRanking.Order(recipe.Flags[0], Answers(("Haferrahm", 3)), Soy)!);
        Assert.Null(SubstituteRanking.Order(recipe.Flags[0], Answers(), _ => "Laktosefreie Sahne"));
        Assert.Null(SubstituteRanking.Order(recipe.Flags[0], Answers(), _ => "Mandelsahne"));
    }

    [Fact]
    public void Pick_ThatDoesNotFitTheParty_IsSkipped_VerdictUnchanged()
    {
        // Picked lactose-free cream: chosen for lactose only, skipped for a milk allergy.
        var recipe = Gratin(OatCream, LactoseFreeCream);
        var ranked = SubstituteRanking.Apply(recipe, SubstituteRanking.Orders(recipe, Answers(), _ => "Laktosefreie Sahne"));

        Assert.Equal("Laktosefreie Sahne", Assert.Single(ranked.EvaluatedFor([LactoseOnly]).Flags).SuggestedSubstitution!.ToDisplay);
        Assert.Equal("Haferrahm", Assert.Single(ranked.EvaluatedFor([MilkAllergy]).Flags).SuggestedSubstitution!.ToDisplay);
        Assert.Equal(recipe.EvaluatedFor([MilkAllergy]).Verdict, ranked.EvaluatedFor([MilkAllergy]).Verdict);
        Assert.Equal(recipe.EvaluatedFor([LactoseOnly]).Verdict, ranked.EvaluatedFor([LactoseOnly]).Verdict);
    }

    [Fact]
    public void OriginalKey_IsTheCanonicalName()
    {
        Assert.Equal("sahne", SubstituteRanking.OriginalKey(Gratin(OatCream).Flags[0]));
        Assert.Equal("Sahne", SubstituteRanking.OriginalKey(Gratin(OatCream).Flags[0] with { CanonicalName = null }));
    }
}
