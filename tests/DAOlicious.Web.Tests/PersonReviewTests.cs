using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles.Words;

namespace DAOlicious.Web.Tests;

/// <summary>The app's own reading and the answer of the ingest check each other (docs/features/person-in-own-words.md).</summary>
public sealed class PersonReviewTests
{
    private static readonly PersonReader Reader = new(Texts.For(UiLanguage.German), []);

    private static PersonWordsItem Item(string choice, string quote, string food = "", bool sure = true, bool traces = false) =>
        new(choice, food, traces, sure, quote);

    private static PersonWordsAnswer Answer(bool asked, string[] lines, PersonWordsItem[] items, params string[] left) => new(1, asked, lines, items, left);

    private static string[] Keys(PersonReading reading) => [.. reading.Proposals.Select(p => p.Key + (p.Check ? "!" : "")).Order(StringComparer.Ordinal)];

    [Fact]
    public void OnlyOpenSentences_AreEverSent_WithoutTheName() =>
        Assert.Equal(["reagiert auf Blubber"], PersonReview.Unread(Reader, "Robin reagiert auf Blubber. Milchallergie.", null));

    [Theory]
    [InlineData("Anne-Marie reagiert auf Blubber")]
    [InlineData("Anna Lena reagiert auf Blubber")]
    public void ADoubleName_IsNotSentEither(string text) =>
        Assert.Equal(["reagiert auf Blubber"], PersonReview.Unread(Reader, text, null));

    /// <summary>However the statements are joined, the name does not come back into the text.</summary>
    [Theory]
    [InlineData("Luca vertr\u00E4gt N\u00FCsse nur roh. Reagiert stark darauf", "vertr\u00E4gt N\u00FCsse nur roh. Reagiert stark darauf")]
    [InlineData("Luca vertr\u00E4gt N\u00FCsse nur roh. Luca reagiert stark darauf", "vertr\u00E4gt N\u00FCsse nur roh. reagiert stark darauf")]
    [InlineData("Mein Sohn Luca vertr\u00E4gt Blubber nicht", "Mein Sohn vertr\u00E4gt Blubber nicht")]
    [InlineData("Mein Sohn Luca: N\u00FCsse nur roh", "Mein Sohn: N\u00FCsse nur roh")]
    public void TheNameOfAJoinedStatement_IsNotSent(string text, string sent) =>
        Assert.Equal([sent], PersonReview.Unread(Reader, text, null));

    [Fact]
    public void AnotherSettingForTheSameWords_TakesNoProposalAway()
    {
        var milk = PersonReview.Of(Reader, "Reagiert auf Milch und Blubber", Answer(asked: true, [], [Item("lactose", "Milch")]));
        var typed = PersonReview.Of(Reader, "Reagiert auf Meeresfr\u00FCchte und Blubber", Answer(asked: true, [], [Item("trait:Crustaceans", "Meeresfr\u00FCchte")]));
        var card = PersonReview.Of(Reader, "", Answer(asked: false, ["Meeresfr\u00FCchte +++"], [Item("trait:Crustaceans", "Meeresfr\u00FCchte")]));

        Assert.Equal(["lactose", "trait:Milk!"], Keys(milk));
        Assert.Equal(["trait:Crustaceans", "trait:Molluscs!"], Keys(typed));
        Assert.Equal(["trait:Crustaceans", "trait:Molluscs!"], Keys(card));
    }

    [Fact]
    public void TracesWithoutASetting_AreListed()
    {
        var card = PersonReview.Of(Reader, "", Answer(asked: false, ["Kiwi ++, kleinste Mengen"], [Item("avoid_food", "Kiwi", "Kiwi", traces: true)]));
        var unknown = PersonReview.Of(Reader, "", Answer(asked: false, [], [Item("avoid_food", "Kiwi", "Kiwi", traces: true)]));
        var typed = PersonReview.Of(Reader, "Kiwiallergie, auch Spuren. Reagiert auf Blubber", Answer(asked: true, [], [Item("trait:Egg", "Blubber")]));

        Assert.Equal(["Kiwi ++, kleinste Mengen"], card.TracesLeft);
        Assert.Equal(["Kiwi"], unknown.Open);
        Assert.Equal(["Kiwiallergie, auch Spuren"], typed.Open);
    }

