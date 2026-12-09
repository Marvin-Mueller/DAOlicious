using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using DAOlicious.Web.Recipes;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>The written version on the recipe page (wish 15c stage 2): review once, take it, drop it.</summary>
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
    public async Task WrittenVersion_IsReviewedOnce_ThenShownUnderAdapted_AndCanBeDropped()
    {
        var id = SeedVariantRecipe("gratin-written-" + Guid.NewGuid().ToString("N")[..6]);

        var review = await RecipePageAsync(id);
        Assert.Contains("Neue angepasste Fassung: einmal prüfen", review, StringComparison.Ordinal);
        Assert.Contains("Laktosefreie Sahne flockt beim Kochen leichter aus.", review, StringComparison.Ordinal);
        Assert.DoesNotContain("nur leicht erwärmen", review, StringComparison.Ordinal);
        // The change names the ingredient only: the written amount is for the recipe's servings.
        Assert.Contains("<strong class=\"written__what\">Laktosefreie Sahne</strong>", review, StringComparison.Ordinal);
        Assert.DoesNotContain(">200 ml Laktosefreie Sahne</strong>", review, StringComparison.Ordinal);

        var taken = await PostAsync($"/recipe/{id}", RecipeVariantEndpoints.AnswerPath,
            new() { ["recipeId"] = id, ["key"] = StoredVariant.OriginalBase + "|0=Laktosefreie Sahne", ["answer"] = "ja" });
        Assert.Equal($"/recipe/{id}#fassung", taken.Headers.Location?.OriginalString);

        var accepted = await RecipePageAsync(id);
        Assert.Contains("Mit angepassten Schritten und Zeiten", accepted, StringComparison.Ordinal);
        Assert.Contains("Laktosefreie Sahne nur leicht erwärmen, nicht kochen.", accepted, StringComparison.Ordinal);
        Assert.DoesNotContain("einmal prüfen", accepted, StringComparison.Ordinal);
        var cook = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/recipe/{id}/kochen", UriKind.Relative)));
        Assert.Contains("nur leicht erwärmen", cook, StringComparison.Ordinal);
        var cookAsWritten = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/recipe/{id}/kochen?fassung=original", UriKind.Relative)));
        Assert.DoesNotContain("nur leicht erwärmen", cookAsWritten, StringComparison.Ordinal);
        // "Original" still shows the recipe as written.
        var original = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/recipe/{id}?fassung=original", UriKind.Relative)));
        Assert.Contains("Sahne erhitzen.", original, StringComparison.Ordinal);
        Assert.DoesNotContain("nur leicht erwärmen", original, StringComparison.Ordinal);

        _ = await PostAsync($"/recipe/{id}", RecipeVariantEndpoints.AnswerPath,
            new() { ["recipeId"] = id, ["key"] = StoredVariant.OriginalBase + "|0=Laktosefreie Sahne", ["answer"] = "nein" });
        var dropped = await RecipePageAsync(id);
        Assert.DoesNotContain("nur leicht erwärmen", dropped, StringComparison.Ordinal);
        Assert.DoesNotContain("einmal prüfen", dropped, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WrittenVersion_OnOurVersion_IsReviewedAndShownOnOurText()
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

        Assert.Contains("Neue angepasste Fassung: einmal prüfen", await RecipePageAsync(id), StringComparison.Ordinal);
        _ = await PostAsync($"/recipe/{id}", RecipeVariantEndpoints.AnswerPath,
            new() { ["recipeId"] = id, ["key"] = ours + "|0=Laktosefreie Sahne", ["answer"] = "ja" });

        var accepted = await RecipePageAsync(id);
        Assert.Contains("Laktosefreie Sahne nur leicht erwärmen.", accepted, StringComparison.Ordinal);
        Assert.Contains("Unser Schritt.", accepted, StringComparison.Ordinal);
        var cook = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/recipe/{id}/kochen", UriKind.Relative)));
        Assert.Contains("nur leicht erwärmen", cook, StringComparison.Ordinal);
        // Our version as written keeps our text without the written swaps.
        var asWritten = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"/recipe/{id}?fassung=unsere", UriKind.Relative)));
        Assert.DoesNotContain("nur leicht erwärmen", asWritten, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WrittenVersion_AnswerForAnotherKey_ChangesNothing()
    {
        var id = SeedVariantRecipe("gratin-key-" + Guid.NewGuid().ToString("N")[..6]);

        _ = await PostAsync($"/recipe/{id}", RecipeVariantEndpoints.AnswerPath,
            new() { ["recipeId"] = id, ["key"] = StoredVariant.OriginalBase + "|0=Hafersahne", ["answer"] = "ja" });

        Assert.Contains("einmal prüfen", await RecipePageAsync(id), StringComparison.Ordinal);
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
