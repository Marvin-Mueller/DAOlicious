using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>"Mag es mild" (docs/plans/kids.md point 4): stored per person, preset for young children, hot lines noted on the recipe page.</summary>
public sealed class KidsMildTests : ProfileHostTestBase
{
    private static async Task<HttpResponseMessage> SaveAsync(HttpClient client, string id, string name, string ageGroup, bool? mild)
    {
        var html = await client.GetStringAsync(new Uri("/profile/person/neu", UriKind.Relative));
        const string marker = "name=\"__RequestVerificationToken\" value=\"";
        var start = html.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
        var token = html[start..html.IndexOf('"', start, StringComparison.Ordinal)];
        List<KeyValuePair<string, string>> fields =
        [
            new("__RequestVerificationToken", token),
            new("id", id),
            new("name", name),
            new("ageGroup", ageGroup),
        ];
        if (mild is { } on)
        {
            fields.Add(new("mildShown", "true"));
            if (on)
            {
                fields.Add(new("mild", "true"));
            }
        }

        using var form = new FormUrlEncodedContent(fields);
        return await client.PostAsync(new Uri("/profile/speichern", UriKind.Relative), form);
    }

    [Fact]
    public async Task ToddlerChosen_StartsMild_ThenTheSwitchDecides()
    {
        using var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        _ = await SaveAsync(client, "", "Mia", "Toddler", mild: false);
        var mia = Assert.Single(People.GetAll(), p => p.Name == "Mia");
        Assert.True(mia.LikesMild());

        _ = await SaveAsync(client, mia.Id, "Mia", "Toddler", mild: false);
        Assert.False(People.Find(mia.Id)!.LikesMild());

        // An older form without the switch keeps the stored value.
        _ = await SaveAsync(client, mia.Id, "Mia", "Toddler", mild: null);
        Assert.False(People.Find(mia.Id)!.LikesMild());
    }

    [Fact]
    public async Task Adult_CanLikeItMild_AndThePageShowsTheSwitch()
    {
        using var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        _ = await SaveAsync(client, "", "Noa", "Adult", mild: true);

        var noa = Assert.Single(People.GetAll(), p => p.Name == "Noa");
        Assert.True(noa.LikesMild());
        var page = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"/profile/person/{noa.Id}", UriKind.Relative)));
        Assert.Contains("Mag es mild", page, StringComparison.Ordinal);
        Assert.Matches("id=\"mild\" name=\"mild\" value=\"true\" checked", page);
    }

    [Fact]
    public async Task RecipePage_NotesHotLines_ForMildPeopleOnly()
    {
        Query.Setup("curry", TestData.MakeDetail("curry", Verdict.Green) with
        {
            Ingredients =
            [
                new("200 g Reis", "reis", 200, "g", "Defining"),
                new("1 Chilischote", "chilischote", 1, null, "Supporting", Tastes: ["hot"]),
            ],
        });
        _ = People.Save(null, "Mia", IntoleranceSettings.Default, ageGroup: AgeGroup.Toddler, mild: true);
        using var req = new HttpRequestMessage(HttpMethod.Get, "/recipe/curry");
        req.Headers.Add("Cookie", $"{AudienceResolver.CookieName}={AudienceResolver.AllKey}");

        var html = WebUtility.HtmlDecode(await (await Client.SendAsync(req)).Content.ReadAsStringAsync());

        Assert.Contains("Scharf für Mia", html, StringComparison.Ordinal);
        Assert.Contains("Im Rezept: 1 Chilischote", html, StringComparison.Ordinal);
        Assert.Contains("Nimm die milde Portion vor dem Würzen ab", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Scharf für Nur Laktose", html, StringComparison.Ordinal);
    }

    [Fact]
    public void StoredToddler_WithoutTheSwitch_LikesItMild()
    {
        // A child saved before the switch existed: no "mild" in the file, the band decides.
        var mia = People.Save(null, "Mia", IntoleranceSettings.Default, ageGroup: AgeGroup.Toddler);
        var stored = People.Find(mia.Id)!;

        Assert.Null(stored.Mild);
        Assert.True(stored.LikesMild());
        Assert.False((stored with { AgeGroup = AgeGroup.Adult }).LikesMild());
    }

    [Fact]
    public async Task RecipePage_DislikedHotLine_GetsOneNoteOnly()
    {
        Query.Setup("curry", TestData.MakeDetail("curry", Verdict.Green) with
        {
            Ingredients = [new("1 Chilischote", "chilischote", 1, null, "Supporting", Tastes: ["hot"])],
        });
        _ = People.Save(null, "Mia", IntoleranceSettings.Default, ["chilischote"], ageGroup: AgeGroup.Toddler, mild: true);
        using var req = new HttpRequestMessage(HttpMethod.Get, "/recipe/curry");
        req.Headers.Add("Cookie", $"{AudienceResolver.CookieName}={AudienceResolver.AllKey}");

        var html = WebUtility.HtmlDecode(await (await Client.SendAsync(req)).Content.ReadAsStringAsync());

        Assert.DoesNotContain("Scharf für Mia", html, StringComparison.Ordinal);
        Assert.Contains("Im Rezept: 1 Chilischote", html, StringComparison.Ordinal);
    }
}
