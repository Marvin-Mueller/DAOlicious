using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>What the app learns about each person's taste, and what it must never read into it (docs/features/learned-taste.md).</summary>
public sealed class LearnedTasteTests
{
    private const string Kim = "kim";
    private const string Luca = "luca";
    private static readonly DateOnly Day = new(2026, 12, 1);

    /// <summary>Four dishes per main ingredient; onion and salt are everywhere.</summary>
    private static readonly IReadOnlyList<TasteDish> Dishes =
        [.. new[] { "pilz", "lachs", "linse", "kürbis", "huhn" }.SelectMany(main => Enumerable.Range(1, 4).Select(i => Dish($"{main}-{i}", main)))];

    private static TasteDish Dish(string id, string main) => new(id, ["zwiebel", "salz", main, $"beilage {id}"], [main], ["hauptgericht"]);

    private static TasteDish Of(string id) => Dishes.Single(d => d.Id == id);

    private static PersonProfile Person(string id, params string[] dislikes) => new(id, id, IntoleranceSettings.Default, dislikes);

    private static RecipeExtras Stars(string recipe, params (string Person, int Stars)[] stars) =>
        new(recipe, Ratings: [.. stars.Select(s => new RatingEntry(s.Person, s.Stars, Day))]);

    private static LearnedTaste Learn(
        PersonProfile[] people, RecipeExtras[]? extras = null, EatenDish[]? eaten = null, TasteBallot[]? ballots = null) =>
        LearnedTaste.Learn(people, Dishes, (extras ?? []).ToDictionary(e => e.RecipeId), eaten ?? [], ballots ?? []);

    [Fact]
    public void WithoutAnything_EveryDishIsOpen()
    {
        var taste = Learn([Person(Kim), Person(Luca)]);

        Assert.All(Dishes, d => Assert.Equal((TasteStep.Open, TasteStep.Open), (taste.For(d), taste.ForTurn(d, 1))));
        Assert.Equal(TasteStep.Open, LearnedTaste.Nothing.For(Dishes[0]));
    }

    [Fact]
    public void Praise_ReachesSimilarDishes_AndLeavesOthersOpen()
    {
        var taste = Learn([Person(Kim)], [Stars("pilz-1", (Kim, 5)), Stars("pilz-2", (Kim, 5)), Stars("pilz-3", (Kim, 5))]);

        Assert.Equal(TasteStep.Liked, taste.For(Of("pilz-4")));
        Assert.Equal(TasteStep.Open, taste.For(Of("lachs-1")));
    }

    [Fact]
    public void WhatDidNotTaste_PutsSimilarDishesLast()
    {
        var taste = Learn([Person(Kim)], [Stars("lachs-1", (Kim, 1)), Stars("lachs-2", (Kim, 1)), Stars("lachs-3", (Kim, 2))]);

        Assert.Equal(TasteStep.Disliked, taste.For(Of("lachs-4")));
        Assert.Equal(TasteStep.Open, taste.For(Of("pilz-1")));
    }

    [Fact]
    public void FewDishes_SayNothingAboutOthers()
    {
        var taste = Learn([Person(Kim)], [Stars("pilz-1", (Kim, 5)), Stars("pilz-2", (Kim, 5))]);

        Assert.Equal(TasteStep.Liked, taste.For(Of("pilz-1")));
        Assert.Equal(0, taste.Score(Kim, Of("pilz-3")));
    }

    [Fact]
    public void TheSameFourStarsForEverything_FavourNoIngredientThatIsEverywhere()
    {
        var taste = Learn([Person(Kim)], [Stars("pilz-1", (Kim, 4)), Stars("lachs-1", (Kim, 4)), Stars("linse-1", (Kim, 4)), Stars("huhn-1", (Kim, 4))]);

        Assert.Equal(TasteStep.Open, taste.For(Of("kürbis-1")));
    }

    [Fact]
    public void ADishNotTolerated_IsNotLearnedAsBadTaste()
    {
        static RecipeExtras Reacted(string id)
        {
            return Stars(id, (Kim, 1)) with { Tried = [new TriedEntry(Kim, Tolerated: false, Day)] };
        }

        var taste = Learn([Person(Kim)], [Reacted("lachs-1"), Reacted("lachs-2"), Reacted("lachs-3")]);

        Assert.All(Dishes, d => Assert.Equal(0, taste.Score(Kim, d)));
    }

