using DAOlicious.Domain;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>Stored translations and knowledge-base names are picked at runtime, never made.</summary>
public sealed class RecipeTranslationTests : IDisposable
{
    private const string Cs = "Data Source=test_recipe_translations;Mode=Memory;Cache=Shared";

    private static readonly ContentLanguage English = new(["en"]);
    private static readonly ContentLanguage Zurich = new(["gsw-zh", "de-CH"], SwissSpelling: true);

    private readonly SqliteConnection _connection = new(Cs);
    private readonly SqliteRecipeQuery _query = new(Cs);

    public RecipeTranslationTests()
    {
        _connection.Open();
        _connection.Execute("""
            CREATE TABLE recipes (
                id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL, verdict INTEGER NOT NULL,
                has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                instructions_json TEXT NOT NULL DEFAULT '[]', prep_time_minutes INTEGER, cook_time_minutes INTEGER,
                rest_time_minutes INTEGER, total_time_minutes INTEGER, image_path TEXT, flags_version INTEGER,
                ingested_at TEXT NOT NULL)
            """);
        _connection.Execute("""
            CREATE TABLE recipe_translations (
                recipe_id TEXT NOT NULL, lang TEXT NOT NULL, title TEXT NOT NULL, ingredients_json TEXT NOT NULL,
                instructions_json TEXT NOT NULL, source_hash TEXT NOT NULL, PRIMARY KEY (recipe_id, lang))
            """);

        var ingredients = JsonSerializer.Serialize(new[]
        {
            new { raw = "200 ml Sahne", canonical_name = "sahne", amount = (double?)200, unit = "ml", role = "Supporting" },
            new { raw = "1 Prise Muskat", canonical_name = "muskat", amount = (double?)1, unit = "Prise", role = "Garnish" },
        });
        const string flags = """
            [{"display_name":"Sahne (Rahm)","canonical_name":"sahne","role":"Supporting","histamine_class":"WellTolerated",
              "mechanisms":[],"freshness_dependent":false,"lactose":"High",
              "display_names":{"en":"Cream","es":"Nata","de-CH":"Rahm"},
              "suggested_substitution":{"to_display":"Laktosefreie Sahne","context":"Any","quality":"Equivalent",
                "note":"Laktosefrei erhältlich, geschmacklich identisch.",
                "to_display_names":{"en":"Lactose-free cream","de-CH":"Laktosefreier Rahm"},
                "note_names":{"en":"Available lactose-free, tastes the same."}}}]
            """;
        _connection.Execute("""
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json,
                                 instructions_json, flags_version, ingested_at)
            VALUES ('gratin', 'Großes Gratin', 'manual', 1, 0, @ing, @flags, '["Alles backen.","Heiß servieren."]', 3, 'x'),
                   ('apfel', 'Apfelmus', 'manual', 0, 0, '[]', '[]', '[]', 3, 'x')
            """, new { ing = ingredients, flags });
        _connection.Execute("""
            INSERT INTO recipe_translations VALUES ('gratin', 'en', 'Big gratin',
                '[{"text":"200 ml cream","item":"cream"},{"text":"1 pinch of nutmeg","item":"nutmeg"}]',
                '["Bake everything.","Serve hot."]', 'h')
            """);
    }

    /// <inheritdoc/>
    public void Dispose() => _connection.Dispose();

    [Fact]
    public void TranslatedIngredientNames_AreTheStoredItems()
    {
        Assert.Equal(["cream", "nutmeg"], _query.TranslatedIngredientNames(English).Order());
        Assert.Empty(_query.TranslatedIngredientNames(new ContentLanguage([])));
    }

    [Fact]
    public void Original_IsUnchanged()
    {
        var recipe = _query.GetById("gratin")!;

        Assert.Equal("Großes Gratin", recipe.Title);
        Assert.Equal("Sahne (Rahm)", recipe.Flags[0].DisplayName);
        Assert.False(recipe.IsTranslated);
    }

    [Fact]
    public void English_UsesStoredTranslationAndNames()
    {
        var recipe = _query.GetById("gratin", English)!;

        Assert.True(recipe.IsTranslated);
        Assert.Equal("Big gratin", recipe.Title);
        Assert.Equal("1 pinch of nutmeg", recipe.Ingredients[1].RawText);
        Assert.Equal("cream", recipe.Ingredients[0].Item);
        Assert.Equal("muskat", recipe.Ingredients[1].CanonicalName);
        Assert.Equal(["Bake everything.", "Serve hot."], recipe.Instructions);
        Assert.Equal("Cream", recipe.Flags[0].DisplayName);
        Assert.Equal("Lactose-free cream", recipe.Flags[0].SuggestedSubstitution!.ToDisplay);
        Assert.Equal("Available lactose-free, tastes the same.", recipe.Flags[0].SuggestedSubstitution!.Note);
    }

