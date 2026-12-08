using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using DAOlicious.Domain;
using DAOlicious.Ingest.Cli;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>season_json (ADR 0039): month masks per seasonal line and per recipe.</summary>
public class SeasonOutputTests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    private static JsonNode Process(SeasonCalendar? seasons, params IngredientInputDto[] ingredients)
    {
        var output = new IngestProcessor(Kb, Kb, seasons: seasons).Process(
            new RecipeInputDto("r1", "Test", "https://example.org/r1", ingredients));
        return JsonNode.Parse(JsonSerializer.Serialize(output, Options))!;
    }

    private static readonly IngredientInputDto Asparagus = new("500 g Spargel", "spargel", 500, "g", "defining");
    private static readonly IngredientInputDto Tomato = new("2 Tomaten", "tomate", 2, null, "defining");
    private static readonly IngredientInputDto Parsley = new("Petersilie", "petersilie", null, null, "garnish");
    private static readonly IngredientInputDto Salt = new("Salz", "salz", null, null, "supporting");

    [Fact]
    public void SeasonalDefiningLines_RecipeMaskIsTheMonthsAllAreFresh()
    {
        var season = Process(SeasonCalendar.LoadEmbedded(), Asparagus, Salt, Tomato)["season"]!["CH"]!;
        Assert.Equal(SeasonMask.Of([6]), season["recipe"]!.GetValue<int>());
        var lines = season["lines"]!.AsObject();
        Assert.Equal(["0", "2"], lines.Select(l => l.Key));
        Assert.Equal(SeasonMask.Of([4, 5, 6]), lines["0"]!.GetValue<int>());
    }

    [Fact]
    public void OnlyNonDefiningSeasonalLines_RecipeIsLeftOut()
    {
        var garnish = Asparagus with { Role = "garnish" };
        var season = Process(SeasonCalendar.LoadEmbedded(), garnish, Salt)["season"]!["CH"]!.AsObject();
        Assert.False(season.ContainsKey("recipe"));
        _ = Assert.Single(season["lines"]!.AsObject());
    }

    [Fact]
    public void NoSeasonalLine_OrNoCalendar_SeasonIsLeftOut()
    {
        Assert.False(Process(SeasonCalendar.LoadEmbedded(), Salt, Parsley).AsObject().ContainsKey("season"));
        Assert.False(Process(null, Asparagus).AsObject().ContainsKey("season"));
    }

    [Theory]
    [InlineData("1 Dose Tomaten", "tomate", "dose")]
    [InlineData("1 Dose Bohnen", "bohne", "dose")]
    [InlineData("200 g Erbsen, tiefgekühlt", "erbse", "g")]
    [InlineData("1 Glas Rote Bete", "rote bete", "glas")]
    [InlineData("1 TL Paprika", "paprika", "tl")]
    [InlineData("1 TL Sellerie (gemahlen)", "sellerie", "tl")]
    [InlineData("300 g TK-Spinat", "spinat", "g")]
    [InlineData("50 g getrocknete Aprikosen", "aprikose", "g")]
    public void PreservedFrozenDriedOrSpoonedLines_AreNeverInSeason(string raw, string canonical, string unit)
    {
        var line = new IngredientInputDto(raw, canonical, 1, unit, "defining");
        Assert.False(Process(SeasonCalendar.LoadEmbedded(), line, Salt).AsObject().ContainsKey("season"));
    }

    [Fact]
    public void FreshLineOfTheSameProduce_StaysSeasonal()
    {
        var line = new IngredientInputDto("400 g Tomaten", "tomate", 400, "g", "defining");
        Assert.Equal(SeasonMask.Of([6, 7, 8, 9]), Process(SeasonCalendar.LoadEmbedded(), line)["season"]!["CH"]!["recipe"]!.GetValue<int>());
    }
}
