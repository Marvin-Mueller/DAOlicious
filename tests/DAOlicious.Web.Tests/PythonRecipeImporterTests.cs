using DAOlicious.Web.Import;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Unit tests for recipe import helpers.
/// No real process starts, no network access — all tests are pure in-memory.
/// </summary>
public sealed class PythonRecipeImporterTests
{
    // -----------------------------------------------------------------------
    // URL validation — RecipeImportHelper.ValidateChefkochUrl
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData("https://www.chefkoch.de/rezepte/4432551781096876/Shakshuka.html")]
    [InlineData("https://www.chefkoch.de/rezepte/123456/Pasta-al-Forno.html")]
    [InlineData("https://www.chefkoch.de/rezepte/0/any-slug")]
    public void ValidateUrl_ValidChefkochRecipeUrl_ReturnsNull(string url)
    {
        var result = RecipeImportHelper.ValidateChefkochAddress(url);
        Assert.Null(result);
    }

    [Fact]
    public void ValidateUrl_EmptyString_ReturnsError()
    {
        var result = RecipeImportHelper.ValidateChefkochAddress(string.Empty);
        Assert.NotNull(result);
    }

    [Fact]
    public void ValidateUrl_WhitespaceOnly_ReturnsError()
    {
        var result = RecipeImportHelper.ValidateChefkochAddress("   ");
        Assert.NotNull(result);
    }

    [Theory]
    [InlineData("http://www.chefkoch.de/rezepte/123/foo")]
    [InlineData("ftp://www.chefkoch.de/rezepte/123/foo")]
    public void ValidateUrl_NonHttpsScheme_ReturnsError(string url)
    {
        var result = RecipeImportHelper.ValidateChefkochAddress(url);
        Assert.NotNull(result);
    }

    [Theory]
    [InlineData("https://chefkoch.de/rezepte/123/foo")]                  // missing www.
    [InlineData("https://www.chefkoch.de.evil.com/rezepte/123/foo")]     // subdomain trick
    [InlineData("https://evil.com/rezepte/123/foo")]                     // wrong host
    [InlineData("https://www.chefkoch.de.attacker.io/rezepte/123/foo")]  // suffix attack
    public void ValidateUrl_WrongHost_ReturnsError(string url)
    {
        var result = RecipeImportHelper.ValidateChefkochAddress(url);
        Assert.NotNull(result);
    }

    [Theory]
    [InlineData("https://www.chefkoch.de/")]                         // root — no /rezepte/
    [InlineData("https://www.chefkoch.de/rezepte/")]                 // category path, no digits
    [InlineData("https://www.chefkoch.de/rezepte/nodigits/foo")]     // non-numeric ID
    [InlineData("https://www.chefkoch.de/suche?q=pasta")]            // search page
    [InlineData("https://www.chefkoch.de/kochbuch/123/foo")]         // different path
    public void ValidateUrl_NonRecipePath_ReturnsError(string url)
    {
        var result = RecipeImportHelper.ValidateChefkochAddress(url);
        Assert.NotNull(result);
    }

    // -----------------------------------------------------------------------
    // Argument list — RecipeImportHelper.BuildImportArgumentList
    // -----------------------------------------------------------------------

    [Fact]
    public void BuildArgumentList_ReturnsCorrectOrder()
    {
        const string module = "daolicious_ingest.import_recipes";
        const string url = "https://www.chefkoch.de/rezepte/123/foo.html";
        const string dbPath = "/data/recipes.db";

        var args = RecipeImportHelper.BuildImportArgumentList(module, url, dbPath);

        Assert.Equal(["-m", module, url, "--db", dbPath], args);
    }

    [Fact]
    public void BuildArgumentList_UrlIsThirdElement_NotInterpolatedIntoFirstArg()
    {
        // Defense: ensure URL never bleeds into the -m or module argument.
        const string url = "https://www.chefkoch.de/rezepte/99/; rm -rf /";
        var args = RecipeImportHelper.BuildImportArgumentList(
            "daolicious_ingest.import_recipes", url, "/tmp/test.db");

        Assert.Equal("-m", args[0]);
        Assert.Equal("daolicious_ingest.import_recipes", args[1]);
        Assert.Equal(url, args[2]); // URL is its own discrete argument
        Assert.Equal("--db", args[3]);
    }

    [Fact]
    public void BuildArgumentList_DbPathIsFifthElement()
    {
        const string dbPath = "/var/data/recipes.db";
        var args = RecipeImportHelper.BuildImportArgumentList(
            "daolicious_ingest.import_recipes",
            "https://www.chefkoch.de/rezepte/1/x",
            dbPath);

        Assert.Equal(5, args.Count);
        Assert.Equal("--db", args[3]);
        Assert.Equal(dbPath, args[4]);
    }

    // -----------------------------------------------------------------------
    // Refresh-all argument list — RecipeImportHelper.BuildRefreshAllArgumentList
    // -----------------------------------------------------------------------

    [Fact]
    public void BuildRefreshAllArgumentList_ReturnsCorrectOrder()
    {
        const string module = "daolicious_ingest.import_recipes";
        const string dbPath = "/data/recipes.db";

        var args = RecipeImportHelper.BuildRefreshAllArgumentList(module, dbPath);

        Assert.Equal(["-m", module, "--refresh-all", "--db", dbPath], args);
    }

    [Fact]
    public void BuildRefreshAllArgumentList_HasFiveElements()
    {
        var args = RecipeImportHelper.BuildRefreshAllArgumentList(
            "daolicious_ingest.import_recipes",
            "/var/data/recipes.db");

        Assert.Equal(5, args.Count);
    }

    [Fact]
    public void BuildRefreshAllArgumentList_FirstArgIsMinusM()
    {
        var args = RecipeImportHelper.BuildRefreshAllArgumentList(
            "daolicious_ingest.import_recipes",
            "/var/data/recipes.db");

        Assert.Equal("-m", args[0]);
    }

    [Fact]
    public void BuildRefreshAllArgumentList_ThirdArgIsRefreshAllFlag()
    {
        var args = RecipeImportHelper.BuildRefreshAllArgumentList(
            "daolicious_ingest.import_recipes",
            "/var/data/recipes.db");

        Assert.Equal("--refresh-all", args[2]);
    }

    [Fact]
    public void BuildRefreshAllArgumentList_ContainsNoUrl()
    {
        // Verify that the refresh-all list has exactly 5 elements and none of them
        // looks like a URL — no accidental URL injection into the batch command.
        var args = RecipeImportHelper.BuildRefreshAllArgumentList(
            "daolicious_ingest.import_recipes",
            "/var/data/recipes.db");

        Assert.Equal(5, args.Count);
        Assert.DoesNotContain(args, static a => a.StartsWith("http", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void BuildRefreshAllArgumentList_DbPathIsLastElement()
    {
        const string dbPath = "/var/data/recipes.db";
        var args = RecipeImportHelper.BuildRefreshAllArgumentList(
            "daolicious_ingest.import_recipes",
            dbPath);

        Assert.Equal("--db", args[3]);
        Assert.Equal(dbPath, args[4]);
    }

    // -----------------------------------------------------------------------
    // ParseRefreshSummary — RecipeImportHelper.ParseRefreshSummary
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData("Summary: 3 refreshed, 0 skipped, 0 failed.", "3 neu bewertet, 0 übersprungen.")]
    [InlineData("Summary: 1 refreshed, 4 skipped, 0 failed.", "1 neu bewertet, 4 übersprungen.")]
    [InlineData("Summary: 0 refreshed, 2 skipped, 0 failed.", "0 neu bewertet, 2 übersprungen.")]
    public void ParseRefreshSummary_SuccessLine_ReturnsGermanSummary(
        string summaryLine, string expectedDisplay)
    {
        var result = RecipeImportHelper.ParseRefreshSummary(summaryLine);
        Assert.Equal(expectedDisplay, result?.ToString());
    }

    [Theory]
    [InlineData("Summary: 2 refreshed, 1 skipped, 1 failed.", "2 neu bewertet, 1 übersprungen, 1 Fehler.")]
    [InlineData("Summary: 0 refreshed, 0 skipped, 3 failed.", "0 neu bewertet, 0 übersprungen, 3 Fehler.")]
    public void ParseRefreshSummary_FailureLine_IncludesErrorCount(
        string summaryLine, string expectedDisplay)
    {
        var result = RecipeImportHelper.ParseRefreshSummary(summaryLine);
        Assert.Equal(expectedDisplay, result?.ToString());
    }

    [Fact]
    public void ParseRefreshSummary_NullOrEmpty_ReturnsNull()
    {
        Assert.Null(RecipeImportHelper.ParseRefreshSummary(null));
        Assert.Null(RecipeImportHelper.ParseRefreshSummary(string.Empty));
        Assert.Null(RecipeImportHelper.ParseRefreshSummary("   "));
    }

    [Fact]
    public void ParseRefreshSummary_NoSummaryLine_ReturnsNull()
    {
        const string stdout = "  OK      chefkoch-1  verdict=Green  https://example.com\n\n";
        Assert.Null(RecipeImportHelper.ParseRefreshSummary(stdout));
    }

    [Fact]
    public void ParseRefreshSummary_SummaryEmbeddedInLongerOutput_ExtractsSummary()
    {
        const string stdout = """
              OK      chefkoch-1  verdict=Green  https://example.com
              SKIPPED manual

            Summary: 1 refreshed, 1 skipped, 0 failed.
            """;
        var result = RecipeImportHelper.ParseRefreshSummary(stdout);
        Assert.Equal("1 neu bewertet, 1 übersprungen.", result?.ToString());
    }

    [Fact]
    public void ParseRefreshSummary_ZeroFailedLine_IsSuccess()
    {
        // When failed == 0 the result should NOT mention "Fehler"
        var result = RecipeImportHelper.ParseRefreshSummary("Summary: 5 refreshed, 2 skipped, 0 failed.");
        Assert.NotNull(result);
        Assert.DoesNotContain("Fehler", result.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
