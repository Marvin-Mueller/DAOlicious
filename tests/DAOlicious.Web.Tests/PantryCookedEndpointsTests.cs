using System.Net;
using DAOlicious.Data;
using DAOlicious.Web.Shopping;

namespace DAOlicious.Web.Tests;

/// <summary>"Was ist aufgebraucht?" on the cooking mode's last screen (wish 20b part 2).</summary>
public sealed partial class ShoppingEndpointsTests
{
    private const string CookPath = "/recipe/gratin/kochen";

    [Fact]
    public async Task Cooked_SheetShowsWhatTheRecipeUsed_AndSavingTakesItOut()
    {
        var pantry = Pantry;
        _ = pantry.Add("Kartoffeln", "vegetables", new DateOnly(2026, 12, 1));
        _ = pantry.Update("KARTOFFELN", 1000, "g", null);
        _ = pantry.Add("Laktosefreie Sahne", "dairy", new DateOnly(2026, 12, 1));
        _ = pantry.Add("Tee", "drinks", new DateOnly(2026, 12, 1));

        var sheet = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(CookPath, UriKind.Relative)));
        Assert.Contains("Was ist aufgebraucht?", sheet, StringComparison.Ordinal);
        Assert.Contains("800 g abgezogen, 200 g bleiben", sheet, StringComparison.Ordinal);
        Assert.Contains("Menge unklar", sheet, StringComparison.Ordinal);
        Assert.DoesNotContain(">Tee<", sheet, StringComparison.Ordinal);

        var resp = await PostAsync(CookPath, PantryCookedEndpoints.CookedPath,
            new() { ["recipeId"] = "gratin", ["schritt"] = "3", ["leer"] = "LAKTOSEFREIE SAHNE" });

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal($"{CookPath}?{PantryCookedEndpoints.DoneParam}=2#schritt-3", resp.Headers.Location?.OriginalString);
        var left = pantry.All();
        Assert.Equal(["Kartoffeln", "Tee"], left.Select(p => p.Name));
        Assert.Equal([new PantryAmount(200, "g")], left[0].Amounts);
        _ = Assert.NotNull(left[0].Opened);

        var done = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"{CookPath}?{PantryCookedEndpoints.DoneParam}=2", UriKind.Relative)));
        Assert.Contains("Zu Hause angepasst: 2 Sachen", done, StringComparison.Ordinal);
        Assert.DoesNotContain("Was ist aufgebraucht?", done, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cooked_NothingAtHome_ShowsNoSheet_AndAnUnknownRecipeChangesNothing()
    {
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri(CookPath, UriKind.Relative)));
        Assert.DoesNotContain("Was ist aufgebraucht?", page, StringComparison.Ordinal);

        _ = Pantry.Add("Kartoffeln", "vegetables", new DateOnly(2026, 12, 1));
        var resp = await PostAsync(CookPath, PantryCookedEndpoints.CookedPath, new() { ["recipeId"] = "gibts-nicht", ["leer"] = "KARTOFFELN" });

        Assert.Equal(PantryEndpoints.PagePath, resp.Headers.Location?.OriginalString);
        _ = Assert.Single(Pantry.All());
    }

    [Fact]
    public async Task Cooked_AsWritten_TakesOutTheOriginal_AndNothingChangedShowsNoStatus()
    {
        _ = Pantry.Add("Sahne", "dairy", new DateOnly(2026, 12, 1));
        _ = Pantry.Add("Laktosefreie Sahne", "dairy", new DateOnly(2026, 12, 1));
        _ = Pantry.Add("Tee", "drinks", new DateOnly(2026, 12, 1));

        var sheet = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri($"{CookPath}?fassung=original", UriKind.Relative)));
        Assert.Contains("value=\"SAHNE\"", sheet, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"LAKTOSEFREIE SAHNE\"", sheet, StringComparison.Ordinal);

        var resp = await PostAsync(CookPath, PantryCookedEndpoints.CookedPath,
            new() { ["recipeId"] = "gratin", ["schritt"] = "2", ["fassung"] = "original", ["leer"] = "SAHNE" });

        Assert.Equal($"{CookPath}?fassung=original&{PantryCookedEndpoints.DoneParam}=1#schritt-2", resp.Headers.Location?.OriginalString);
        Assert.Equal(["Laktosefreie Sahne", "Tee"], Pantry.All().Select(p => p.Name));

        _ = Pantry.UseUp("LAKTOSEFREIE SAHNE");
        var none = await PostAsync(CookPath, PantryCookedEndpoints.CookedPath, new() { ["recipeId"] = "gratin", ["schritt"] = "2" });
        Assert.Equal($"{CookPath}#schritt-2", none.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData(null, null, 4, null, "/recipe/r%201/kochen#schritt-4")]
    [InlineData("1", "original", 2, 3, "/recipe/r%201/kochen?original=1&fassung=original&aufgebraucht=3#schritt-2")]
    [InlineData("x", "y", -1, 0, "/recipe/r%201/kochen?aufgebraucht=0#schritt-0")]
    public void CookAddress_KeepsTheVersionCooked(string? original, string? version, int step, int? changed, string expected) =>
        Assert.Equal(expected, PantryCookedEndpoints.CookAddress("r 1", original, version, step, changed));
}
