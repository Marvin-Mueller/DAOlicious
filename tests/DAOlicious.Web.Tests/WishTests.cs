using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>A wish typed into the recipe search (docs/features/one-field.md): what it leaves of the list.</summary>
public sealed class WishTests
{
    private static readonly IReadOnlyDictionary<string, RecipeExtras> NoExtras = new Dictionary<string, RecipeExtras>();

    private static readonly RecipeListItem[] Recipes =
    [
        Dish("pan", "Zucchinipfanne", 20, oven: false, FoodTraits.None, "zucchini", "zwiebel"),
        Dish("gratin", "Zucchinigratin", 25, oven: true, FoodTraits.Milk, "zucchini", "sahne"),
        Dish("stew", "Zucchinieintopf", 90, oven: false, FoodTraits.Milk, "zucchini", "sahne"),
        Dish("old", "Zucchini nach Oma", 20, oven: null, null, "zucchini"),
        Dish("quickcake", "Schneller Apfelkuchen", 70, oven: true, FoodTraits.Gluten | FoodTraits.Egg, "apfel", "mehl", "ei"),
    ];

    private static RecipeListItem Dish(string id, string title, int minutes, bool? oven, FoodTraits? traits, params string[] foods) =>
        new(id, title, "", Verdict.Green, false, [], HasLegacyFlags: traits is null, TotalTimeMinutes: minutes,
            Ingredients: foods, Traits: traits, CanonicalNames: foods, Oven: oven);

    private static RecipeListView View(string text, string language = "de", RecipeListView? with = null) =>
        new WishReader(new Rated()).Read((with ?? new RecipeListView()) with { Query = text }, UiLanguage.Find(language)!);

    private static string[] Ids(RecipeListView view, IReadOnlyList<PantryItem>? pantry = null) =>
        [.. view.Apply(Recipes, NoExtras, pantry: pantry).Select(r => r.Id).Order(StringComparer.Ordinal)];

    [Theory]
    [InlineData("schnell, ohne Ofen, mit Zucchini", "pan")]
    [InlineData("Zucchini aus dem Ofen", "gratin")]
    [InlineData("Zucchini unter 2 Stunden ohne Zwiebeln", "gratin old stew")]
    [InlineData("vegetarisch mit Zucchini", "gratin pan stew")]
    [InlineData("Zucchini oder Apfel, bis 30 Minuten", "gratin old pan")]
    public void A_wish_keeps_what_fits_every_part(string text, string ids) =>
        Assert.Equal(ids, string.Join(" ", Ids(View(text))));

    /// <summary>Either diet is enough, and a dish without a stored answer is not.</summary>
    [Fact]
    public void One_of_two_wishes_is_enough() =>
        Assert.Equal(["gratin", "old", "pan", "quickcake"], Ids(View("aus dem Ofen oder bis 20 Minuten")));

    /// <summary>"Parsnips" is known only from translations: a recipe that has none may well contain them.</summary>
    [Fact]
    public void A_foreign_food_is_not_ruled_out_where_nothing_is_translated()
    {
        var found = View("without parsnips", "en").Apply(
            [
                Dish("plain", "Pastinakensuppe", 20, false, FoodTraits.None, "pastinake"),
                Dish("with", "Ofengemüse", 20, false, FoodTraits.None, "pastinake") with { TranslatedNames = ["parsnips"] },
                Dish("free", "Karottensuppe", 20, false, FoodTraits.None, "karotte") with { TranslatedNames = ["carrot"] },
            ], NoExtras);
        Assert.Equal(["free"], found.Select(r => r.Id));
    }

    [Theory]
    [InlineData("Zucchini, sahne- und eifrei", "pan")]
    [InlineData("Zucchini, ohne Ofen, Sahne", "pan")]
    public void Foods_to_leave_out_stay_out(string text, string ids) =>
        Assert.Equal(ids, string.Join(" ", Ids(View(text))));

