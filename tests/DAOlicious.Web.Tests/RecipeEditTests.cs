namespace DAOlicious.Web.Tests;

/// <summary>Edit page: filled from the stored recipe, checks input before anything is saved.</summary>
public sealed class RecipeEditTests : IDisposable
{
    private readonly RecipeListEndpointTests _host = new();

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task RecipePage_LinksToEdit()
    {
        var page = await _host.Client.GetStringAsync(new Uri("/recipe/gratin", UriKind.Relative));

        Assert.Contains("href=\"/recipe/gratin/bearbeiten\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EditPage_IsFilledFromTheRecipe()
    {
        var page = await _host.Client.GetStringAsync(new Uri("/recipe/gratin/bearbeiten", UriKind.Relative));

        Assert.Contains("value=\"Kartoffelgratin\"", page, StringComparison.Ordinal);
        Assert.Contains(">200 ml Sahne</textarea>", page, StringComparison.Ordinal);
        Assert.Contains("name=\"Form.Total\" value=\"75\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EditPage_DeletedOrUnknownRecipe_IsNotFound()
    {
        _host.Extras.SetDeleted("gratin", DateTimeOffset.UtcNow);

        var page = await _host.Client.GetStringAsync(new Uri("/recipe/gratin/bearbeiten", UriKind.Relative));

        Assert.DoesNotContain("name=\"Form.Title\"", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("9999")]
    public async Task Save_WithBadTime_KeepsInputAndSaysWhy(string time)
    {
        var token = await _host.TokenAsync("/recipe/gratin/bearbeiten");

        var resp = await _host.PostAsync("/recipe/gratin/bearbeiten", token,
            ("_handler", "recipe-edit"), ("Form.Sent", "1"), ("Form.Title", "Gratin neu"),
            ("Form.Ingredients", "300 ml Sahne"), ("Form.Prep", time));

        Assert.Equal(System.Net.HttpStatusCode.OK, resp.StatusCode);
        var page = await resp.Content.ReadAsStringAsync();
        Assert.Contains("value=\"Gratin neu\"", page, StringComparison.Ordinal);
        Assert.Contains("notice--error", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Save_WithABook_StoresIt_AndTheRecipePageShowsIt()
    {
        var token = await _host.TokenAsync("/recipe/gratin/bearbeiten");

        _ = await _host.PostAsync("/recipe/gratin/bearbeiten", token,
            ("_handler", "recipe-edit"), ("Form.Sent", "1"), ("Form.Title", "Kartoffelgratin"),
            ("Form.Ingredients", "200 ml Sahne"), ("Form.BookTitle", "Einfach kochen"), ("Form.BookPage", "42"));

        Assert.Equal(new DAOlicious.Web.Recipes.BookReference("Einfach kochen", null, "42"), _host.Extras.Get("gratin").Book);
        var page = await _host.Client.GetStringAsync(new Uri("/recipe/gratin", UriKind.Relative));
        Assert.Contains("Aus «Einfach kochen», S. 42", page, StringComparison.Ordinal);
        var edit = await _host.Client.GetStringAsync(new Uri("/recipe/gratin/bearbeiten", UriKind.Relative));
        Assert.Contains("name=\"Form.BookTitle\" value=\"Einfach kochen\"", edit, StringComparison.Ordinal);
        Assert.Contains("<option value=\"Einfach kochen\">", edit, StringComparison.Ordinal);
    }
}
