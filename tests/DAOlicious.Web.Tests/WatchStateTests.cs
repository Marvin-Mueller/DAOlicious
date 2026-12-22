using System.Text.Json;
using System.Text.Json.Nodes;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>What the native app sends to its Apple Watch app (docs/plans/native-app.md, 18f).</summary>
public sealed class WatchStateTests
{
    private static readonly string WatchApp = Path.Combine(RepoRoot(), "native", "apple", "Watch", "DAOliciousWatch");

    private static readonly WatchState Sample = new(
        1_000_000,
        new WatchCooking("demo-3", "Pumpkin soup", 1,
        [
            new("Get the ingredients ready", "", null, [], [new("200 ml Cream", "Replace with lactose-free cream", false), new("1 Pumpkin", null, false)]),
            new("Step 1 of 2", "Let the pumpkin simmer for 15 minutes.", "Do not let it boil.",
                [new("15 minutes", "Step 1: 15 minutes", "Set timer to 15 minutes")],
                [new("1 Pumpkin", null, false), new("2 Tomatoes", "Leave out", true)]),
            new("Step 2 of 2", "Stir in the cream and season.", null, [], [new("200 ml Cream", "Replace with lactose-free cream", false)]),
        ]),
        [new("1", "Timer: 5 minutes", 1_000_000 + 272_000, "/recipe/demo-3/cook#schritt-1")],
        new WatchWords("Timers", "Done", "+1 min", "Cancel timer", "OK", "Timers need your iPhone nearby.",
            "Start cooking mode on your iPhone and the steps show up here too."),
        "#A9ACEB");

    /// <summary>The Swift side decodes this very file, so a renamed or missing field shows here.</summary>
    [Fact]
    public void TheWatchAppsSample_IsWhatThePhoneSends()
    {
        var file = File.ReadAllText(Path.Combine(WatchApp, "Preview Content", "cooking.json"));

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(file), JsonNode.Parse(Sample.Write())), $"cooking.json should be:\n{Sample.Write()}");
    }

    /// <summary>Before the phone has said anything the watch has only its own text.</summary>
    /// <param name="language">A language the watch app speaks by itself.</param>
    [Theory]
    [InlineData("de")]
    [InlineData("en")]
    [InlineData("es")]
    public void TheWatchAppsOwnText_IsTheOneFromTheLocales(string language)
    {
        var strings = File.ReadAllText(Path.Combine(WatchApp, $"{language}.lproj", "Localizable.strings"));
        var text = Texts.For(UiLanguage.FromAcceptLanguage(language))["Watch.Empty"];

        Assert.Contains($"\"Watch.Empty\" = \"{text}\";", strings, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePagesRecipe_IsRead()
    {
        var json = JsonSerializer.Serialize(Sample.Cooking, JsonSerializerOptions.Web);

        Assert.Equivalent(Sample.Cooking, WatchState.ReadCooking(json), strict: true);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"recipe":"1","title":"Soup","step":0,"steps":null}""")]
    [InlineData("no json")]
    public void APageWithoutARecipe_CooksNothing(string? json) => Assert.Null(WatchState.ReadCooking(json));

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DAOlicious.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }
}
