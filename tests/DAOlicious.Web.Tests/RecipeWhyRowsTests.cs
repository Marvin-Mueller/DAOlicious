using System.Net;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Tests;

/// <summary>"Warum?" names each ingredient once: in the changes when adapted, else at the person.</summary>
public sealed partial class RecipeWhyRowsTests : IDisposable
{
    private readonly TestDataDir _dir = new("dao-why-rows-");
    private readonly ProfileStore _people;

    public RecipeWhyRowsTests()
    {
        _people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    [Fact]
    public async Task Adapted_TheChangesNameTheIngredients_AndOnePersonNeedsNoRow()
    {
        var html = await PageAsync(Gratin());
        var shown = ShownPage.Of(html);

        // The chip beside the title already says "Mit Anpassung".
        Assert.DoesNotContain("class=\"fact-label__who", Part(shown, "why-people"), StringComparison.Ordinal);
        var changes = Part(shown, "why-changes");
        Assert.Matches("Laktosefreie Sahne statt <button[^>]*popovertarget=\"why-[^>]+>Sahne</button>", changes);
        Assert.Matches("data-testid=\"left-out\"><button[^>]+>Tomaten</button>", changes);
        // One person needs the changes: no need to say whom each one is for.
        Assert.DoesNotContain("avatar", changes, StringComparison.Ordinal);

        // The text as written lists no changes, so there the person's row names the ingredients.
        var other = Part(ShownPage.AlternativeOf(html), "why-people");
        Assert.Matches("why-\\d\"[^>]*>Tomate<", other);
        Assert.Matches("why-\\d\"[^>]*>Sahne<", other);
    }

    [Fact]
    public async Task AsWritten_ThePersonsIngredientsOpenTheirReasons()
    {
        var people = Part(ShownPage.Of(await PageAsync(Gratin(), "?version=original")), "why-people");

        Assert.Matches("<button[^>]*popovertarget=\"why-1\"", people);
        Assert.Matches("<button[^>]*popovertarget=\"why-2\"", people);
        Assert.DoesNotContain("Mit Anpassung", people, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AReasonNoLineCarries_StaysWithThePerson()
    {
        var recipe = Gratin();
        recipe = recipe with { Flags = [.. recipe.Flags, Flag("Topfen", "topfen")] };

        Assert.Matches("popovertarget=\"why-3\"[^>]*>Topfen<", Part(ShownPage.Of(await PageAsync(recipe)), "why-people"));
    }

    [Fact]
    public async Task AFoodOnlyTheStepsName_StandsAboveTheLines_UntilTheAdaptedViewLeavesItOut()
    {
        var recipe = Gratin();
        recipe = recipe with
        {
            // Without the tomato's: too much left out would be another dish, which has no adapted view.
            Flags = [recipe.Flags[1], Flag("Sojasauce", "sojasauce") with { NamedIn = "step" }, Flag("Hartkäse", "hartkäse") with { NamedIn = "title", Role = "Garnish" }],
            Instructions = ["Alles schichten.", "Mit Sojasauce würzen."],
        };

        var html = await PageAsync(recipe);
        var adapted = ShownPage.Of(html);
        Assert.Matches("data-testid=\"unmarked\">\\s*Darauf achten:\\s*<button[^>]+>Hartkäse</button>\\s*</p>", adapted);
        Assert.Matches("data-testid=\"left-out\"><button[^>]+>Sojasauce</button>", Part(adapted, "why-changes"));
        Assert.Contains("nur in den Schritten", adapted, StringComparison.Ordinal);
        Assert.Contains("nur im Titel", adapted, StringComparison.Ordinal);

        var written = ShownPage.Of(await PageAsync(recipe, "?version=original"));
        Assert.Matches("data-testid=\"unmarked\">\\s*Darauf achten:[\\s\\S]*?>Sojasauce</button>,\\s*<button[^>]+>Hartkäse</button>", written);
    }

    [Fact]
    public async Task SeveralPeopleToAdaptFor_EachChangeSaysForWhom()
    {
        _ = _people.Save(null, "Robin", IntoleranceSettings.Default with { HistamineActive = false });

        var html = ShownPage.Of(await PageAsync(Gratin(), cookie: AudienceResolver.AllKey));
        var changes = Part(html, "why-changes");
        Assert.Equal(2, VerdictOnlyPattern().Count(Part(html, "why-people")));
        // Initials alone would say nothing on paper.
        Assert.All(RowPattern().Matches(Part(html, "print-changes")), row => Assert.DoesNotContain("avatar", row.Value, StringComparison.Ordinal));

        var rows = RowPattern().Matches(changes).Select(m => m.Value).ToList();
        Assert.Contains("Robin", Assert.Single(rows, r => r.Contains(">Sahne<", StringComparison.Ordinal)), StringComparison.Ordinal);
        var tomatoes = Assert.Single(rows, r => r.Contains(">Tomaten<", StringComparison.Ordinal));
        Assert.Contains("avatar", tomatoes, StringComparison.Ordinal);
        Assert.DoesNotContain("Robin", tomatoes, StringComparison.Ordinal);
    }

    private static string Part(string html, string name) =>
        Regex.Match(html, $"data-version-part=\"{name}\"[\\s\\S]*?(?=data-version-part=|</template>|<p class=\"verdict-panel__about)").Value;

    private async Task<string> PageAsync(RecipeDetail recipe, string address = "", string? cookie = null)
    {
        var query = new FakeRecipeQuery();
        query.Setup(recipe.Id, recipe);
        await using var factory = new ProfileTestFactory(query, _people);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/recipe/" + recipe.Id + address);
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", $"{AudienceResolver.CookieName}={cookie}");
        }

        using var response = await client.SendAsync(request);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    private static FlaggedIngredientDto Flag(string name, string canonical, string histamine = "Avoid", string lactose = "None", SubstitutionDto? swap = null) =>
        new(name, "Supporting", histamine, [], false, lactose, swap, CanonicalName: canonical);

    private static RecipeDetail Gratin() => TestData.MakeDetail("gratin", Verdict.Yellow) with
    {
        Ingredients =
        [
            new("2 Tomaten", "tomate", 2, null, "Supporting"),
            new("800 g Kartoffeln", "kartoffel", 800, "g", "Defining"),
            new("200 ml Sahne", "sahne", 200, "ml", "Supporting"),
        ],
        Flags = [Flag("Tomate", "tomate"), Flag("Sahne", "sahne", "WellTolerated", "High", new SubstitutionDto("Laktosefreie Sahne", "Any", "Equivalent", ""))],
    };

    [GeneratedRegex("--verdict\">\\s*Mit Anpassung")]
    private static partial Regex VerdictOnlyPattern();

    [GeneratedRegex("<dd[\\s\\S]*?</dd>")]
    private static partial Regex RowPattern();
}
