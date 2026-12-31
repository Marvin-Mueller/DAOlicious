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

        Assert.StartsWith("/profile/person/new?empty=1&typed=Ria%20%26%20Co&", back, StringComparison.Ordinal);
        Assert.EndsWith("&today=1&returnUrl=%2Fweek", back, StringComparison.Ordinal);
        Assert.DoesNotContain(People.GetAll(), p => p.Name == "Ria & Co");
        var html = await Client.GetStringAsync(new Uri(back, UriKind.Relative));
        Assert.Contains("value=\"Ria &amp; Co\"", html, StringComparison.Ordinal);
        Assert.DoesNotMatch("data-no-restrictions[^>]*\\shidden", html);
    }

    [Fact]
    public async Task NothingChosen_KeepsWhatWasFilledIn()
    {
        var back = await SaveAsync("Ria", new("householdShown", "true"), new("mildShown", "true"), new("mild", "true"),
            new("ageGroup", "School"), new("appetite", "Big"), new("dislikes", "Koriander"), new("dislikes", "Oliven"), new("tolerated", "Tomate"));

        var html = await Client.GetStringAsync(new Uri(back, UriKind.Relative));

        Assert.DoesNotMatch("id=\"household\"[^>]*\\schecked", html);
        Assert.Matches("id=\"mild\"[^>]*\\schecked", html);
        Assert.Matches("<option value=\"School\"[^>]*\\sselected", html);
        Assert.Matches("name=\"appetite\" value=\"Big\"[^>]*\\schecked", html);
        Assert.Matches("name=\"dislikes\" value=\"Koriander\"", html);
        Assert.Matches("name=\"dislikes\" value=\"Oliven\"", html);
        Assert.Matches("name=\"tolerated\" value=\"Tomate\"", html);
    }

    [Theory]
    [InlineData("x")]
    [InlineData(" , ")]
    public async Task LeftoverInNotTolerated_IsNoChoice(string typed) =>
        Assert.StartsWith("/profile/person/new?empty=1&", await SaveAsync("Ria", new KeyValuePair<string, string>("notTolerated", typed)), StringComparison.Ordinal);

    [Fact]
    public async Task Welcome_SavedWithNothingChosen_AsksToo()
    {
        var alex = People.Save(null, "Alex", IntoleranceSettings.Unrestricted);
        var welcome = $"/profile/person/{alex.Id}?welcome=1";
        await using var signedIn = SignedInAs(alex.Id);
        using var client = signedIn.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        Assert.Contains("data-asks-restrictions", await client.GetStringAsync(new Uri(welcome, UriKind.Relative)), StringComparison.Ordinal);

        using var resp = await client.PostFormAsync(welcome, "/profile/save",
            [new("id", alex.Id), new("name", "Alexa"), new("diet", "Omnivore"), new("restrictionsAsked", "true"), new("ageGroup", "School"),
             new("learnedShown", "pilz"), new("learnedShown", "lachs"), new("learned", "lachs")]);

        var back = resp.Headers.Location!.OriginalString;
        Assert.StartsWith($"/profile/person/{alex.Id}?empty=1&typed=Alexa&", back, StringComparison.Ordinal);
        Assert.Equal("Alex", People.Find(alex.Id)!.Name);
        var html = await client.GetStringAsync(new Uri(back, UriKind.Relative));
        Assert.DoesNotMatch("data-no-restrictions[^>]*\\shidden", html);
        Assert.Contains("value=\"Alexa\"", html, StringComparison.Ordinal);
        Assert.Matches("<option value=\"School\"[^>]*\\sselected", html);
        Assert.Matches("name=\"learned\" value=\"pilz\"(?! checked)", html);
        Assert.DoesNotContain("value=\"lachs\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StoredPerson_IsNotAsked() =>
        Assert.DoesNotContain("data-asks-restrictions",
            await Client.GetStringAsync(new Uri($"/profile/person/{LactoseOnly.Id}?welcome=1&empty=1", UriKind.Relative)), StringComparison.Ordinal);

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
