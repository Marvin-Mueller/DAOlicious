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
    public void TheStepsWord_IsShownAsAListWritesIt_AndStaysFindableInTheStep()
    {
        var flag = Assert.Single(Named(Process([Rice], Mention("Erdnüssen", "erdnüssen") with { Called = "Erdnüsse" })));

        Assert.Equal("Erdnüsse", flag["display_name"]!.GetValue<string>());
        Assert.Equal("erdnüssen", flag["canonical_name"]!.GetValue<string>());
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
        Assert.Single(Named(Process([Rice], Mention("Erdnüsse", "erdnüsse"), Mention("Erdnusskerne", "erdnusskerne"))));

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
