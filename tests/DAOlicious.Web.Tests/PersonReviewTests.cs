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
