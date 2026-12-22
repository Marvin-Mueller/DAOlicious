using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>"What didn't agree with you?": common causes on the person page, noted with one tap.</summary>
public sealed class TriedCommonCausesTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 12, 7);
    private const string PersonPage = $"/profile/person/{ProfileStore.DefaultId}";
    private readonly RecipeListEndpointTests _host = new();

    public TriedCommonCausesTests()
    {
        _host.Setup(Recipe("suppe", "Spinatsuppe", "spinat", "knoblauch"));
        _host.Setup(Recipe("pasta", "Knoblauchpasta", "knoblauch", "rahm"));
        _host.Setup(Recipe("curry", "Curry", "knoblauch", "spinat"));
    }

    private ProfileStore People => _host.Services.GetRequiredService<ProfileStore>();

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();

    private static RecipeDetail Recipe(string id, string title, params string[] loaded) => new(
        id, title, "manual", Verdict.Yellow, false,
        [.. loaded.Select(n => new RecipeIngredientDto($"1 {n}", n, 1, null, "Supporting"))],
        [.. loaded.Select(n => new FlaggedIngredientDto(
            char.ToUpperInvariant(n[0]) + n[1..], "Supporting", "Uncertain", [], false, "None", null, CanonicalName: n))],
        []);

    private void No(params string[] ids)
    {
        foreach (var id in ids)
        {
            _ = _host.Extras.SetTried(id, ProfileStore.DefaultId, tolerated: false, null, Day);
        }
    }

    [Fact]
    public void For_CountsOnlyThisPersonsNoAnswers_OnRecipesNotDeleted()
    {
        No("suppe", "pasta");
        _ = _host.Extras.SetTried("curry", ProfileStore.DefaultId, tolerated: true, null, Day);
        _ = _host.Extras.SetTried("curry", "someone-else", tolerated: false, null, Day);
        var person = People.Find(ProfileStore.DefaultId)!;

        var causes = Recipes.TriedCommonCauses.For(person, _host.Extras.GetAll(), Lookup);

        // The tolerated curry (knoblauch, spinat) weighs against; the other person's "No" does not count.
        Assert.Equal(new CommonCause("knoblauch", "Knoblauch", 2, 2, 1, 1), Assert.Single(causes));

        _host.Extras.SetDeleted("pasta", DateTimeOffset.UnixEpoch);
        Assert.Empty(Recipes.TriedCommonCauses.For(person, _host.Extras.GetAll(), Lookup));
    }

    private RecipeDetail? Lookup(string id) => _host.Services.GetRequiredService<IRecipeQuery>().GetById(id);

    [Fact]
    public async Task PersonPage_ShowsCommonCauses_OnlyWhenTheyRepeat()
    {
        No("suppe");
        var before = await _host.Client.GetStringAsync(new Uri(PersonPage, UriKind.Relative));
        Assert.DoesNotContain("id=\"ursachen\"", before, StringComparison.Ordinal);

        No("pasta", "curry");
        var page = await _host.Client.GetStringAsync(new Uri(PersonPage, UriKind.Relative));

        Assert.Contains("id=\"ursachen\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"word\" value=\"knoblauch\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"word\" value=\"spinat\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"word\" value=\"rahm\"", page, StringComparison.Ordinal);
        Assert.True(page.IndexOf("value=\"knoblauch\"", StringComparison.Ordinal) < page.IndexOf("value=\"spinat\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PersonPage_SaysWhenACauseWasInToleratedRecipesToo()
    {
        _host.Setup(Recipe("salat", "Spinatsalat", "spinat"));
        No("suppe", "pasta", "curry");
        _ = _host.Extras.SetTried("salat", ProfileStore.DefaultId, tolerated: true, null, Day);

        var page = System.Net.WebUtility.HtmlDecode(await _host.Client.GetStringAsync(new Uri(PersonPage, UriKind.Relative)));

        Assert.Contains("share-row__count\">3 von 3<", page, StringComparison.Ordinal);
        Assert.Contains("share-row__name\">vertragen<", page, StringComparison.Ordinal);
        Assert.Contains("share-row__count\">1 von 1<", page, StringComparison.Ordinal);
        Assert.Contains("Gemerkt zählen sie für die Ampel", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Post_NotesTheCause_AndThePageConfirms()
    {
        No("suppe", "pasta", "curry");
        var token = await _host.TokenAsync(PersonPage);

        var resp = await _host.PostAsync("/profile/cause/remember", token,
            ("personId", ProfileStore.DefaultId), ("word", "KNOBLAUCH"));

        // The canonical word is stored, not the posted spelling.
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal($"{PersonPage}?cause=knoblauch&name=Knoblauch#ursachen", resp.Headers.Location?.OriginalString);
        Assert.Equal(["knoblauch"], People.Find(ProfileStore.DefaultId)?.Settings.NotTolerated);

        var page = await _host.Client.GetStringAsync(new Uri($"{PersonPage}?cause=knoblauch&name=Knoblauch", UriKind.Relative));
        Assert.Contains("notice--success", page, StringComparison.Ordinal);
        Assert.Contains("Knoblauch steht jetzt", page, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"word\" value=\"knoblauch\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PersonPage_ConfirmsOnlyAWordThatWasReallyNoted()
    {
        var page = await _host.Client.GetStringAsync(new Uri($"{PersonPage}?cause=spinat&name=Spinat", UriKind.Relative));

        Assert.DoesNotContain("steht jetzt", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Post_KeepsAChangeSavedInTheMeantime()
    {
        No("suppe", "pasta", "curry");
        var token = await _host.TokenAsync(PersonPage);

        _ = await _host.PostAsync("/profile/cause/remember", token, ("personId", ProfileStore.DefaultId), ("word", "knoblauch"));
        _ = await _host.PostAsync("/profile/cause/remember", token, ("personId", ProfileStore.DefaultId), ("word", "spinat"));

        Assert.Equal(["knoblauch", "spinat"], People.Find(ProfileStore.DefaultId)?.Settings.NotTolerated);
    }

    [Fact]
    public async Task Post_OfAWordThatIsNotACommonCause_ChangesNothing()
    {
        No("suppe", "pasta");
        var token = await _host.TokenAsync(PersonPage);

        var resp = await _host.PostAsync("/profile/cause/remember", token,
            ("personId", ProfileStore.DefaultId), ("word", "rahm"));

        Assert.Equal(PersonPage, resp.Headers.Location?.OriginalString);
        Assert.Null(People.Find(ProfileStore.DefaultId)?.Settings.NotTolerated);
    }
}
