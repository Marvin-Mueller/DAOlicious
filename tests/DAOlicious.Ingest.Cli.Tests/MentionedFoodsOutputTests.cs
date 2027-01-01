using System.Text.Json;
using System.Text.Json.Nodes;
using DAOlicious.Knowledge;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>Foods only the steps or the title name become flags with <c>named_in</c> (ADR 0097, flags_version 12).</summary>
public sealed class MentionedFoodsOutputTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(
        SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));

    private static readonly IngredientInputDto Chicken = new("400 g Pouletbrust", "pouletbrust", 400, "g", "defining");
    private static readonly IngredientInputDto Rice = new("200 g Reis", "reis", 200, "g", "supporting");

    private static MentionInputDto Mention(string raw, string name, string place = "step", string kind = "food") =>
        new(raw, name, "supporting", place, kind);

    private static JsonObject Process(IReadOnlyList<IngredientInputDto> lines, params MentionInputDto[] mentions) =>
        JsonNode.Parse(JsonSerializer.Serialize(new IngestProcessor(Kb, Kb).Process(
            new RecipeInputDto("r1", "Test", "manual", lines, Servings: 4) { Mentions = mentions })))!.AsObject();

    private static JsonObject ProcessWithOwn(IngredientInputDto line, MentionInputDto mention) =>
        JsonNode.Parse(JsonSerializer.Serialize(new IngestProcessor(Kb, Kb).Process(
            new RecipeInputDto("r1", "Test", "manual", [line], Servings: 4)
            {
                Mentions = [mention],
                Homemade = [new HomemadeInputDto(line.CanonicalName, "r-own", [], 4)],
            })))!.AsObject();

    private static List<JsonNode> Named(JsonObject output) =>
        [.. output["flags"]!.AsArray().OfType<JsonNode>().Where(f => f["named_in"] is not null)];

    [Fact]
    public void PeanutsOnlyInTheSteps_AreAFlagBehindTheLines_AndNoLine()
    {
        var output = Process([Chicken, Rice], Mention("Erdnüssen", "erdnüsse"));

        var flag = Assert.Single(Named(output));
        Assert.Equal("step", flag["named_in"]!.GetValue<string>());
        Assert.Contains("Peanut", flag["contains"]!.AsArray().Select(t => t!.GetValue<string>()));
        Assert.Same(output["flags"]!.AsArray()[^1], flag);
        Assert.Equal(2, output["ingredients"]!.AsArray().Count);
    }

    [Fact]
    public void TheStepsWord_IsStoredAsAListWritesIt_AndTranslated()
    {
        var mention = Mention("gehackten Erdnüssen", "gehackten erdnüssen") with { Called = "Erdnüsse", Listed = "erdnüsse" };
        var output = new IngestProcessor(Kb, Kb, name => name == "Erdnüsse" ? new Dictionary<string, string> { ["en"] = "Peanuts" } : null)
            .Process(new RecipeInputDto("r1", "Test", "manual", [Rice], Servings: 4) { Mentions = [mention] });

        var flag = Assert.Single(output.Flags, f => f.NamedIn is not null);
        Assert.Equal(("Erdnüsse", "erdnüsse", "Peanuts"), (flag.DisplayName, flag.CanonicalName, flag.DisplayNames?["en"]));
    }

    [Fact]
    public void ADescribingWordThatChangesTheLoad_StaysInTheName()
    {
        var flag = Assert.Single(Named(Process([Rice], Mention("laktosefreiem Rahm", "laktosefreiem rahm") with { Called = "Rahm", Listed = "rahm" })));

        Assert.Equal("laktosefreiem rahm", flag["canonical_name"]!.GetValue<string>());
        Assert.Equal("None", flag["lactose"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("2 EL Mehl", "mehl", "Spaghetti", "spaghetti")]
    [InlineData("2 EL Mehl", "mehl", "Couscous", "couscous")]
    [InlineData("1 EL Erdnussbutter", "erdnussbutter", "Erdnüsse", "erdnüsse")]
    public void AnotherFoodWithTheSameTrait_IsNamed_AlsoWhenTheLineIsHomemade(string raw, string line, string food, string name)
    {
        var listed = new IngredientInputDto(raw, line, 2, "EL", "supporting");

        _ = Assert.Single(Named(Process([Chicken, listed], Mention(food, name))));
        _ = Assert.Single(Named(ProcessWithOwn(listed, Mention(food, name))));
    }

    [Fact]
    public void AWordForAHomemadeLine_IsThatLine() =>
        Assert.Empty(Named(ProcessWithOwn(new("200 g Dinkelbrot", "dinkelbrot", 200, "g", "supporting"), Mention("Brot", "brot", kind: "kind"))));

    [Fact]
    public void AFoodInSeveralWordings_IsOneFlag_WithTheWorstOfThem()
    {
        MentionInputDto cheese = Mention("Käse", "käse") with { Food = "kaese" };
        MentionInputDto[] wordings =
        [
            cheese,
            cheese with { Raw = "geriebenen Käse", CanonicalName = "geriebenen käse" },
            cheese with { Raw = "geriebenem Käse", CanonicalName = "geriebenem käse" },
        ];
        _ = Assert.Single(Named(Process([Rice], wordings)));

        var bread = Assert.Single(Named(Process([Rice],
            Mention("glutenfreies Brot", "glutenfreies brot") with { Food = "brot" }, Mention("Brot", "brot") with { Food = "brot" })));
        Assert.Contains("Gluten", bread["contains"]!.AsArray().Select(t => t!.GetValue<string>()));
    }

    [Fact]
    public void WhatAStepSays_IsNotReplacedByTheTitle()
    {
        var flag = Assert.Single(Named(Process([Rice], Mention("Erdnüsse", "erdnüsse"), Mention("Erdnüsse", "erdnüsse", "title", "kind"))));

        Assert.Equal("step", flag["named_in"]!.GetValue<string>());
    }

    [Fact]
    public void AFlagOfALine_SaysNothingAboutAPlace() =>
        Assert.All(Process([Chicken])["flags"]!.AsArray(), f => Assert.False(f!.AsObject().ContainsKey("named_in")));

    [Fact]
    public void WhatALineExplains_AndWhatNoListKnows_AddsNothing()
    {
        Assert.Empty(Named(Process([Chicken], Mention("Poulet", "poulet", kind: "kind"))));
        Assert.Empty(Named(Process([Chicken], Mention("Zauberkraut", "zauberkraut"))));
    }

    [Fact]
    public void TwoWordsForOneFood_AreOneFlag() =>
        Assert.Single(Named(Process([Rice], Mention("Erdnüsse", "erdnüsse") with { Food = "erdnuss" }, Mention("Erdnusskerne", "erdnusskerne") with { Food = "erdnuss" })));

    /// <summary>The steps are searched for every word, or the second one would ask for a food that was left out.</summary>
    [Fact]
    public void TheOtherWordsOfTheSteps_StayWithTheFlag()
    {
        var nuts = Mention("Erdnüsse", "erdnüsse") with { Food = "erdnuss", Called = "Erdnüsse", Listed = "erdnüsse" };
        var kernels = Mention("Erdnusskernen", "erdnusskernen") with { Food = "erdnuss", Called = "Erdnusskerne", Listed = "erdnusskerne" };

        Assert.Equal(["erdnusskerne"], Assert.Single(Named(Process([Rice], nuts, kernels)))["also_named"]!.AsArray().Select(n => n!.GetValue<string>()));
        Assert.Null(Assert.Single(Named(Process([Rice], nuts, nuts)))["also_named"]);
        Assert.Null(Assert.Single(Named(Process([Rice], nuts, kernels with { NamedIn = "title" })))["also_named"]);
    }

    [Fact]
    public void ATitle_SaysOnlyWhatMayBeIn()
    {
        var flag = Assert.Single(Named(Process([Chicken], Mention("Erdnuss", "erdnuss", "title", "kind"))));

        Assert.Empty(flag["contains"]!.AsArray());
        Assert.Contains("Peanut", flag["may_contain"]!.AsArray().Select(t => t!.GetValue<string>()));
    }

    [Fact]
    public void CreamOnlyInTheSteps_KeepsTheRecipeFromSuitingAsItIs()
    {
        Assert.Equal("Green", Process([])["verdict_name"]!.GetValue<string>());
        Assert.NotEqual("Green", Process([], Mention("Rahm", "rahm"))["verdict_name"]!.GetValue<string>());
    }
}
