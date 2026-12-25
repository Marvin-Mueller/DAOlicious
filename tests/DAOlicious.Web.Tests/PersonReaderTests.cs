using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles.Words;

namespace DAOlicious.Web.Tests;

/// <summary>What the app understands about a person without asking anyone (docs/features/person-in-own-words.md).</summary>
public sealed class PersonReaderTests
{
    private static readonly string[] Kitchen = ["Erdbeeren", "Pilze", "Rote Bete"];

    /// <summary>Notation: "!" = to be looked at, "-" = starts switched off, "?" = something stayed open.</summary>
    private static string Read(string text, UiLanguage? language = null)
    {
        var reading = new PersonReader(Texts.For(language ?? UiLanguage.German), Kitchen).Read(text);
        var settings = reading.Proposals.Select(p => (p.Ticked ? "" : "-") + p.Key + (p.Check ? "!" : "")).Order(StringComparer.Ordinal);
        return string.Join(' ', settings) + (reading.Open.Count > 0 ? " ?" : "");
    }

    [Theory]
    [InlineData("Robin hat eine Laktoseintoleranz, vertr\u00E4gt keine N\u00FCsse und isst vegetarisch.", "diet:Vegetarian lactose trait:TreeNuts")]
    [InlineData("N\u00FCsse, Milch, Histamin", "histamine lactose! trait:Milk! trait:TreeNuts")]
    [InlineData("Milchallergie", "trait:Milk")]
    [InlineData("vegan", "diet:Vegan")]
    [InlineData("glutenfrei", "trait:Gluten")]
    [InlineData("Z\u00F6liakie", "trait:Gluten")]
    [InlineData("Allergisch gegen Haseln\u00FCsse und Erdn\u00FCsse", "trait:Hazelnut trait:Peanut")]
    [InlineData("vertr\u00E4gt keine Erdbeeren", "own:Erdbeeren")]
    [InlineData("Erdbeerallergie", "own:Erdbeere")]
    [InlineData("mag keine Pilze", "taste:Pilze")]
    [InlineData("Sellerieallergie, auch Spuren", "traces:Celery trait:Celery")]
    public void PlainWords_BecomeSettings(string text, string expected) => Assert.Equal(expected, Read(text));

    [Theory]
    [InlineData("vertr\u00E4gt Milch, aber keine N\u00FCsse", "-lactose! -trait:Milk! trait:TreeNuts")]
    [InlineData("keine N\u00FCsse, nur Erdn\u00FCsse gehen", "trait:Peanut! trait:TreeNuts! ?")]
    [InlineData("Keine Nussallergie", "trait:TreeNuts! ?")]
    [InlineData("nicht vegan", "diet:Vegan!")]
    [InlineData("Eier nur gekocht", "trait:Egg! ?")]
    [InlineData("vertr\u00E4gt kiene Erdn\u00FCsse", "trait:Peanut! ?")]
    [InlineData("Blubberallergie", " ?")]
    public void AnythingUnclear_IsToBeLookedAt(string text, string expected) => Assert.Equal(expected, Read(text));

    [Theory]
    [InlineData("Robin is lactose intolerant, can't eat nuts and is vegetarian", "diet:Vegetarian lactose trait:TreeNuts")]
    [InlineData("No strawberries", "own:Erdbeere")]
    [InlineData("gluten free", "trait:Gluten")]
    public void English(string text, string expected) => Assert.Equal(expected, Read(text, UiLanguage.English));

    [Theory]
    [InlineData("Robin es intolerante a la lactosa y no come nueces", "lactose trait:TreeNuts")]
    [InlineData("Soy vegetariano", "diet:Vegetarian")]
    public void Spanish(string text, string expected) => Assert.Equal(expected, Read(text, UiLanguage.Spanish));

    [Fact]
    public void AllergyThatOnlyGoesTogetherWithFoods_LeadsToThem_SwitchedOff()
    {
        var reading = new PersonReader(Texts.For(UiLanguage.German), []).Read("Hausstaubmilbenallergie");
        Assert.All(reading.Proposals, p => Assert.True(p is { Check: true, Ticked: false, Why: not null }));
        Assert.NotEmpty(reading.Proposals);
    }

    [Fact]
    public void QuoteIsWhatWasTyped() =>
        Assert.Equal("Haselnuss", Assert.Single(new PersonReader(Texts.For(UiLanguage.German), []).Read("allergisch auf Haselnuss").Proposals).Quote);

    /// <summary>The example in the empty field has to work, in every language of the app.</summary>
    [Theory]
    [MemberData(nameof(Languages))]
    public void TheExampleInTheField_IsUnderstood(string code) =>
        Assert.Equal(
            "diet:Vegetarian trait:Gluten trait:TreeNuts",
            Read(Texts.For(UiLanguage.Find(code)!)["People.Words.Placeholder"].Replace("z. B. ", "", StringComparison.Ordinal)
                .Replace("e.g. ", "", StringComparison.Ordinal).Replace("p. ej. ", "", StringComparison.Ordinal), UiLanguage.Find(code)));

    public static TheoryData<string> Languages() => [.. UiLanguage.All.Select(l => l.Code)];

    [Fact]
    public void EveryChoiceHasWords() => Assert.Empty(PersonChoice.Fixed.Except(PersonVocabulary.Settings));
}
