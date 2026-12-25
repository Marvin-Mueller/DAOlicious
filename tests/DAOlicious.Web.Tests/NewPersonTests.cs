using System.Net;
using DAOlicious.Domain;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>"Add person" presets no intolerance and asks once when nothing was chosen.</summary>
public sealed class NewPersonTests : ProfileHostTestBase
{
    private async Task<string> SaveAsync(string name, params KeyValuePair<string, string>[] fields)
    {
        using var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        using var resp = await client.PostFormAsync("/profile/person/new", "/profile/save",
            [new("id", ""), new("name", name), new("diet", "Omnivore"), new("restrictionsAsked", "true"), .. fields]);
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        return resp.Headers.Location!.OriginalString;
    }

    [Fact]
    public async Task Page_StartsWithNothingTicked()
    {
        var html = await Client.GetStringAsync(new Uri("/profile/person/new", UriKind.Relative));

        Assert.DoesNotMatch("id=\"(histamine|lactose)\"[^>]*\\schecked", html);
        Assert.Matches("data-no-restrictions[^>]*\\shidden", html);
    }

    [Fact]
    public async Task NothingChosen_IsNotSaved_AndAsks()
    {
        var back = await SaveAsync("Ria & Co", new("today", "true"), new("returnUrl", "/week"));

        Assert.Equal("/profile/person/new?empty=1&typed=Ria%20%26%20Co&today=1&returnUrl=%2Fweek", back);
        Assert.DoesNotContain(People.GetAll(), p => p.Name == "Ria & Co");
        var html = await Client.GetStringAsync(new Uri(back, UriKind.Relative));
        Assert.Contains("value=\"Ria &amp; Co\"", html, StringComparison.Ordinal);
        Assert.DoesNotMatch("data-no-restrictions[^>]*\\shidden", html);
    }

    [Fact]
    public async Task AnsweredNoRestrictions_IsSavedWithout()
    {
        Assert.Equal("/profile?saved=1", await SaveAsync("Ria", new KeyValuePair<string, string>("unrestricted", "true")));

        Assert.False(Assert.Single(People.GetAll(), p => p.Name == "Ria").Settings.HasRestrictions());
    }

    [Fact]
    public async Task OneChoice_IsSavedWithoutAsking()
    {
        Assert.Equal("/profile?saved=1", await SaveAsync("Zoe", new KeyValuePair<string, string>("avoid", "Gluten")));

        var zoe = Assert.Single(People.GetAll(), p => p.Name == "Zoe").Settings;
        Assert.Equal(FoodTraits.Gluten, zoe.Avoid);
        Assert.False(zoe.HistamineActive || zoe.LactoseActive);
    }
}
