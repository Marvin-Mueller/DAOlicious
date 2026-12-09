using DAOlicious.Domain;
using Microsoft.Data.Sqlite;

namespace DAOlicious.Data.Tests;

/// <summary>
/// nutrition_json is read into the detail and summed with the substitute the party uses, the
/// same one the ingredient list shows (ADR 0031, wish 12d).
/// </summary>
public sealed class NutritionReadTests : IDisposable
{
    private const string Connection = "Data Source=test_nutrition_read;Mode=Memory;Cache=Shared";

    private const string Flags = """
        [{"display_name":"Sahne","role":"Supporting","histamine_class":"WellTolerated","mechanisms":[],
          "freshness_dependent":false,"lactose":"High","contains":["Milk"],"may_contain":[],"canonical_name":"sahne",
          "suggested_substitution":{"to_display":"Laktosefreie Sahne","context":"Any","quality":"Equivalent","note":"",
            "remaining":{"histamine_class":"WellTolerated","freshness_dependent":false,"lactose":"None","contains":["Milk"],"may_contain":[]}},
          "alternatives":[
            {"to_display":"Laktosefreie Sahne","context":"Any","quality":"Equivalent","note":"",
             "remaining":{"histamine_class":"WellTolerated","freshness_dependent":false,"lactose":"None","contains":["Milk"],"may_contain":[]}},
            {"to_display":"Haferrahm","context":"Any","quality":"Acceptable","note":"",
             "remaining":{"histamine_class":"WellTolerated","freshness_dependent":false,"lactose":"None","contains":[],"may_contain":[]}}]}]
        """;

    private const string Ingredients = """
        [{"raw":"800 g Kartoffeln","canonical_name":"kartoffel","amount":800,"unit":"g","role":"Defining"},
         {"raw":"200 ml Sahne","canonical_name":"sahne","amount":200,"unit":"ml","role":"Supporting"},
         {"raw":"1 Prise Salz","canonical_name":"salz","amount":1,"unit":"Prise","role":"Garnish"}]
        """;

    private const string Nutrition = """
        {"v":1,"coverage":1,"lines":[
          {"i":0,"g":800,"n":[616,0.8,0.2,132,6.4,16,16,0]},
          {"i":1,"g":200,"n":[584,60,38,6.4,6.4,0,4.8,0.2],"flag":0,"swaps":[[560,58,36,6,6,0,5,0.2],null]}],
         "skipped":[],"negligible":[2]}
        """;

    private static readonly IntoleranceSettings LactoseOnly = new(false, true, true);
    private static readonly IntoleranceSettings MilkAllergy = new(false, false, true, Avoid: FoodTraits.Milk);
    private static readonly IntoleranceSettings NoLimits = new(false, false, true);

    private readonly SqliteConnection _keepAlive = new(Connection);
    private readonly SqliteRecipeQuery _query = new(Connection);

    public NutritionReadTests()
    {
        _keepAlive.Open();
        using var cmd = _keepAlive.CreateCommand();
        cmd.CommandText = """
            DROP TABLE IF EXISTS recipes;
            CREATE TABLE recipes (
                id TEXT PRIMARY KEY, title TEXT NOT NULL, source_url TEXT NOT NULL, verdict INTEGER NOT NULL,
                has_unfixable_core INTEGER NOT NULL, ingredients_json TEXT NOT NULL, flags_json TEXT NOT NULL,
                instructions_json TEXT NOT NULL DEFAULT '[]', prep_time_minutes INTEGER, cook_time_minutes INTEGER,
                rest_time_minutes INTEGER, total_time_minutes INTEGER, image_path TEXT, ingested_at TEXT NOT NULL,
                servings INTEGER, nutrition_json TEXT);
            INSERT INTO recipes (id, title, source_url, verdict, has_unfixable_core, ingredients_json, flags_json, ingested_at, servings, nutrition_json)
            VALUES ('gratin', 'Gratin', 'manual', 1, 0, @ingredients, @flags, '2026-12-08', 4, @nutrition),
                   ('plain', 'Ohne Werte', 'manual', 0, 0, @ingredients, '[]', '2026-12-08', 4, NULL),
                   ('broken', 'Kaputt', 'manual', 0, 0, @ingredients, '[]', '2026-12-08', 4, '{"v":1,"lines":[{"i":0,"g":1,"n":[1,2]}]}'),
                   ('future', 'Neuer', 'manual', 0, 0, @ingredients, '[]', '2026-12-08', 4, '{"v":3,"lines":[]}'),
                   ('calcium', 'Mit Calcium', 'manual', 0, 0, @ingredients, '[]', '2026-12-08', 4,
                    '{"v":2,"coverage":1,"lines":[{"i":0,"g":800,"n":[616,0.8,0.2,132,6.4,16,16,0,48]},{"i":1,"g":200,"n":[584,60,38,6.4,6.4,0,4.8,0.2,150]}],"skipped":[],"negligible":[2]}');
            """;
        _ = cmd.Parameters.AddWithValue("@ingredients", Ingredients);
        _ = cmd.Parameters.AddWithValue("@flags", Flags);
        _ = cmd.Parameters.AddWithValue("@nutrition", Nutrition);
        _ = cmd.ExecuteNonQuery();
    }

