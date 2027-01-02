using DAOlicious.Data;
using Xunit;

namespace DAOlicious.Data.Tests;

/// <summary>What a typed wish is understood as (docs/features/one-field.md).</summary>
public class RecipeSentenceTests
{
    private static readonly string[] Foods =
        ["milch", "eier", "nüsse", "zwiebeln", "zucchini", "tomaten", "reis", "saure sahne", "milk", "eggs", "gluten", "leche"];

    private static RecipeSentence Read(string text, string language = "de") => RecipeSentence.Read(
        text, RecipeWords.For(language), word => Foods.Contains(word, StringComparer.OrdinalIgnoreCase),
        word => word.StartsWith("glutenfrei", StringComparison.OrdinalIgnoreCase) ? "Gluten" : null);

    /// <summary>Parts as "Kind:word" and the groups of search words, in one line each.</summary>
    private static (string Parts, string Words) Of(string text, string language = "de")
    {
        var read = Read(text, language);
        return (
            string.Join(" ", read.Parts.Select(p => p.Minutes > 0 ? $"{p.Kind}:{p.Minutes}" : $"{p.Kind}:{p.Word}".TrimEnd(':'))),
            string.Join(" ", read.Words.Select(w => string.Join("|", w))));
    }

    [Theory]
    [InlineData("schnell, ohne Ofen, mit Zucchini", "Time:30 NoOven", "Zucchini")]
    [InlineData("Ich möchte heute Abend etwas Schnelles mit Zucchini", "Time:30", "Zucchini")]
    [InlineData("unter 45 Minuten", "Time:45", "")]
    [InlineData("in 1,5 Stunden", "Time:90", "")]
    [InlineData("in einer halben Stunde", "Time:30", "")]
    [InlineData("Auflauf aus dem Ofen", "Oven", "Auflauf")]
    [InlineData("vegane Suppe", "Diet:vegan", "Suppe")]
    [InlineData("glutenfreier Kuchen", "Without:Gluten", "Kuchen")]
    [InlineData("histaminarm", "Without:Histamin", "")]
    [InlineData("mit dem was da ist", "Pantry", "")]
    [InlineData("was wir noch zuhause haben", "Pantry", "")]
    [InlineData("saisonal", "Season", "")]
    [InlineData("Mit dem, wo dehei isch", "Pantry", "")]
    [InlineData("Lieblingsrezepte mit Reis", "Favorite", "Reis")]
    [InlineData("Zucchini oder Tomaten, schnell", "Time:30", "Zucchini|Tomaten")]
    [InlineData("einfacher Nachtisch", "Unread:einfacher Category:dessert", "")]
    public void A_wish_is_sorted_into_parts_and_words(string text, string parts, string words) =>
        Assert.Equal((parts, words), Of(text));

    [Theory]
    [InlineData("ohne Milch, Eier und Nüsse", "Without:Milch Without:Eier Without:Nüsse", "")]
    [InlineData("ohne Milch und ohne Ofen", "Without:Milch NoOven", "")]
    [InlineData("ohne Milch oder Eier", "Without:Milch Without:Eier", "")]
    [InlineData("ohne saure Sahne mit Reis", "Without:saure Sahne", "Reis")]
    [InlineData("Reis ohne Zwiebeln, schnell", "Without:Zwiebeln Time:30", "Reis")]
    public void A_list_behind_without_goes_on(string text, string parts, string words) =>
        Assert.Equal((parts, words), Of(text));

    /// <summary>"Ohne Xyz" with a word nobody knows must not look like a promise.</summary>
    [Fact]
    public void Without_something_unknown_is_shown_as_not_understood() =>
        Assert.Equal(("Unread:ohne Xyzzy", "Reis"), Of("Reis ohne Xyzzy"));

    [Theory]
    [InlineData("Lasagne")]
    [InlineData("Spaghetti Carbonara")]
    [InlineData("zucchini")]
    [InlineData("")]
    [InlineData(null)]
    public void An_ordinary_search_stays_one(string? text)
    {
        var read = Read(text!);
        Assert.True(read.IsPlain);
        Assert.Empty(read.Parts);
    }

    /// <summary>More than an hour is a wish nothing answers, not a limit of an hour.</summary>
    [Fact]
    public void Longer_than_is_no_limit() => Assert.Equal(WishKind.Unread, Assert.Single(Read("länger als 60 Minuten").Parts).Kind);

    [Theory]
    [InlineData("quick, no oven, with zucchini", "en", "Time:30 NoOven", "zucchini")]
    [InlineData("without milk and eggs", "en", "Without:milk Without:eggs", "")]
    [InlineData("gluten free cake", "en", "Without:gluten", "cake")]
    [InlineData("rápido, sin horno, con calabacín", "es", "Time:30 NoOven", "calabacín")]
    [InlineData("schnäll, ohni Ofe", "de", "Time:30 NoOven", "")]
    public void Every_language_has_its_words(string text, string language, string parts, string words) =>
        Assert.Equal((parts, words), Of(text, language));

    [Theory]
    [InlineData("schnell, ohne Ofen, mit Zucchini", 0, "ohne Ofen, mit Zucchini")]
    [InlineData("schnell, ohne Ofen, mit Zucchini", 1, "schnell, mit Zucchini")]
    [InlineData("vegan", 0, "")]
    public void A_part_can_be_taken_out_of_the_text(string text, int part, string rest) =>
        Assert.Equal(rest, RecipeSentence.Without(text, Read(text).Parts[part]));

    /// <summary>Taking out the first of a list must leave the others behind "ohne".</summary>
    [Fact]
    public void The_rest_of_a_list_keeps_its_without()
    {
        const string text = "ohne Milch, Eier";
        var rest = RecipeSentence.Without(text, Read(text).Parts[0]);
        Assert.Equal("Without:Eier", Of(rest).Parts);
    }
}
