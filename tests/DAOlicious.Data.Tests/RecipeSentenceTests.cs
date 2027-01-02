using DAOlicious.Data;
using Xunit;

namespace DAOlicious.Data.Tests;

/// <summary>What a typed wish is understood as (docs/features/one-field.md).</summary>
public class RecipeSentenceTests
{
    private static readonly string[] Foods =
        ["milch", "ei", "eier", "nüsse", "zwiebeln", "zucchini", "tomaten", "reis", "sahne", "saure sahne", "crème fraîche", "snackgurken", "dessert wine",
            "milk", "egg", "eggs", "cream", "gluten", "laktose", "leche", "nata"];

    private static RecipeSentence Read(string text, string language = "de") => RecipeSentence.Read(
        text, RecipeWords.For(language), word => Foods.Contains(word, StringComparer.OrdinalIgnoreCase),
        word => Array.Find(["gluten", "laktose", "ei", "sahne", "milch"], f => word.StartsWith(f + "frei", StringComparison.OrdinalIgnoreCase)));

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
    [InlineData("glutenfreier Kuchen", "Without:gluten", "Kuchen")]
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

    /// <summary>However "without" is written, the food behind it is never one to search for.</summary>
    [Theory]
    [InlineData("ohne Ofen, Sahne", "NoOven Without:Sahne")]
    [InlineData("ohne Ofen und Sahne", "NoOven Without:Sahne")]
    [InlineData("ohne Backen, Sahne", "NoOven Without:Sahne")]
    [InlineData("nicht im Ofen", "NoOven")]
    [InlineData("sahne- und eifrei", "Without:sahne Without:ei")]
    [InlineData("gluten- und laktosefrei", "Without:gluten Without:laktose")]
    [InlineData("xyzzy-, sahne- und eifrei", "Unread:xyzzy Without:sahne Without:ei")]
    [InlineData("cream and egg free", "Without:cream Without:egg", "en")]
    [InlineData("milk, cream and egg-free", "Without:milk Without:cream Without:egg", "en")]
    [InlineData("ohne Eier & Sahne", "Without:Eier Without:Sahne")]
    [InlineData("ohne Eier/Sahne", "Without:Eier Without:Sahne")]
    [InlineData("ohne Ei Sahne", "Without:Ei Without:Sahne")]
    [InlineData("ohne Eier sowie Sahne", "Without:Eier Without:Sahne")]
    [InlineData("weder Eier noch Sahne", "Without:Eier Without:Sahne")]
    [InlineData("ohne jegliche Sahne", "Without:Sahne")]
    [InlineData("ohne irgendwelche frische Sahne", "Without:Sahne")]
    [InlineData("ohne viel Sahne", "Without:Sahne")]
    [InlineData("ohne Milch, Xyzzy, Eier", "Without:Milch Unread:Xyzzy Without:Eier")]
    [InlineData("ohne Milch, einfache Sahne", "Without:Milch Unread:einfache Without:Sahne")]
    [InlineData("ohne vegane Sahne", "Unread:ohne vegane Without:Sahne")]
    [InlineData("frei von Milch und Sahne", "Without:Milch Without:Sahne")]
    [InlineData("free from milk or cream", "Without:milk Without:cream", "en")]
    [InlineData("libre de gluten", "Without:gluten", "es")]
    [InlineData("sin leche ni nata", "Without:leche Without:nata", "es")]
    public void A_food_behind_without_is_never_searched_for(string text, string parts, string language = "de") =>
        Assert.Equal((parts, ""), Of(text, language));

    /// <summary>The same for any way to join two foods, with words around them that the reader knows or not.</summary>
    [Fact]
    public void No_list_behind_without_ends_in_a_search()
    {
        string[] joins = [", ", " ", " und ", " & ", "/", "; ", " + ", " oder ", " sowie ", ", auch ", " und frische ", " und einfache ", ", Xyzzy, ", ", Ofen, ", " bitte ", "\n"];
        foreach (var text in joins.SelectMany(j => joins.Select(k => $"schnell ohne Milch{j}Eier{k}Sahne, mit Reis")))
        {
            var read = Read(text);
            Assert.Equal("Reis", Assert.Single(Assert.Single(read.Words)));
            Assert.Equal(["Milch", "Eier", "Sahne"], read.Parts.Where(p => p.Kind == WishKind.Without).Select(p => p.Word));
        }
    }

