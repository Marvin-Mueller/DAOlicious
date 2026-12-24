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

        Assert.Contains("href=\"/recipe/gratin/edit\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EditPage_IsFilledFromTheRecipe()
    {
        var page = await _host.Client.GetStringAsync(new Uri("/recipe/gratin/edit", UriKind.Relative));

        Assert.Contains("value=\"Kartoffelgratin\"", page, StringComparison.Ordinal);
        Assert.Contains("value=\"200 ml Sahne\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"Form.Total\" value=\"75\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EditPage_DeletedOrUnknownRecipe_IsNotFound()
    {
        _host.Extras.SetDeleted("gratin", DateTimeOffset.UtcNow);

        var page = await _host.Client.GetStringAsync(new Uri("/recipe/gratin/edit", UriKind.Relative));

        Assert.DoesNotContain("name=\"Form.Title\"", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("9999")]
    public async Task Save_WithBadTime_KeepsInputAndSaysWhy(string time)
    {
        var token = await _host.TokenAsync("/recipe/gratin/edit");

        var resp = await _host.PostAsync("/recipe/gratin/edit", token,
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
        var token = await _host.TokenAsync("/recipe/gratin/edit");

        _ = await _host.PostAsync("/recipe/gratin/edit", token,
            ("_handler", "recipe-edit"), ("Form.Sent", "1"), ("Form.Title", "Kartoffelgratin"),
            ("Form.Ingredients", "200 ml Sahne"), ("Form.BookTitle", "Einfach kochen"), ("Form.BookPage", "42"));

        Assert.Equal(new DAOlicious.Web.Recipes.BookReference("Einfach kochen", null, "42"), _host.Extras.Get("gratin").Book);
        var page = await _host.Client.GetStringAsync(new Uri("/recipe/gratin", UriKind.Relative));
        Assert.Contains("Aus „Einfach kochen“, S.\u00a042", page, StringComparison.Ordinal);
        var edit = await _host.Client.GetStringAsync(new Uri("/recipe/gratin/edit", UriKind.Relative));
        Assert.Contains("name=\"Form.BookTitle\" value=\"Einfach kochen\"", edit, StringComparison.Ordinal);
        Assert.Contains("<option value=\"Einfach kochen\">", edit, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EditPage_ShowsOneRowPerIngredientAndStep_PlusAnEmptyOne()
    {
        var page = await _host.Client.GetStringAsync(new Uri("/recipe/gratin/edit", UriKind.Relative));

        Assert.Contains("name=\"Form.IngredientRows[0]\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"Form.StepRows[0]\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Form.Ingredients\"", page, StringComparison.Ordinal);
        // One empty row after the recipe's lines adds a line without script, with the example
        // only there; every field is numbered for screen readers.
        var rows = page.Split("name=\"Form.IngredientRows[").Length - 1;
        Assert.Contains($"name=\"Form.IngredientRows[{rows - 1}]\" class=\"input\" data-row-field", page, StringComparison.Ordinal);
        Assert.Equal(2, page.Split("placeholder=\"z. B. 200 g Mehl\"").Length);
        Assert.Contains("aria-label=\"Zutat 1\"", page, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Zutat 1 entfernen\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Save_WithRows_KeepsTheirLines_AndSkipsEmptyOnes()
    {
        var token = await _host.TokenAsync("/recipe/gratin/edit");

        var resp = await _host.PostAsync("/recipe/gratin/edit", token,
            ("_handler", "recipe-edit"), ("Form.Sent", "1"), ("Form.Title", "Gratin neu"),
            ("Form.IngredientRows[0]", "300 ml Sahne"), ("Form.IngredientRows[1]", ""), ("Form.IngredientRows[2]", "1 kg Kartoffeln"),
            ("Form.StepRows[0]", "Alles schichten.\nDann backen."), ("Form.Prep", "abc"));

        var page = await resp.Content.ReadAsStringAsync();
        Assert.Contains("name=\"Form.IngredientRows[0]\" value=\"300 ml Sahne\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"Form.IngredientRows[1]\" value=\"1 kg Kartoffeln\"", page, StringComparison.Ordinal);
        Assert.Contains("Alles schichten. Dann backen.</textarea>", page, StringComparison.Ordinal);
    }
}
