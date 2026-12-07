using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Tests;

/// <summary>Links from any recipe website and the pipeline's result lines.</summary>
public sealed class RecipeLinkTests
{
    [Theory]
    [InlineData("https://www.chefkoch.de/rezepte/123/x.html")]
    [InlineData("https://www.bettybossi.ch/de/rezepte/rezept/suppe-10001519/")]
    [InlineData("http://kochblog.example.net/linsensuppe")]
    [InlineData("  https://example.com/r?id=5  ")]
    public void AnyWebLink_IsAccepted(string url) =>
        Assert.Null(RecipeImportHelper.ValidateRecipeAddress(url));

    [Theory]
    [InlineData(null, "Import.Error.Empty")]
    [InlineData("   ", "Import.Error.Empty")]
    [InlineData("chefkoch.de/rezepte/1", "Import.Error.NotLink")]
    [InlineData("javascript:alert(1)", "Import.Error.NotLink")]
    [InlineData("ftp://example.com/x", "Import.Error.NotLink")]
    [InlineData("https://localhost/x", "Import.Error.NotLink")]
    [InlineData("https://user:pw@example.com/x", "Import.Error.NotLink")]
    public void NonLinks_AreRejected(string? url, string key) =>
        Assert.Equal(key, RecipeImportHelper.ValidateRecipeAddress(url)?.Key);

    [Fact]
    public void ImportedRecipeId_ComesFromOkLine()
    {
        const string stdout = "Progress: 1/1 https://x.ch/r\n  OK      web-0123456789abcdef  verdict=Yellow  https://x.ch/r\n\nSummary: 1 refreshed, 0 skipped, 0 failed.\n";
        Assert.Equal("web-0123456789abcdef", RecipeImportHelper.ParseImportedRecipeId(stdout));
        Assert.Null(RecipeImportHelper.ParseImportedRecipeId("Summary: 0 refreshed, 0 skipped, 1 failed."));
    }

    [Theory]
    [InlineData("robots", "Import.Error.Robots")]
    [InlineData("no_recipe", "Import.Error.NoRecipe")]
    [InlineData("invalid_url", "Import.Error.BadLink")]
    [InlineData("unreachable", "Import.Error.Unreachable")]
    public void KnownErrorCode_BecomesMessage(string code, string key) =>
        Assert.Equal(key, RecipeImportHelper.ParseErrorCode($"  ERR     https://x  -- boom\nError-Code: {code}\n")?.Key);

    [Theory]
    [InlineData(null)]
    [InlineData("Error-Code: failed")]
    [InlineData("nothing here")]
    public void UnknownOrMissingErrorCode_IsNull(string? stdout) =>
        Assert.Null(RecipeImportHelper.ParseErrorCode(stdout));

    [Fact]
    public void JobRecipeId_PrefersPipelineId()
    {
        var job = new ImportJob(Guid.NewGuid(), ImportJobKind.Recipe, "https://x.ch/r", ImportJobState.Succeeded,
            DateTimeOffset.UnixEpoch, Outcome: ImportOutcome.Success(TextRef.Raw("ok"), "web-abc"));
        Assert.Equal("web-abc", job.RecipeId);
    }
}