    [Theory]
    [InlineData("nutmeg")]  // translated ingredient
    [InlineData("big gratn")] // translated title with a typo
    [InlineData("muskat")]  // original ingredient still works
    [InlineData("grosses")] // original title still works
    public void English_SearchFindsTranslatedAndOriginalWords(string query)
    {
        var item = Assert.Single(_query.Query(new RecipeFilter(HideRed: false, Language: English)), r => r.Id == "gratin");

        Assert.True(RecipeSearch.Parse(query).Score(item.Title, item.Ingredients) > 0);
    }

    [Fact]
    public void Verdict_DoesNotDependOnLanguage()
    {
        Assert.Equal(_query.GetById("gratin")!.Verdict, _query.GetById("gratin", English)!.Verdict);
    }

    [Fact]
    public void SwissDialect_UsesSwissTermsAndSpelling_WithoutTranslation()
    {
        var recipe = _query.GetById("gratin", Zurich)!;

        Assert.False(recipe.IsTranslated);
        Assert.Equal("Grosses Gratin", recipe.Title);
        Assert.Equal("Heiss servieren.", recipe.Instructions[1]);
        Assert.Equal("Rahm", recipe.Flags[0].DisplayName);
        Assert.Equal("Laktosefreier Rahm", recipe.Flags[0].SuggestedSubstitution!.ToDisplay);
    }

    [Fact]
    public void SwissDialect_UsesStoredDialectTextAndSwissNames()
    {
        _connection.Execute("""
            INSERT INTO recipe_translations VALUES ('gratin', 'gsw-zh', 'Grosses Gratin uf Züritüütsch',
                '[{"text":"200 ml Rahm","item":"Rahm"},{"text":"1 Prise Muskat","item":"Muskat"}]',
                '["Alles bache.","Heiss serviere."]', 'h')
            """);

        var recipe = _query.GetById("gratin", Zurich)!;

        Assert.True(recipe.IsTranslated);
        Assert.Equal("Grosses Gratin uf Züritüütsch", recipe.Title);
        Assert.Equal("Rahm", recipe.Ingredients[0].Item);
        Assert.Equal(["Alles bache.", "Heiss serviere."], recipe.Instructions);
        Assert.Equal("Rahm", recipe.Flags[0].DisplayName);
        Assert.Equal("Grosses Gratin", _query.GetById("gratin", new ContentLanguage(["gsw-be", "de-CH"], SwissSpelling: true))!.Title);
    }

    [Fact]
    public void MissingTranslation_FallsBackToGerman()
    {
        var spanish = new ContentLanguage(["es"]);

        var recipe = _query.GetById("apfel", spanish)!;

        Assert.Equal("Apfelmus", recipe.Title);
        Assert.False(recipe.IsTranslated);
        Assert.Equal("Nata", _query.GetById("gratin", spanish)!.Flags[0].DisplayName);
    }

    [Fact]
    public void List_CarriesTranslatedItemsForTastes()
    {
        var items = _query.Query(new RecipeFilter(HideRed: false, Language: English));
        var gratin = Assert.Single(items, r => r.Id == "gratin");
        var robin = new PersonProfile("a", "Robin", IntoleranceSettings.Default, ["nutmeg"]);

        Assert.Equal(["cream", "nutmeg"], gratin.TranslatedNames);
        Assert.Null(Assert.Single(items, r => r.Id == "apfel").TranslatedNames);
        Assert.Null(Assert.Single(_query.Query(new RecipeFilter(HideRed: false)), r => r.Id == "gratin").TranslatedNames);
        Assert.Equal("nutmeg", Assert.Single(TasteRule.Find([robin], gratin.CanonicalNames ?? [], gratin.TranslatedNames)).Ingredient);
    }

    [Fact]
    public void List_ShowsTranslatedTitlesAndNames()
    {
        var items = _query.Query(new RecipeFilter(HideRed: false, Language: English));

        Assert.Contains(items, r => r.Title == "Big gratin" && r.FlagSummary.Contains("Cream"));
        Assert.Contains(items, r => r.Title == "Apfelmus");
    }

    [Fact]
    public void ShoppingList_UsesTranslatedItem()
    {
        var recipe = _query.GetById("gratin", English)!;

        var entries = ShoppingList.FromRecipe(recipe, [], () => Guid.NewGuid().ToString("N"));

        Assert.Equal(["Cream", "Nutmeg"], entries.Select(e => e.Name));
    }

    [Fact]
    public void Localize_TranslatesEveryAlternative()
    {
        var names = new Dictionary<string, string> { ["en"] = "Lactose-free cream" };
        var sub = new SubstitutionDto("Laktosefreie Sahne", "Any", "Equivalent", "", ToDisplayNames: names);
        var flag = new FlaggedIngredientDto("Sahne", "Supporting", "WellTolerated", [], false, "High", sub, Alternatives: [sub]);

        var localized = RecipeTranslations.Localize(flag, English);

        Assert.Equal("Lactose-free cream", localized.SuggestedSubstitution!.ToDisplay);
        Assert.Equal("Lactose-free cream", Assert.Single(localized.Alternatives!).ToDisplay);
    }
}