    /// <summary>What is left after any chip is taken away still searches for none of the foods to leave out.</summary>
    [Theory]
    [InlineData("ohne Ofen, Sahne")]
    [InlineData("gluten- und laktosefrei, Kuchen")]
    [InlineData("ohne Milch, schnell, Kuchen")]
    [InlineData("ohne Xyzzy, Eier und Sahne, vegan, Kuchen")]
    [InlineData("ohne vegane Sahne")]
    [InlineData("milk, cream and egg free", "en")]
    public void Taking_out_any_part_keeps_the_others(string text, string language = "de")
    {
        var read = Read(text, language);
        foreach (var part in read.Parts)
        {
            var rest = Read(RecipeSentence.Without(text, part), language);
            Assert.Equal(
                read.Parts.Where(p => p != part && p.Kind != WishKind.Unread).Select(p => (p.Kind, p.Word)),
                rest.Parts.Where(p => p.Kind != WishKind.Unread).Select(p => (p.Kind, p.Word)));
            Assert.Equal(read.Words.SelectMany(w => w), rest.IsPlain ? [] : rest.Words.SelectMany(w => w));
        }
    }

    [Theory]
    [InlineData("ohne Nüsse, vegan", "Without:Nüsse Diet:vegan", "")]
    [InlineData("ohne Nüsse, saisonal, Suppe", "Without:Nüsse Season", "Suppe")]
    [InlineData("ohne Nüsse, Dessert", "Without:Nüsse Category:dessert", "")]
    [InlineData("ohne Nüsse, histaminarm", "Without:Nüsse Without:Histamin", "")]
    [InlineData("ohne Nüsse, mit dem was da ist", "Without:Nüsse Pantry", "")]
    [InlineData("ohne Nüsse in 20 Minuten", "Without:Nüsse Time:20", "")]
    public void A_wish_ends_the_list(string text, string parts, string words) => Assert.Equal((parts, words), Of(text));

    [Theory]
    [InlineData("1/2 Stunde", 30)]
    [InlineData("½ Stunde", 30)]
    [InlineData("1 1/2 Stunden", 90)]
    [InlineData("1½ Stunden", 90)]
    [InlineData("1,25 Stunden", 75)]
    [InlineData("1:30 h", 90)]
    [InlineData("1 h 30", 90)]
    [InlineData("bis 1 Stunde 30 Minuten", 90)]
    [InlineData("bis eine Stunde und 15 Minuten", 75)]
    [InlineData("nicht mehr als 30 Minuten", 30)]
    [InlineData("nicht länger als eine halbe Stunde", 30)]
    [InlineData("20-30 Minuten", 30)]
    [InlineData("20 bis 30 Minuten", 30)]
    [InlineData("in an hour and a half", 90, "en")]
    [InlineData("1 hour and a half", 90, "en")]
    [InlineData("2 and a half hours", 150, "en")]
    [InlineData("not more than 30 minutes", 30, "en")]
    [InlineData("no longer than an hour", 60, "en")]
    [InlineData("una hora y media", 90, "es")]
    public void A_time_limit_is_read_whole(string text, int minutes, string language = "de") =>
        Assert.Equal(($"Time:{minutes}", ""), Of(text, language));

    /// <summary>A word of a wish inside a dish or a food is no wish.</summary>
    [Theory]
    [InlineData("Snackgurken")]
    [InlineData("Dessertcreme")]
    [InlineData("Blitzkuchen")]
    [InlineData("Schnellkochtopf")]
    [InlineData("Lieblingskuchen")]
    [InlineData("dessert wine", "en")]
    public void A_dish_that_begins_like_a_wish_is_searched(string text, string language = "de") => Assert.True(Read(text, language).IsPlain);

    [Theory]
    [InlineData("vegetarisch oder vegan", "Diet:vegetarisch Diet:vegan", "")]
    [InlineData("Pizza oder eine Lasagne", "", "Pizza|Lasagne")]
    [InlineData("Crème fraîche oder saure Sahne", "", "Crème fraîche|saure Sahne")]
    [InlineData("Nudeln Zucchini oder Tomaten", "", "Nudeln Zucchini|Tomaten")]
    [InlineData("Pizza oder vegan", "Unread:oder Diet:vegan", "Pizza")]
    public void Either_of_two(string text, string parts, string words) => Assert.Equal((parts, words), Of(text));

    /// <summary>Two wishes joined by "oder" are marked, and one of three can go without the others becoming "and".</summary>
    [Fact]
    public void Either_of_two_wishes_is_enough()
    {
        const string text = "vegetarisch oder vegan oder schnell";
        var read = Read(text);
        Assert.Equal([false, true, true], read.Parts.Select(p => p.Or));
        foreach (var part in read.Parts)
        {
            Assert.Equal([false, true], Read(RecipeSentence.Without(text, part)).Parts.Select(p => p.Or));
        }
    }
}
