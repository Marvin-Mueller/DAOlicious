using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>The written version on the recipe page: written by itself, shown, dropped.</summary>
public sealed partial class ShoppingEndpointsTests
{
    private string SeedVariantRecipe(string id)
    {
        _query.Setup(id, _query.GetById("gratin")! with { Id = id, Instructions = ["Sahne erhitzen.", "Backen."] });
        _query.WrittenVariants[id] =
        [
            new(StoredVariant.OriginalBase, "0=Laktosefreie Sahne", Verdict.Green,
                [new(new("200 ml Laktosefreie Sahne", "laktosefreie sahne", 200, "ml", "Supporting"), 0)],
                [], ["Laktosefreie Sahne nur leicht erwärmen, nicht kochen.", "Backen."],
                [new("ingredient", 0, "Laktosefrei, sonst gleich."), new("step", 0, "Laktosefreie Sahne flockt beim Kochen leichter aus.")],
                null, null, null, null, false, "hash", "2026-12-08T10:00:00Z"),
        ];
        return id;
    }

    private async Task<string> RecipePageAsync(string id) =>
        WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/recipe/{id}", UriKind.Relative)));

    [Fact]
    public async Task WrittenVersion_ShowsRightAwayUnderAdapted_AndCanBeDroppedAndTakenAgain()
    {
        var id = SeedVariantRecipe("gratin-written-" + Guid.NewGuid().ToString("N")[..6]);

        // No review: written means shown, with its reasons one tap away.
        var accepted = await RecipePageAsync(id);
        Assert.Contains("Mit angepassten Schritten und Zeiten", accepted, StringComparison.Ordinal);
        Assert.Contains("Laktosefreie Sahne nur leicht erwärmen, nicht kochen.", accepted, StringComparison.Ordinal);
        Assert.Contains("Laktosefreie Sahne flockt beim Kochen leichter aus.", accepted, StringComparison.Ordinal);
        // The change names the ingredient only: the written amount is for the recipe's servings.
        Assert.Contains("<strong class=\"written__what\">Laktosefreie Sahne</strong>", accepted, StringComparison.Ordinal);
        Assert.DoesNotContain(">200 ml Laktosefreie Sahne</strong>", accepted, StringComparison.Ordinal);
        var cook = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/recipe/{id}/cook", UriKind.Relative)));
        Assert.Contains("nur leicht erwärmen", cook, StringComparison.Ordinal);
        var cookAsWritten = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/recipe/{id}/cook?version=original", UriKind.Relative)));
        Assert.DoesNotContain("nur leicht erwärmen", cookAsWritten, StringComparison.Ordinal);
        // "Original" still shows the recipe as written.
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/recipe/{id}?version=original", UriKind.Relative)));
        var original = ShownPage.Of(page);
        Assert.Contains("Sahne erhitzen.", original, StringComparison.Ordinal);
        Assert.DoesNotContain("nur leicht erwärmen", original, StringComparison.Ordinal);
        // The written version waits in the page for the switch, which swaps it in on the device.
        Assert.Contains("nur leicht erwärmen", ShownPage.AlternativeOf(page), StringComparison.Ordinal);

        var drop = await PostAsync($"/recipe/{id}", RecipeVariantEndpoints.AnswerPath,
            new() { ["recipeId"] = id, ["key"] = StoredVariant.OriginalBase + "|0=Laktosefreie Sahne", ["answer"] = "nein" });
        Assert.Equal($"/recipe/{id}#fassung", drop.Headers.Location?.OriginalString);
        var dropped = await RecipePageAsync(id);
        Assert.DoesNotContain("nur leicht erwärmen", dropped, StringComparison.Ordinal);
        Assert.Contains("Doch übernehmen", dropped, StringComparison.Ordinal);

        _ = await PostAsync($"/recipe/{id}", RecipeVariantEndpoints.AnswerPath,
            new() { ["recipeId"] = id, ["key"] = StoredVariant.OriginalBase + "|0=Laktosefreie Sahne", ["answer"] = "ja" });
        Assert.Contains("nur leicht erwärmen", await RecipePageAsync(id), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WrittenVersion_WithAHelperLine_NamesItsAllergenUnderWhy_AlsoWhenNobodyAvoidsIt()
    {
        var id = SeedVariantRecipe("gratin-helper-" + Guid.NewGuid().ToString("N")[..6]);
        var written = _query.WrittenVariants[id][0];
        _query.WrittenVariants[id] =
        [
            written with
            {
                Ingredients = [.. written.Ingredients, new(new("1 EL Mehl", "mehl", 1, "EL", "Supporting"), -1)],
                Flags = [new("Mehl", "Supporting", "WellTolerated", [], false, "None", null, ["Gluten", "Wheat"], [])],
            },
        ];

        var page = await RecipePageAsync(id + "?version=original");

        // The original lists no flour; the adapted text, waiting for the switch, does.
        Assert.DoesNotContain("Gluten", AllergenRow(ShownPage.Of(page)), StringComparison.Ordinal);
        Assert.Contains("Gluten", AllergenRow(ShownPage.AlternativeOf(page)), StringComparison.Ordinal);
        Assert.Contains("Gluten", AllergenRow(ShownPage.Of(await RecipePageAsync(id))), StringComparison.Ordinal);
    }

    private static string AllergenRow(string html)
    {
        var from = html.IndexOf("data-testid=\"why-allergens\"", StringComparison.Ordinal);
        Assert.True(from >= 0, "No allergen row.");
        return html[from..html.IndexOf("</li>", from, StringComparison.Ordinal)];
    }

    [Fact]
    public async Task WrittenVersion_OnOurVersion_IsShownOnOurText()
    {
        var id = "gratin-ours-" + Guid.NewGuid().ToString("N")[..6];
        const string ours = "own:" + Household.HouseholdRegistry.HomeId;
        _query.Setup(id, _query.GetById("gratin")! with { Id = id, Title = "Unser Gratin", Instructions = ["Sahne erhitzen.", "Unser Schritt.", "Backen."], Own = new OwnVersionNote(1, 0) });
        var sahne = new VariantLine(new("200 ml Laktosefreie Sahne", "laktosefreie sahne", 200, "ml", "Supporting"), 0);
        _query.WrittenVariants[id] =
        [
            new(ours, "", Verdict.Yellow, [], [], ["Sahne erhitzen.", "Unser Schritt.", "Backen."], [], null, null, null, null, false, "own", "2026-12-08T10:00:00Z"),
            new(ours, "0=Laktosefreie Sahne", Verdict.Green, [sahne], [], ["Laktosefreie Sahne nur leicht erwärmen.", "Unser Schritt.", "Backen."],
                [new("step", 0, "Laktosefreie Sahne flockt beim Kochen leichter aus.")], null, null, null, null, false, "hash", "2026-12-08T10:00:00Z"),
        ];

        var accepted = await RecipePageAsync(id);
        Assert.Contains("Laktosefreie Sahne nur leicht erwärmen.", accepted, StringComparison.Ordinal);
        Assert.Contains("Unser Schritt.", accepted, StringComparison.Ordinal);
        var cook = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/recipe/{id}/cook", UriKind.Relative)));
        Assert.Contains("nur leicht erwärmen", cook, StringComparison.Ordinal);
        // Our version as written keeps our text without the written swaps.
        var asWritten = ShownPage.Of(WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/recipe/{id}?version=unsere", UriKind.Relative))));
        Assert.DoesNotContain("nur leicht erwärmen", asWritten, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WrittenVersion_AnswerForAnotherKey_ChangesNothing()
    {
        var id = SeedVariantRecipe("gratin-key-" + Guid.NewGuid().ToString("N")[..6]);

        _ = await PostAsync($"/recipe/{id}", RecipeVariantEndpoints.AnswerPath,
            new() { ["recipeId"] = id, ["key"] = StoredVariant.OriginalBase + "|0=Hafersahne", ["answer"] = "nein" });

        Assert.Contains("nur leicht erwärmen", await RecipePageAsync(id), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WrittenVersion_IsAskedForByItself_OnceForTheSwaps()
    {
        var id = "gratin-auto-" + Guid.NewGuid().ToString("N")[..6];
        _query.Setup(id, _query.GetById("gratin")! with { Id = id });
        await using var app = _factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            _ = s.RemoveAll<DraftReading>().AddSingleton(new DraftReading(true));
            _ = s.RemoveAll<IRecipeImporter>().AddSingleton<IRecipeImporter>(new FakeRecipeImporter());
        }));
        using var client = app.CreateClient();
        var jobs = app.Services.GetRequiredService<IImportJobScheduler>();

        // Loaded ahead while the list is on screen: nobody opened it, so nothing is written yet.
        using var ahead = new HttpRequestMessage(HttpMethod.Get, new Uri($"/recipe/{id}", UriKind.Relative)) { Headers = { { "Purpose", "prefetch" } } };
        using var guess = await client.SendAsync(ahead);
        Assert.Contains("data-autorefresh=", await guess.Content.ReadAsStringAsync(), StringComparison.Ordinal); // sw.js keeps no such page
        Assert.DoesNotContain(jobs.Recent(50), j => j.Kind == ImportJobKind.Variant);

        _ = await client.GetStringAsync(new Uri($"/recipe/{id}", UriKind.Relative));
        _ = await client.GetStringAsync(new Uri($"/recipe/{id}", UriKind.Relative));

        // One job for the recipe and its swaps; a second visit neither queues again nor retries a failure.
        _ = Assert.Single(jobs.Recent(50), j => j.Kind == ImportJobKind.Variant && j.VariantOf == id);
    }

    [Fact]
    public async Task WrittenVersion_WithoutClaude_OffersNoRequest_AndQueuesNothing()
    {
        var id = "gratin-request-" + Guid.NewGuid().ToString("N")[..6];
        _query.Setup(id, _query.GetById("gratin")! with { Id = id });

        Assert.DoesNotContain(RecipeVariantEndpoints.RequestPath, await RecipePageAsync(id), StringComparison.Ordinal);
        var resp = await PostAsync($"/recipe/{id}", RecipeVariantEndpoints.RequestPath, new() { ["recipeId"] = id });

        Assert.Equal($"/recipe/{id}#fassung", resp.Headers.Location?.OriginalString);
        Assert.DoesNotContain(_factory.Services.GetRequiredService<IImportJobScheduler>().Recent(50), j => j.Kind == ImportJobKind.Variant);
    }

    [Theory]
    [InlineData(RecipeVariantEndpoints.RequestPath)]
    [InlineData(RecipeVariantEndpoints.AnswerPath)]
    public async Task WrittenVersion_PostsWithoutToken_AreRejected(string action)
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["recipeId"] = "gratin", ["answer"] = "ja" });

        var resp = await _client.PostAsync(new Uri(action, UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }
}
