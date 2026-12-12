using System.Net;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>Own lines typed in offline keep the department picked in the form (ADR 0017).</summary>
public sealed partial class ShoppingEndpointsTests
{
    private async Task<HttpResponseMessage> SyncOwnAsync(params (string Field, string Value)[] fields)
    {
        var html = await _client.GetStringAsync(new Uri("/shopping", UriKind.Relative));
        using var form = new FormUrlEncodedContent([
            new("__RequestVerificationToken", TokenPattern().Match(html).Groups[1].Value),
            .. fields.Select(f => new KeyValuePair<string, string>(f.Field, f.Value)),
        ]);
        return await _client.PostAsync(new Uri(ShoppingEndpoints.SyncPath, UriKind.Relative), form);
    }

    [Fact]
    public async Task OwnEntryTypedOffline_KeepsThePickedDepartment_AndGuessesOnAutomatic()
    {
        _query.Departments["Milch"] = "dairy";

        var resp = await SyncOwnAsync(
            ("ownId", "abcd1234"), ("ownName", "Erbsen"), ("ownDepartment", "frozen"),
            ("ownId", "abcd5678"), ("ownName", "Milch"), ("ownDepartment", ""));

        Assert.Equal(HttpStatusCode.NoContent, resp.StatusCode);
        Assert.Equal("frozen", _list.GetAll().Single(e => e.Name == "Erbsen").Department);
        Assert.Equal("dairy", _list.GetAll().Single(e => e.Name == "Milch").Department);
    }

    [Fact]
    public async Task OwnEntryTypedOffline_TeachesThePickedDepartment_OnlyWhenItIsAdded()
    {
        (string, string)[] picked = [("ownId", "abcd1234"), ("ownName", "Kerzen"), ("ownDepartment", "pantry")];
        _ = await SyncOwnAsync(picked);
        _ = await PostAsync("/shopping", "/shopping/aisle", new() { ["key"] = "KERZEN", ["department"] = "other" });

        // A replay of the same sync must not undo the move the aisle memory learnt since.
        _ = await SyncOwnAsync(picked);
        _list.Toggle("KERZEN");
        _list.RemoveDone();
        _ = await PostAsync("/shopping", "/shopping/own", new() { ["name"] = "Kerzen", ["department"] = "" });

        Assert.Null(Assert.Single(_list.GetAll()).Department);
    }

    [Fact]
    public async Task OwnEntryTypedOffline_WithADepartmentCountThatDoesNotMatch_IsRejected()
    {
        var resp = await SyncOwnAsync(
            ("ownId", "abcd1234"), ("ownName", "Erbsen"), ("ownDepartment", "frozen"),
            ("ownId", "abcd5678"), ("ownName", "Milch"));

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.Empty(_list.GetAll());
    }
}