    [Fact]
    public void ADishSomebodyDidNotTolerate_IsNeverPutForward_HoweverMuchItWasLiked()
    {
        var liked = Stars("pilz-1", (Kim, 5), (Luca, 5)) with { Tried = [new TriedEntry(Luca, Tolerated: false, Day)] };

        Assert.Equal(TasteStep.Open, Learn([Person(Kim), Person(Luca)], [liked]).For(Of("pilz-1")));
        Assert.Equal(TasteStep.Liked, Learn([Person(Kim)], [liked]).For(Of("pilz-1")));
    }

    [Fact]
    public void ADishWhoseAllGoodComplaintsTookBack_IsNotPutForward()
    {
        var good = new TriedEntry(Luca, Tolerated: true, Day, At: DateTimeOffset.UnixEpoch);
        var liked = Stars("pilz-1", (Luca, 4)) with { Tried = [good] };

        Assert.Equal(TasteStep.Liked, Learn([Person(Luca)], [liked]).For(Of("pilz-1")));
        Assert.Equal(TasteStep.Open, Learn([Person(Luca)], [liked with { Tried = [good with { Withdrawn = true }] }]).For(Of("pilz-1")));
    }

    [Fact]
    public void Tolerated_IsNoPraise()
    {
        var taste = Learn([Person(Kim)], [.. Dishes.Take(4).Select(d => new RecipeExtras(d.Id, Tried: [new TriedEntry(Kim, Tolerated: true, Day)]))]);

        Assert.All(Dishes, d => Assert.Equal(0, taste.Score(Kim, d)));
    }

    [Fact]
    public void WhatWasSetByHand_Wins()
    {
        RecipeExtras[] extras = [Stars("pilz-1", (Kim, 5)), Stars("pilz-2", (Kim, 5)), Stars("pilz-3", (Kim, 5)), Stars("pilz-4", (Kim, 2))];

        // Their own stars against the similar dishes, a word on the "does not like" list against what was learned.
        Assert.Equal(TasteStep.Disliked, Learn([Person(Kim)], extras).For(Of("pilz-4")));
        Assert.Equal(TasteStep.Disliked, Learn([Person(Kim, "Pilze")], extras[..3]).For(new("neu", ["pilz"], ["pilz"], [])));
        Assert.Equal(TasteStep.Liked, Learn([Person(Kim, "Pilze")], extras[..3]).For(Of("pilz-1")));
    }

    [Fact]
    public void ADoesNotLikeWord_CountsInTheLanguageItWasTypedIn()
    {
        var dish = TasteDish.Of(Row("pilz-1") with { TranslatedNames = ["onion", "mushroom"] }, null);

        Assert.Equal(TasteStep.Disliked, Learn([Person(Kim, "mushrooms")]).For(dish));
        Assert.Equal(TasteStep.Open, Learn([Person(Kim, "salmon")]).For(dish));
    }

    [Fact]
    public void OnceOnThePlan_IsNoSign_ComingBackToItIs()
    {
        static EatenDish On(int day)
        {
            return new EatenDish("huhn-1", Day.AddDays(day), [Kim]);
        }

        Assert.Equal(TasteStep.Open, Learn([Person(Kim)], eaten: [On(0)]).For(Of("huhn-1")));
        var often = Learn([Person(Kim), Person(Luca)], eaten: [On(0), On(10), On(20)]);
        Assert.True(often.Score(Kim, Of("huhn-1")) > LearnedTaste.Clear);
        Assert.Equal(0, often.Score(Luca, Of("huhn-1")));
    }

    [Fact]
    public void AVote_SpeaksForThePick_AndHardlyAgainstTheRest()
    {
        var taste = Learn([Person(Kim)], ballots: [.. Enumerable.Repeat(new TasteBallot(Kim, "huhn-1", ["huhn-1", "linse-1", "lachs-1"]), 3)]);

        Assert.Equal(TasteStep.Liked, taste.For(Of("huhn-1")));
        Assert.Equal(TasteStep.Open, taste.For(Of("linse-1")));
        Assert.True(taste.Score(Kim, Of("linse-1")) < 0);
    }

