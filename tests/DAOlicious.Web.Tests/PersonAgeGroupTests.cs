using System.Net;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>Age group on the person page (docs/plans/kids.md, wish 26b).</summary>
public sealed class PersonAgeGroupTests : ProfileHostTestBase
{
    private static async Task<HttpResponseMessage> SaveAsync(HttpClient client, string id, string name, string ageGroup, string? appetite = null)
    {
        var html = await client.GetStringAsync(new Uri("/profile/person/neu", UriKind.Relative));
        const string marker = "name=\"__RequestVerificationToken\" value=\"";
        var start = html.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
        var token = html[start..html.IndexOf('"', start, StringComparison.Ordinal)];
        using var form = new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("id", id),
            new("name", name),
            new("ageGroup", ageGroup),
            .. appetite is null ? Array.Empty<KeyValuePair<string, string>>() : [new("appetite", appetite)],
        ]);
        return await client.PostAsync(new Uri("/profile/speichern", UriKind.Relative), form);
    }

    [Fact]
    public async Task SaveProfile_StoresTheAgeGroup_AndThePageShowsTheShare()
    {
        using var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        var resp = await SaveAsync(client, "", "Mia", "Toddler");

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        var mia = Assert.Single(People.GetAll(), p => p.Name == "Mia");
        Assert.Equal(AgeGroup.Toddler, mia.AgeGroup);
        var page = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"/profile/person/{mia.Id}", UriKind.Relative)));
        Assert.Contains("<option value=\"Toddler\" selected", page, StringComparison.Ordinal);
        Assert.Contains("Mia isst etwa die Hälfte einer Erwachsenenportion.", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("4")]
    [InlineData("Baby")]
    [InlineData("")]
    public async Task SaveProfile_UnknownAgeGroup_KeepsTheStoredOne(string value)
    {
        using var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var kid = People.Save(null, "Noa", IntoleranceSettings.Default, ageGroup: AgeGroup.School);

        _ = await SaveAsync(client, kid.Id, "Noa", value);

        Assert.Equal(AgeGroup.School, Assert.Single(People.GetAll(), p => p.Id == kid.Id).AgeGroup);
    }

    [Fact]
    public async Task SaveProfile_StoresTheAppetite_AndThePageShowsTheShare()
    {
        using var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        _ = await SaveAsync(client, "", "Robin", "Adult", "Big");

        var robin = Assert.Single(People.GetAll(), p => p.Name == "Robin");
        Assert.Equal(Appetite.Big, robin.Appetite);
        var page = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"/profile/person/{robin.Id}", UriKind.Relative)));
        Assert.Contains("value=\"Big\" checked", page, StringComparison.Ordinal);
        Assert.Contains("Robin isst etwa ein Viertel mehr als eine Erwachsenenportion.", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveProfile_WithoutAppetite_KeepsTheStoredOne()
    {
        using var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var noa = People.Save(null, "Noa", IntoleranceSettings.Default, appetite: Appetite.Small);

        _ = await SaveAsync(client, noa.Id, "Noa", "Adult");

        Assert.Equal(Appetite.Small, Assert.Single(People.GetAll(), p => p.Id == noa.Id).Appetite);
    }

    [Fact]
    public void Store_ReadsOlderFiles_AsAdults()
    {
        var path = Path.Combine(Dir, "old-profiles.json");
        File.WriteAllText(path, """[ { "id": "a", "name": "Alt", "settings": { "histamineActive": true } } ]""");

        var person = Assert.Single(new ProfileStore(path).GetAll());
        Assert.Equal(AgeGroup.Adult, person.AgeGroup);
        Assert.Equal(Appetite.Normal, person.Appetite);
    }
}
