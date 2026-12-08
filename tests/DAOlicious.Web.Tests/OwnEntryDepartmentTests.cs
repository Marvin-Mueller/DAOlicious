using DAOlicious.Data;

namespace DAOlicious.Web.Tests;

/// <summary>Own entries on the shopping list get a department: picked in the form or guessed.</summary>
public sealed partial class ShoppingEndpointsTests
{
    [Fact]
    public async Task AddOwnEntry_WithAPickedDepartment_SortsItThere()
    {
        _ = _list.AddOwn("Batterien");
        _ = await PostAsync("/einkauf", "/einkauf/eigener", new() { ["name"] = "Erbsen", ["department"] = "frozen" });

        Assert.Equal("frozen", _list.GetAll().Single(e => e.Name == "Erbsen").Department);
        var html = await _client.GetStringAsync(new Uri("/einkauf", UriKind.Relative));
        Assert.Contains("id=\"shop-dept-frozen\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AddOwnEntry_OnAutomatic_GuessesFromTheStoredNames()
    {
        _query.Departments["Tomate"] = "produce";

        _ = await PostAsync("/einkauf", "/einkauf/eigener", new() { ["name"] = "Bio-Tomaten", ["department"] = "" });

        Assert.Equal("produce", Assert.Single(_list.GetAll()).Department);
    }

    [Fact]
    public async Task AddOwnEntry_WithoutAGuess_OrWithAnUnreadableDb_LandsUnderOther()
    {
        _ = await PostAsync("/einkauf", "/einkauf/eigener", new() { ["name"] = "Batterien", ["department"] = "" });
        _query.Failure = new InvalidOperationException("database is locked");
        _ = await PostAsync("/einkauf", "/einkauf/eigener", new() { ["name"] = "Tomaten", ["department"] = "nonsense" });

        Assert.All(_list.GetAll(), e => Assert.Null(e.Department));
        Assert.Equal(2, _list.GetAll().Count);
    }

    [Fact]
    public async Task OwnEntryTypedOffline_IsGuessedOnSync()
    {
        _query.Departments["Milch"] = "dairy";

        var resp = await PostAsync("/einkauf", "/einkauf/abgleich", new() { ["ownId"] = "abcd1234", ["ownName"] = "Milch" });

        Assert.Equal(System.Net.HttpStatusCode.NoContent, resp.StatusCode);
        Assert.Equal("dairy", Assert.Single(_list.GetAll()).Department);
    }

    [Fact]
    public async Task Page_OffersTheDepartments_WithAutomaticFirst()
    {
        var html = await _client.GetStringAsync(new Uri("/einkauf", UriKind.Relative));

        Assert.Matches("<select id=\"shop-add-dept\" name=\"department\"[^>]*>\\s*<option value=\"\" selected>Abteilung: automatisch</option>", html);
        var start = html.IndexOf("id=\"shop-add-dept\"", StringComparison.Ordinal);
        var picker = html[start..html.IndexOf("</select>", start, StringComparison.Ordinal)];
        Assert.Equal(ShoppingDepartments.Order.Count + 1, picker.Split("<option ").Length - 1);
    }

    [Fact]
    public async Task MovedOwnEntry_IsAddedToThatDepartmentNextTime_OnAutomatic()
    {
        _query.Departments["Kerzen"] = "pantry";
        _ = await PostAsync("/einkauf", "/einkauf/eigener", new() { ["name"] = "Kerzen", ["department"] = "" });
        Assert.Equal("pantry", Assert.Single(_list.GetAll()).Department);

        _ = await PostAsync("/einkauf", "/einkauf/gang", new() { ["key"] = "KERZEN", ["department"] = "other" });
        _list.Toggle("KERZEN");
        _list.RemoveDone();
        _ = await PostAsync("/einkauf", "/einkauf/eigener", new() { ["name"] = "kerzen", ["department"] = "" });

        // Moved to "Other" by hand: the remembered choice beats the guess from the recipe DB.
        Assert.Null(Assert.Single(_list.GetAll()).Department);
    }

    [Fact]
    public async Task PickedDepartment_IsRemembered_ForOfflineAndAutomaticAdds()
    {
        _ = await PostAsync("/einkauf", "/einkauf/eigener", new() { ["name"] = "Hafermilch", ["department"] = "drinks" });

        _ = await PostAsync("/einkauf", "/einkauf/abgleich", new() { ["ownId"] = "abcd1234", ["ownName"] = "Hafermilch" });

        Assert.All(_list.GetAll(), e => Assert.Equal("drinks", e.Department));
        Assert.Equal(2, _list.GetAll().Count);
    }
}