    [Fact]
    public void DifferentTastes_BothGetTheirTurn_ButNothingTheOtherDislikes()
    {
        var taste = Learn([Person(Kim), Person(Luca)],
        [
            Stars("pilz-1", (Kim, 5)), Stars("pilz-2", (Kim, 5)), Stars("pilz-3", (Kim, 5), (Luca, 1)),
            Stars("linse-1", (Luca, 5)), Stars("linse-2", (Luca, 5)), Stars("linse-3", (Luca, 5)),
        ]);

        Assert.Equal((TasteStep.Liked, TasteStep.Open), (taste.ForTurn(Of("pilz-1"), 0), taste.ForTurn(Of("linse-1"), 0)));
        Assert.Equal((TasteStep.Open, TasteStep.Liked), (taste.ForTurn(Of("pilz-1"), 1), taste.ForTurn(Of("linse-1"), 1)));
        Assert.Equal((TasteStep.Liked, TasteStep.Liked), (taste.For(Of("pilz-1")), taste.For(Of("linse-1"))));
        Assert.Equal(TasteStep.Disliked, taste.ForTurn(Of("pilz-3"), 0));
    }

    [Fact]
    public void WhyADishIsOffered_NamesWhoProbablyLikesIt_OrThatItIsNew()
    {
        var taste = Learn([Person(Kim), Person(Luca)],
        [
            Stars("pilz-1", (Kim, 5)), Stars("pilz-2", (Kim, 5)), Stars("pilz-3", (Kim, 5)),
            Stars("linse-1", (Luca, 5)) with { Tried = [new TriedEntry(Kim, Tolerated: false, Day)] },
        ]);

        Assert.Equal([Kim], taste.LikedBy(Of("pilz-4")).Select(p => p.Id));
        // Somebody did not tolerate it: no praise for it, however much another one likes it.
        Assert.Empty(taste.LikedBy(Of("linse-1")));
        Assert.Equal((true, false), (taste.IsNew(Of("huhn-1")), taste.IsNew(Of("pilz-1"))));
        Assert.False(LearnedTaste.Nothing.IsNew(Of("huhn-1")));
    }

    [Fact]
    public void SomethingNew_IsWhatNobodyHadYet()
    {
        var taste = Learn([Person(Kim)], [Stars("pilz-1", (Kim, 5))], [new EatenDish("huhn-1", Day, [Kim])]);

        Assert.Equal(TasteStep.Liked, taste.ForSomethingNew(Of("lachs-1")));
        Assert.Equal((TasteStep.Open, TasteStep.Open), (taste.ForSomethingNew(Of("pilz-1")), taste.ForSomethingNew(Of("huhn-1"))));
    }

    [Fact]
    public void TheIdeaOfTheDay_GivesEverybodyATurn_AndEveryThirdIsNew()
    {
        const int Cycle = 3;
        var taste = Learn([Person(Kim), Person(Luca)],
        [
            Stars("pilz-1", (Kim, 5)), Stars("pilz-2", (Kim, 5)), Stars("pilz-3", (Kim, 5)),
            Stars("linse-1", (Luca, 5)), Stars("linse-2", (Luca, 5)), Stars("linse-3", (Luca, 5)),
        ]);
        // Six recipe ideas, one per cycle; the first round of a day number divisible by 18 is a turn of the first person.
        var start = DateOnly.FromDayNumber(18 * 41_000);

        string[] ideas = ["pilz-1", "linse-1", "huhn-1", "pilz-1", "linse-1", "huhn-1"];
        foreach (var (round, liked) in ideas.Index())
        {
            Assert.Equal(TasteStep.Liked, IdeaTaste.Wish(taste, Of(liked), start.AddDays(round * Cycle), Cycle));
            Assert.Equal(TasteStep.Open, IdeaTaste.Wish(taste, Of(liked), start.AddDays((round + 1) * Cycle), Cycle));
        }
    }

    [Fact]
    public void ADishTheyToleratedBefore_IsNothingNew()
    {
        var taste = Learn([Person(Kim)], [new RecipeExtras("huhn-1", Tried: [new TriedEntry(Kim, Tolerated: true, Day)])]);

        Assert.Equal(TasteStep.Open, taste.ForSomethingNew(Of("huhn-1")));
        Assert.Equal(TasteStep.Liked, taste.ForSomethingNew(Of("huhn-2")));
    }

