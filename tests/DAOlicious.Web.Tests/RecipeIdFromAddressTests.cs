using DAOlicious.Web.Import;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Unit tests for <see cref="RecipeImportHelper.RecipeIdFromAddress"/>.
///
/// Parity target: Python's <c>recipe_id_from_url</c> in
/// <c>daolicious_ingest/import_recipes.py</c>.
///
/// Python uses <c>re.search(r"/rezepte/(\d+)/", url)</c>; this means the
/// digit segment must be <em>followed</em> by a literal slash and the match
/// can appear anywhere in the string.  The returned ID is
/// <c>chefkoch-&lt;digits&gt;</c>.
///
/// Key difference from Python: Python raises <see cref="ValueError"/> on no
/// match; C# returns <see langword="null"/> (more idiomatic for a Try-style
/// helper used by a web UI that needs a friendly null-check rather than
/// try/catch).
/// </summary>
public sealed class RecipeIdFromAddressTests
{
    // -----------------------------------------------------------------------
    // Valid inputs — must return chefkoch-<digits>
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData(
        // Python VALID_URL constant — Shakshuka plan example
        "https://www.chefkoch.de/rezepte/4432551781096876/Shakshuka.html",
        "chefkoch-4432551781096876")]
    [InlineData(
        // Python VALID_URL_2 constant from test_import_recipes.py
        "https://www.chefkoch.de/rezepte/9999999999999999/Some-Other-Recipe.html",
        "chefkoch-9999999999999999")]
    [InlineData(
        // Python VALID_URL constant (different slug, same numeric id)
        "https://www.chefkoch.de/rezepte/4432551781096876/Erdbeer-Holunderblueten-Marmelade.html",
        "chefkoch-4432551781096876")]
    [InlineData(
        // Python VALID_URL_3 constant from test_import_recipes.py
        "https://www.chefkoch.de/rezepte/1111111111111111/Third-Recipe.html",
        "chefkoch-1111111111111111")]
    [InlineData(
        "https://www.chefkoch.de/rezepte/123456/Pasta-al-Forno.html",
        "chefkoch-123456")]
    [InlineData(
        "https://www.chefkoch.de/rezepte/0/any-slug",
        "chefkoch-0")]
    public void RecipeIdFromAddress_ValidChefkochUrl_ReturnsExpectedId(
        string url, string expectedId)
    {
        var result = RecipeImportHelper.RecipeIdFromAddress(url);
        Assert.Equal(expectedId, result);
    }

    // -----------------------------------------------------------------------
    // Null / empty / whitespace inputs — must return null
    // -----------------------------------------------------------------------

    [Fact]
    public void RecipeIdFromAddress_NullInput_ReturnsNull()
    {
        var result = RecipeImportHelper.RecipeIdFromAddress(null);
        Assert.Null(result);
    }

    [Fact]
    public void RecipeIdFromAddress_EmptyString_ReturnsNull()
    {
        var result = RecipeImportHelper.RecipeIdFromAddress(string.Empty);
        Assert.Null(result);
    }

    [Fact]
    public void RecipeIdFromAddress_WhitespaceOnly_ReturnsNull()
    {
        var result = RecipeImportHelper.RecipeIdFromAddress("   ");
        Assert.Null(result);
    }

    // -----------------------------------------------------------------------
    // Non-recipe paths — must return null
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData("https://www.chefkoch.de/magazin/artikel/123/")]  // Python test: test_raises_for_non_recipe_url
    [InlineData("https://www.chefkoch.de/rezepte/")]              // Python test: test_raises_for_url_without_numeric_id
    [InlineData("https://www.example.com/foo/bar")]               // Python test: test_raises_for_completely_different_url
    [InlineData("https://www.chefkoch.de/suche?q=pasta")]
    [InlineData("https://www.chefkoch.de/kochbuch/123/foo")]
    [InlineData("https://www.chefkoch.de/")]
    public void RecipeIdFromAddress_NonRecipePath_ReturnsNull(string url)
    {
        var result = RecipeImportHelper.RecipeIdFromAddress(url);
        Assert.Null(result);
    }

    [Theory]
    [InlineData("https://www.chefkoch.de/rezepte/nodigits/foo")]  // letters instead of digits
    [InlineData("https://www.chefkoch.de/rezepte/abc/foo.html")]
    public void RecipeIdFromAddress_NonNumericIdSegment_ReturnsNull(string url)
    {
        var result = RecipeImportHelper.RecipeIdFromAddress(url);
        Assert.Null(result);
    }

    // -----------------------------------------------------------------------
    // Trailing slash matters: /rezepte/(\d+)/ requires slash after digits
    // -----------------------------------------------------------------------

    [Fact]
    public void RecipeIdFromAddress_MissingTrailingSlashAfterDigits_ReturnsNull()
    {
        // "/rezepte/123" without trailing slash does NOT match the pattern
        var result = RecipeImportHelper.RecipeIdFromAddress(
            "https://www.chefkoch.de/rezepte/123");
        Assert.Null(result);
    }

    // -----------------------------------------------------------------------
    // Query-strings and fragments after the trailing slash — must still match
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData(
        "https://www.chefkoch.de/rezepte/123/?foo=bar",
        "chefkoch-123")]
    [InlineData(
        "https://www.chefkoch.de/rezepte/4432551781096876/#kommentare",
        "chefkoch-4432551781096876")]
    public void RecipeIdFromAddress_QueryStringOrFragmentAfterSlash_StillMatches(
        string url, string expectedId)
    {
        // The trailing slash is part of the segment that follows the digits;
        // anything after that (query string, fragment) must not prevent matching.
        var result = RecipeImportHelper.RecipeIdFromAddress(url);
        Assert.Equal(expectedId, result);
    }

    // -----------------------------------------------------------------------
    // Unicode digits — must NOT match (ASCII [0-9] only in implementation)
    // -----------------------------------------------------------------------

    [Fact]
    public void RecipeIdFromAddress_UnicodeDigitsInSegment_ReturnsNull()
    {
        // Arabic-Indic digit "4" followed by a slash: /rezepte/٤٤٣/ — must not
        // produce a DB key.  Chefkoch only uses ASCII digits; [0-9] in the regex
        // guards against unexpected Unicode IDs.
        var result = RecipeImportHelper.RecipeIdFromAddress(
            "https://www.chefkoch.de/rezepte/٤٤٣/foo");
        Assert.Null(result);
    }

    // -----------------------------------------------------------------------
    // Pure function — no I/O, same input always yields same output
    // -----------------------------------------------------------------------

    [Fact]
    public void RecipeIdFromAddress_SameInputCalledTwice_ReturnsSameResult()
    {
        const string url =
            "https://www.chefkoch.de/rezepte/4432551781096876/Shakshuka.html";
        var first = RecipeImportHelper.RecipeIdFromAddress(url);
        var second = RecipeImportHelper.RecipeIdFromAddress(url);
        Assert.Equal(first, second);
    }

    // -----------------------------------------------------------------------
    // ID prefix is always "chefkoch-"
    // -----------------------------------------------------------------------

    [Fact]
    public void RecipeIdFromAddress_ValidUrl_IdStartsWithChefkochDash()
    {
        const string url =
            "https://www.chefkoch.de/rezepte/4432551781096876/Shakshuka.html";
        var result = RecipeImportHelper.RecipeIdFromAddress(url);
        Assert.NotNull(result);
        Assert.StartsWith("chefkoch-", result, StringComparison.Ordinal);
    }

    [Fact]
    public void RecipeIdFromAddress_ValidUrl_DigitPartMatchesUrlSegment()
    {
        const string url =
            "https://www.chefkoch.de/rezepte/4432551781096876/Shakshuka.html";
        var result = RecipeImportHelper.RecipeIdFromAddress(url);
        Assert.Equal("chefkoch-4432551781096876", result);
        // The digit part is exactly 16 digits in this example
        var digits = result!["chefkoch-".Length..];
        Assert.Equal("4432551781096876", digits);
        Assert.True(digits.All(char.IsDigit));
    }
}