    public void Dispose() => _keepAlive.Dispose();

    private NutritionPerServing For(params IntoleranceSettings[] audience) =>
        _query.GetById("gratin")!.EvaluatedFor(audience).NutritionPerServing(4)!;

    [Fact]
    public void StoredValues_AreRead()
    {
        var stored = _query.GetById("gratin")!.Nutrition!;

        Assert.Equal(2, stored.Lines.Count);
        Assert.Equal([2], stored.Negligible);
        Assert.Equal(0, stored.Lines[1].Flag);
        Assert.Null(stored.Lines[1].Swaps![1]);
    }

    [Fact]
    public void NobodyConcerned_CountsTheOriginal()
    {
        var result = For(NoLimits);

        Assert.Equal((616m + 584m) / 4, result.Values.EnergyKcal);
        Assert.Empty(result.Swapped);
    }

    [Fact]
    public void LactoseIntolerance_CountsTheLactoseFreeCream()
    {
        var result = For(LactoseOnly);

        Assert.Equal((616m + 560m) / 4, result.Values.EnergyKcal);
        Assert.Equal([1], result.Swapped);
        Assert.Equal(NutritionCertainty.Estimate, result.Certainty);
    }

    [Fact]
    public void MilkAllergy_PicksTheOatCream_WhichIsNotInTheTable()
    {
        var result = For(LactoseOnly, MilkAllergy);

        Assert.Equal([1], result.NotCounted);
        Assert.Equal(NutritionCertainty.None, result.Certainty);
    }

    [Fact]
    public void ChosenCandidates_FollowTheIngredientList()
    {
        Assert.Equal([0], RecipeEvaluation.ChosenCandidates(_query.GetById("gratin")!.Flags, [LactoseOnly]));
        Assert.Equal([1], RecipeEvaluation.ChosenCandidates(_query.GetById("gratin")!.Flags, [MilkAllergy]));
        Assert.Equal([null], RecipeEvaluation.ChosenCandidates(_query.GetById("gratin")!.Flags, [NoLimits]));
    }

    [Fact]
    public void Version2_ReadsCalcium_AndVersion1_LeavesItUnknown()
    {
        var calcium = _query.GetById("calcium")!.EvaluatedFor([NoLimits]).NutritionPerServing(4)!;

        Assert.Equal((48m + 150m) / 4, calcium.Values.Calcium);
        Assert.Equal((616m + 584m) / 4, calcium.Values.EnergyKcal);
        Assert.Null(For(NoLimits).Values.Calcium);
    }

    [Theory]
    [InlineData("plain")]
    [InlineData("broken")]
    [InlineData("future")]
    public void MissingMalformedOrNewerShape_GivesNoValues(string id)
    {
        var detail = _query.GetById(id)!;

        Assert.Null(detail.Nutrition);
        Assert.Null(detail.EvaluatedFor([LactoseOnly]).NutritionPerServing(4));
    }
}
