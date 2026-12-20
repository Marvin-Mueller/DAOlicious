using System.Text.Json;
using System.Text.Json.Nodes;
using DAOlicious.Ingest.Cli;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>
/// The ingest CLI rates a recipe for a household with homemade links (ADR 0073, flags_version 9):
/// the linked line's own flags go, the homemade recipe's stored flags come with <c>via</c>.
/// </summary>
public class HomemadeOverlayTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    private static readonly IngredientInputDto Milk = new("200 ml Milch", "milch", 200, "ml", "supporting");
    private static readonly IngredientInputDto Rice = new("200 g Reis", "reis", 200, "g", "defining");

    private static RecipeInputDto Recipe(params IngredientInputDto[] lines) =>
        new("r1", "Test", "https://example.org/r1", lines, Servings: 4);

    private static FlagOutputDto StoredFlag(string canonical, string role = "defining", decimal? grams = null) =>
        new(canonical, role, "WellTolerated", [], false, "High", null, ["Milk"], [], [], canonical, Grams: grams);

    private static JsonObject Process(RecipeInputDto input) =>
        JsonNode.Parse(JsonSerializer.Serialize(new IngestProcessor(Kb, Kb).Process(input)))!.AsObject();

    [Fact]
    public void WithoutLinks_TheLineIsRatedAsBought()
    {
        var output = Process(Recipe(Milk, Rice));

        Assert.Contains(output["flags"]!.AsArray(), f => f!["canonical_name"]!.GetValue<string>() == "milch");
    }

    [Fact]
    public void CleanHomemadeRecipe_RemovesTheFlagAndTurnsGreen()
    {
        var plain = Process(Recipe(Milk));
        var linked = Process(Recipe(Milk) with { Homemade = [new HomemadeInputDto("milch", "r-oat", [], 4, 1m, "l")] });

        Assert.NotEqual("Green", plain["verdict_name"]!.GetValue<string>());
        Assert.Equal("Green", linked["verdict_name"]!.GetValue<string>());
        Assert.DoesNotContain(linked["flags"]!.AsArray(), f => f!["canonical_name"]!.GetValue<string>() == "milch");
    }

    [Fact]
    public void CarriedFlag_KeepsItsDetails_WithViaAndTheMergedRole()
    {
        var output = Process(Recipe(Milk, Rice) with
        {
            Homemade = [new HomemadeInputDto("milch", "r-home", [StoredFlag("sahne", grams: 40m)], 4, 1m, "l")],
        });

        var carried = Assert.Single(output["flags"]!.AsArray(), f => f!["via"] is not null)!;
        Assert.Equal("r-home", carried["via"]!.GetValue<string>());
        Assert.Equal("sahne", carried["canonical_name"]!.GetValue<string>());
        // The host line is supporting, so the carried flag cannot be defining there.
        Assert.Equal("supporting", carried["role"]!.GetValue<string>());
        // 200 ml of a litre made for 4 servings, eaten by 4: a fifth of the grams per serving.
        Assert.Equal(8m, carried["grams"]!.GetValue<decimal>());
    }

    [Fact]
    public void TwoHostLines_ScaleFromTheirSum()
    {
        var more = new IngredientInputDto("800 ml Milch", "milch", 800, "ml", "supporting");
        var output = Process(Recipe(Milk, more) with
        {
            Homemade = [new HomemadeInputDto("milch", "r-home", [StoredFlag("sahne", grams: 40m)], 4, 1m, "l")],
        });

        var carried = Assert.Single(output["flags"]!.AsArray(), f => f!["via"] is not null)!;
        // 200 ml and 800 ml make the whole litre: the full grams per serving.
        Assert.Equal(40m, carried["grams"]!.GetValue<decimal>());
    }

    [Fact]
    public void HostLinesThatDoNotConvert_LeaveTheAmountUnknown()
    {
        var spoon = new IngredientInputDto("1 EL Milch", "milch", 1, "EL", "supporting");
        var output = Process(Recipe(Milk, spoon) with
        {
            Homemade = [new HomemadeInputDto("milch", "r-home", [StoredFlag("sahne", grams: 40m)], 4, 1m, "l")],
        });

        var carried = Assert.Single(output["flags"]!.AsArray(), f => f!["via"] is not null)!;
        Assert.Null(carried["grams"]);
    }

    [Fact]
    public void HostFlags_HaveNoVia()
    {
        var output = Process(Recipe(Milk, Rice));

        Assert.All(output["flags"]!.AsArray(), f => Assert.False(f!.AsObject().ContainsKey("via")));
    }
}