    [Fact]
    public void OnlyPassedOverInAVote_IsStillSomethingNew()
    {
        var taste = Learn([Person(Kim)], ballots: [new TasteBallot(Kim, "huhn-1", ["huhn-1", "linse-1"])]);

        Assert.Equal(TasteStep.Liked, taste.ForSomethingNew(Of("linse-1")));
        Assert.Equal(TasteStep.Open, taste.ForSomethingNew(Of("huhn-1")));
    }

    [Fact]
    public void TheHeart_MakesADishKnown()
    {
        var taste = Learn([Person(Kim)], [new RecipeExtras("huhn-1", Favorite: true)]);

        Assert.Equal(TasteStep.Open, taste.ForSomethingNew(Of("huhn-1")));
        Assert.Equal(TasteStep.Liked, taste.ForSomethingNew(Of("huhn-2")));
    }

    [Fact]
    public void ASoup_IsNoMainDish_HoweverNewOrLiked_ButBetterThanWhatSomebodyDislikes()
    {
        string[] mains = ["pilz-1", "linse-1", "huhn-1", "lachs-1"];
        var extras = mains.Select(id => Stars(id, (Kim, 3))).ToDictionary(e => e.RecipeId);
        var soup = Row("kürbis-1") with { Tags = ["suppe"] };
        RecipeListItem[] recipes = [.. mains.Select(id => Row(id)), soup];

        var offered = VoteSuggest.For(recipes, extras, [], Day, taste: Learn([Person(Kim)], [.. extras.Values]));
        Assert.Equal(VoteSuggest.Count, offered.Count);
        Assert.DoesNotContain(offered, r => r.Id == soup.Id);

        extras = mains.ToDictionary(id => id, id => Stars(id, (Kim, id is "pilz-1" or "linse-1" ? 3 : 1)));
        offered = VoteSuggest.For(recipes, extras, [], Day, taste: Learn([Person(Kim)], [.. extras.Values]));
        Assert.Equal(soup.Id, offered[2].Id);
    }

    [Fact]
    public void TheVote_OffersEachPersonsTaste_AndSomethingNew_ButNeverYellowBeforeGreen()
    {
        PersonProfile[] people = [Person(Kim), Person(Luca)];
        RecipeExtras[] extras =
        [
            Stars("pilz-1", (Kim, 5)), Stars("linse-1", (Luca, 5)), Stars("huhn-1", (Kim, 1)), Stars("huhn-2", (Kim, 3)), Stars("huhn-3", (Kim, 3)),
        ];
        var taste = Learn(people, extras);
        var byId = extras.ToDictionary(e => e.RecipeId);

        string[] ids = ["pilz-1", "linse-1", "huhn-1", "huhn-2", "huhn-3", "kürbis-1"];
        var offered = VoteSuggest.For([.. ids.Select(id => Row(id))], byId, [], Day, taste: taste).Select(r => r.Id).ToList();

        Assert.Equal(["linse-1", "pilz-1"], offered.Take(2).Order());
        Assert.Equal("kürbis-1", offered[2]);
        Assert.Equal("huhn-1", VoteSuggest.For([Row("pilz-1", Verdict.Yellow), Row("huhn-1")], byId, [], Day, taste: taste)[0].Id);
    }

    private static RecipeListItem Row(string id, Verdict verdict = Verdict.Green) =>
        new(id, id, "manual", verdict, false, [], Tags: ["hauptgericht"], CanonicalNames: Of(id).Names, MainIngredients: Of(id).Mains);

    private static RecipeExtras[] LikesMushroomsNotSalmon() =>
    [
        Stars("pilz-1", (Kim, 5)), Stars("pilz-2", (Kim, 5)), Stars("pilz-3", (Kim, 5)),
        Stars("lachs-1", (Kim, 1)), Stars("lachs-2", (Kim, 1)), Stars("huhn-1", (Kim, 5)),
    ];

