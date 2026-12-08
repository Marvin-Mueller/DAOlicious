using System.Net;
using DAOlicious.Domain;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>The "low FODMAP" shortcut on the person page (wish 8a): expands on the server, also without script.</summary>
public sealed class LowFodmapProfileTests : ProfileHostTestBase
{
    private async Task<IntoleranceSettings> SaveAsync(string name, params KeyValuePair<string, string>[] fields)
    {
        using var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var html = await client.GetStringAsync(new Uri("/profile/person/neu", UriKind.Relative));
        const string marker = "name=\"__RequestVerificationToken\" value=\"";
        var start = html.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
        var token = html[start..html.IndexOf('"', start, StringComparison.Ordinal)];

        using var form = new FormUrlEncodedContent(
            [new("__RequestVerificationToken", token), new("id", ""), new("name", name), .. fields]);
        using var resp = await client.PostAsync(new Uri("/profile/speichern", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        return Assert.Single(People.GetAll(), p => p.Name == name).Settings;
    }

    [Fact]
    public async Task Shortcut_AvoidsAllFiveGroups_AndTurnsLactoseOn()
    {
        var saved = await SaveAsync("Fodi", KeyValuePair.Create("avoid", "Egg"), KeyValuePair.Create("lowFodmap", "true"));

        Assert.Equal(Fodmap.Traits | FoodTraits.Egg, saved.Avoid);
        Assert.True(saved.LactoseActive);
        Assert.True(Fodmap.IsLowFodmap(saved));
    }

    [Fact]
    public async Task SingleGroup_CanBePickedAlone()
    {
        var saved = await SaveAsync("Gosi", KeyValuePair.Create("avoid", "Gos"));

        Assert.Equal(FoodTraits.Gos, saved.Avoid);
        Assert.False(saved.LactoseActive);
    }

    [Fact]
    public async Task PersonPage_TicksShortcut_WhenAllFiveAreAvoided()
    {
        var saved = await SaveAsync("Lowi", KeyValuePair.Create("lowFodmap", "true"));
        var person = Assert.Single(People.GetAll(), p => p.Name == "Lowi");

        var html = await Client.GetStringAsync(new Uri($"/profile/person/{person.Id}", UriKind.Relative));

        Assert.True(Fodmap.IsLowFodmap(saved));
        Assert.Matches("name=\"lowFodmap\" value=\"true\" checked", html);
    }

    private static KeyValuePair<string, string>[] FiveGroups() =>
        [.. Fodmap.Traits.ToString().Split(", ").Select(t => KeyValuePair.Create("avoid", t))];

    [Fact]
    public async Task FiveGroupsWithLactoseOff_StayAsTheyAre_WhenTheShortcutIsUntouched()
    {
        // As the page renders it for such a person: shortcut unticked, so "was" is false too.
        var saved = await SaveAsync("Ohne", [.. FiveGroups(), KeyValuePair.Create("lowFodmapWas", "false")]);

        Assert.Equal(Fodmap.Traits, saved.Avoid);
        Assert.False(saved.LactoseActive);
    }

    [Fact]
    public async Task TurningLactoseOff_KeepsTheGroups_WhileTheShortcutStaysTicked()
    {
        // Without script the shortcut stays ticked when only lactose is switched off.
        var saved = await SaveAsync("Laktosefrei",
            [.. FiveGroups(), KeyValuePair.Create("lowFodmap", "true"), KeyValuePair.Create("lowFodmapWas", "true")]);

        Assert.Equal(Fodmap.Traits, saved.Avoid);
        Assert.False(saved.LactoseActive);
    }

    [Fact]
    public async Task UntickingTheShortcut_ClearsTheFiveGroups_ButKeepsOthers()
    {
        var saved = await SaveAsync("Weg",
            [.. FiveGroups(), KeyValuePair.Create("avoid", "Egg"), KeyValuePair.Create("lactose", "true"), KeyValuePair.Create("lowFodmapWas", "true")]);

        Assert.Equal(FoodTraits.Egg, saved.Avoid);
        Assert.True(saved.LactoseActive);
    }

    [Fact]
    public async Task PersonPage_LeavesShortcutUnticked_WhenLactoseIsOff()
    {
        _ = await SaveAsync("Nolac", [.. FiveGroups()]);
        var person = Assert.Single(People.GetAll(), p => p.Name == "Nolac");

        var html = await Client.GetStringAsync(new Uri($"/profile/person/{person.Id}", UriKind.Relative));

        Assert.DoesNotMatch("name=\"lowFodmap\" value=\"true\" checked", html);
        Assert.Contains("name=\"lowFodmapWas\" value=\"false\"", html, StringComparison.Ordinal);
    }
}