    /// <summary>The rating answers, not the name: nobody typed "Sahne", and a recipe with an old rating promises nothing.</summary>
    [Theory]
    [InlineData("Zucchini ohne Milch")]
    [InlineData("Zucchini milchfrei")]
    [InlineData("Zucchini ohne Laktose")]
    public void Without_a_substance_asks_the_stored_rating(string text) => Assert.Equal(["pan"], Ids(View(text)));

    [Fact]
    public void A_dish_of_that_very_name_is_found_however_long_it_takes()
    {
        Assert.Contains("quickcake", Ids(View("schneller Apfelkuchen")));
        Assert.DoesNotContain("quickcake", Ids(View("schneller Apfelkuchen ohne Ei")));
    }

    [Fact]
    public void What_is_at_home_follows_the_pantry_rule()
    {
        PantryItem[] pantry = [new(ShoppingList.KeyOf("Apfel"), "Apfel", [], "other", new DateOnly(2026, 1, 5))];
        Assert.Equal(["quickcake"], Ids(View("mit dem, was da ist"), pantry));
    }

    [Fact]
    public void An_ordinary_search_has_no_wish()
    {
        Assert.Null(View("Zucchini").Wish);
        Assert.Equal("Zucchini", View("etwas mit Zucchini").SearchWords);
    }

    /// <summary>The address keeps the words; a changed text drops what was read from the old one.</summary>
    [Fact]
    public void A_wish_belongs_to_its_text()
    {
        var view = View("schnell, ohne Ofen");
        Assert.Equal(2, view.NarrowingCount);
        Assert.Equal("/recipes?q=ohne%20Ofen", view.WithoutPart(view.Wish!.Sentence.Parts[0]).Url());
        Assert.Null((view with { Query = "Lasagne" }).Wish);

        // "Mit dem" alone is nothing to search for.
        var pantry = View("Mit dem, was da ist");
        Assert.Null(pantry.WithoutPart(Assert.Single(pantry.Wish!.Sentence.Parts)).Query);
    }

    /// <summary>The filter sheet counts what the list shows.</summary>
    [Fact]
    public void Counts_follow_the_wish()
    {
        var counts = RecipeFilterCounts.Of(View("ohne Ofen mit Zucchini"), Recipes, [], NoExtras, null, null, null);
        Assert.Equal(2, counts.Total);
        Assert.Equal(1, counts.For("time", "30"));
    }

    /// <summary>A chip nobody understands would teach the field wrong.</summary>
    [Fact]
    public void Every_example_is_understood_in_every_language()
    {
        foreach (var language in UiLanguage.All)
        {
            var texts = Texts.For(language);
            foreach (var example in AskStarters.Examples)
            {
                var wish = View(texts.Text(example), language.Code).Wish;
                Assert.True(wish is { Count: 1, Words: null } && wish.Sentence.Parts.Count == 1, $"{language.Code}: {texts.Text(example)}");
            }
        }
    }

    /// <summary>Rates like the app: a recipe with an avoided trait is not green.</summary>
    private sealed class Rated : IRecipeQuery
    {
        public IReadOnlyList<RecipeListItem> Query(RecipeFilter filter)
        {
            var person = filter.Audience!.Single();
            var avoid = person.Avoid | (person.LactoseActive ? FoodTraits.Milk : FoodTraits.None);
            return [.. Recipes.Select(r => ((r.Traits ?? FoodTraits.None) & avoid) == FoodTraits.None ? r : r with { Verdict = Verdict.Yellow })];
        }

        public RecipeDetail? GetById(string id, ContentLanguage? language = null) => null;

        public IReadOnlyList<string> IngredientNames(int max = 800) => [.. Recipes.SelectMany(r => r.CanonicalNames!).Distinct()];

        public IReadOnlyList<string> TranslatedIngredientNames(ContentLanguage language) => ["parsnips", "carrot"];
    }
}