    [Fact]
    public void OneFoundFood_DoesNotSettleTheWordsNextToIt()
    {
        var typed = PersonReview.Of(
            Reader, "Reagiert auf Haseln\u00FCsse und Filberts", Answer(asked: true, [], [Item("trait:Hazelnut", "Haseln\u00FCsse")]));
        var card = PersonReview.Of(Reader, "", Answer(asked: false, ["Haselnuss +++, Blubber ++"], [Item("trait:Hazelnut", "Haselnuss")]));

        Assert.Equal(["Reagiert auf Haseln\u00FCsse und Filberts"], typed.Open);
        Assert.Equal(["Haselnuss +++, Blubber ++"], card.Open);
    }

    [Fact]
    public void TracesTheModelLeftOut_AreStillProposed() =>
        Assert.Equal(
            ["traces:Peanut!", "trait:Peanut"],
            Keys(PersonReview.Of(Reader, "", Answer(asked: false, ["Erdnuss ++, auch Spuren"], [Item("trait:Peanut", "Erdnuss")]))));

    [Fact]
    public void AnAllergyTheModelTookForADislike_IsStillProposed() =>
        Assert.Equal(
            ["taste:Haselnuss", "trait:Hazelnut!"],
            Keys(PersonReview.Of(Reader, "", Answer(asked: false, ["Haselnuss +++"], [Item("dislike_food", "Haselnuss", "Haselnuss")]))));

    [Fact]
    public void WhatTheAppUnderstood_StaysWhenTheRestIsRead()
    {
        var reading = PersonReview.Of(
            Reader, "Laktoseintoleranz. Reagiert auf Filberts.", Answer(asked: true, [], [Item("trait:Hazelnut", "Filberts")]));

        Assert.Equal(["lactose", "trait:Hazelnut"], Keys(reading));
        Assert.Empty(reading.Open);
    }

    [Fact]
    public void AnAllergyTheModelMissed_IsStillProposed()
    {
        var reading = PersonReview.Of(Reader, "", Answer(asked: false, ["Haselnuss +++", "Sellerie ++"], [Item("trait:Hazelnut", "Haselnuss")]));

        Assert.Equal(["trait:Celery!", "trait:Hazelnut"], Keys(reading));
    }

    [Fact]
    public void ALineNobodyPlaced_IsListed()
    {
        var reading = PersonReview.Of(Reader, "", Answer(asked: false, ["Haselnuss +++", "Blubber +"], [Item("trait:Hazelnut", "Haselnuss")]));

        Assert.Equal(["Blubber +"], reading.Open);
    }

    [Fact]
    public void WhatTheModelSaysIsTolerated_IsListedAndNotProposed()
    {
        var reading = PersonReview.Of(Reader, "", Answer(asked: false, ["Erdnuss negativ"], [], "Erdnuss negativ"));

        Assert.Empty(reading.Proposals);
        Assert.Equal(["Erdnuss negativ"], reading.Open);
    }

    /// <summary>Someone typed it themselves: that the model placed the sentence nowhere is no reason to drop the food.</summary>
    [Fact]
    public void WhatTheModelLeavesOfTypedWords_IsStillProposed()
    {
        var reading = PersonReview.Of(
            Reader, "Vertr\u00E4gt N\u00FCsse, aber nicht roh", Answer(asked: true, [], [], "Vertr\u00E4gt N\u00FCsse, aber nicht roh"));

        Assert.Equal(["trait:TreeNuts!"], Keys(reading));
        Assert.Equal(["Vertr\u00E4gt N\u00FCsse, aber nicht roh"], reading.Open);
    }

    [Fact]
    public void AWordThatIsNotInTheText_AsksToBeChecked()
    {
        var proposal = Assert.Single(PersonReview.Of(Reader, "Reagiert auf Blubber", Answer(asked: true, [], [Item("trait:Egg", "Eier")])).Proposals);

        Assert.Equal(("trait:Egg", "", true), (proposal.Key, proposal.Quote, proposal.Check));
    }

    [Fact]
    public void AnUnknownSetting_IsListedInsteadOfDropped()
    {
        var reading = PersonReview.Of(
            Reader, "Reagiert auf Blubber und Kiwi", Answer(asked: true, [], [Item("trait:Moon", "Blubber"), Item("avoid_food", "Kiwi", "Kiwi, Mango")]));

        Assert.DoesNotContain(reading.Proposals, p => p.Key.Contains("Moon", StringComparison.Ordinal));
        Assert.Contains("Blubber", reading.Open);
        Assert.Contains("Kiwi", reading.Open);
    }

    [Fact]
    public void Traces_ComeWithTheirAllergy() =>
        Assert.Equal(
            ["traces:Peanut", "trait:Peanut"],
            Keys(PersonReview.Of(Reader, "", Answer(asked: false, ["Erdnuss, auch Spuren"], [Item("trait:Peanut", "Erdnuss", traces: true)]))));
}