    [Fact]
    public void Foods_NamesWhatSeveralDishesShare_NeitherTheCommonNorTheSingleOne()
    {
        var foods = Learn([Person(Kim)], LikesMushroomsNotSalmon()).Foods(Kim);

        Assert.Equal(["pilz", "lachs"], foods.Select(f => f.Key));
        Assert.True(foods[0].Liking > 0 && foods[1].Liking < 0);
        Assert.Empty(Learn([Person(Kim)]).Foods(Kim));
        Assert.Empty(Learn([Person(Kim)], LikesMushroomsNotSalmon()).Foods("somebody else"));
    }

    [Fact]
    public void Foods_LeavesOutWhatThePersonSaidThemselves() =>
        Assert.Equal(["pilz"], Learn([Person(Kim, "Lachs")], LikesMushroomsNotSalmon()).Foods(Kim).Select(f => f.Key));

    [Fact]
    public void TakenBack_CountsForNothing_AndStaysThereToBeBroughtBack()
    {
        var person = Person(Kim) with { NotLearned = ["Pilz"] };
        var taste = Learn([person], LikesMushroomsNotSalmon());

        Assert.Equal(TasteStep.Open, taste.For(Of("pilz-4")));
        Assert.Equal(TasteStep.Disliked, taste.For(Of("lachs-3")));
        Assert.Equal(TasteStep.Liked, taste.For(Of("pilz-1")));
        var back = taste.Foods(Kim)[^1];
        Assert.True(back is { Key: "pilz", TakenBack: true, Liking: > 0 });
    }

    [Fact]
    public void Bubbles_GrowWithTheLiking_AndTakeNamesAndIconsFromTheRecipes()
    {
        IReadOnlyList<IngredientInfo> index =
        [
            new("pilz", "Pilz", null, 4, Spelling: "Pilz") { Icon = "mushroom" },
            new("lachs", "Lachs", null, 4),
            new("wasser", "Wasser", null, 4) { Icon = "water" },
        ];
        LearnedFood[] foods = [new("pilz", 0.6), new("wasser", 0.5), new("lachs", -0.2), new("gone", 0.9), new("alt", 0, TakenBack: true)];

        var bubbles = TasteBubble.Of(foods, [], index, ContentLanguage.Original);

        Assert.Equal(
            [new("pilz", "Pilz", "mushroom", 3, true, false), new("lachs", "Lachs", null, 1, false, false), new("alt", "Alt", null, 1, null, true)],
            bubbles);
    }

    [Fact]
    public void Bubbles_LeaveOutWhatThePersonSaid_InTheShownLanguageToo()
    {
        FlaggedIngredientDto flag = new("Koriander", "Supporting", nameof(ToleranceClass.WellTolerated), [], false, nameof(LactoseLoad.None), null)
        {
            DisplayNames = new Dictionary<string, string> { ["en"] = "Coriander" },
        };
        IReadOnlyList<IngredientInfo> index = [new("koriander", "Koriander", flag, 4), new("lachs", "Lachs", null, 4)];
        LearnedFood[] foods = [new("koriander", 0.6), new("lachs", 0.6)];
        var english = new ContentLanguage(["en"]);

        Assert.Equal(["Coriander", "Lachs"], TasteBubble.Of(foods, [], index, english).Select(b => b.Name));
        Assert.Equal(["Lachs"], TasteBubble.Of(foods, ["coriander"], index, english).Select(b => b.Name));
    }

    [Fact]
    public void TakenBack_KeepsItsSideWhileThereAreSigns_AndClaimsNothingAfterwards()
    {
        IReadOnlyList<IngredientInfo> index = [new("lachs", "Lachs", null, 4)];

        Assert.False(Assert.Single(TasteBubble.Of([new("lachs", -0.5, TakenBack: true)], [], index, ContentLanguage.Original)).Liked);
        Assert.Null(Assert.Single(TasteBubble.Of([new("lachs", 0, TakenBack: true)], [], index, ContentLanguage.Original)).Liked);
    }

    [Fact]
    public void Form_ReadsWhatWasUnticked_AndKeepsTheStoredOnesWithoutAnyShown()
    {
        Assert.Equal(["lachs"], TasteBubble.TakenBackIn(["pilz", "lachs"], ["pilz"]));
        Assert.Equal([], TasteBubble.TakenBackIn(["pilz"], ["pilz"]));
        Assert.Null(TasteBubble.TakenBackIn([], []));
    }
}
