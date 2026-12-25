using System.Globalization;
using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.EatingOut;
using DAOlicious.Web.Household;
using DAOlicious.Web.Localization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>"Does this suit?" on the host's page: names, lists and their limits.</summary>
public sealed partial class HostGuideTests
{
    private static readonly PersonProfile Robin = new("p1", "Robin", new IntoleranceSettings(false, true, true));

    private static readonly string CreamList = $$"""
        {"title": "", "flags_version": {{RecipeDbSchema.FlagsVersion.ToString(CultureInfo.InvariantCulture)}},
         "ingredients": [{"raw": "2 dl Rahm", "canonical_name": "sahne", "amount": 2, "unit": "dl", "role": "supporting"}],
         "flags": [{"display_name": "Sahne", "canonical_name": "sahne", "role": "supporting", "histamine_class": "WellTolerated", "lactose": "High"}]}
        """;

    [Theory]
    [InlineData("Rahm", true)]
    [InlineData("Spaghetti Carbonara", true)]
    [InlineData("Reis, Rahm", false)]
    [InlineData("2 Eier", false)]
    [InlineData("Reis\nRahm", false)]
    public void Check_TellsANameFromAList(string text, bool isName) => Assert.Equal(isName, HostCheck.IsName(text));

    [Fact]
    public void Check_AFoodIsANo_OnlyWithoutAWayAroundIt()
    {
        var swap = new SubstitutionDto("Laktosefreier Rahm", "Any", "Equivalent", "");

        Assert.Equal(Verdict.Yellow, Assert.Single(Check("Sahne", Food("Sahne", Flag("Sahne", "sahne", "Supporting", swap)))).Verdict);
        Assert.Equal(Verdict.Red, Assert.Single(Check("Sahne", Food("Sahne", Flag("Sahne", "sahne", "Supporting")))).Verdict);
        Assert.Equal(Verdict.Green, Assert.Single(Check("Reis", Food("Reis"))).Verdict);
    }

    [Fact]
    public void Check_FindsOwnWordsInAFood()
    {
        var answer = Assert.Single(Check("Sauerkirschen", Food("Sauerkirschen"), Robin with { Dislikes = ["Kirsche"] }));

        Assert.Equal(Verdict.Red, answer.Verdict);
        Assert.Null(Assert.Single(answer.Changes).To);
    }

    [Fact]
    public void Check_AnUnknownNameIsNeverFine()
    {
        Add("Spaghetti Carbonara", [Line("Rahm", "sahne")], [Flag("Sahne", "sahne", "Defining")]);

        Assert.Empty(Check("Moussaka"));
        Assert.Empty(Check("Safran", Food("Safran", Flag("Safran", "safran", "Supporting") with { Lactose = "None", Gap = "unknown" })));
        Assert.Equal(Verdict.Red, Assert.Single(Check("carbonara")).Verdict);
    }

    [Fact]
    public void Check_ARatedWordCountsOnlyWhenAListKnowsIt()
    {
        var t = Texts.For(UiLanguage.German);
        var lasagne = Flag("Lasagne", "lasagne", "Defining") with { Lactose = "None", Gap = "histamine" };

        Assert.Null(HostCheck.ForRatedName(Detail("", [Line("Lasagne", "lasagne")], [lasagne], null, ""), [Robin], t));
        Assert.Equal(Verdict.Green, HostCheck.ForRatedName(Detail("", [Line("Hirse", "hirse")], [], null, ""), [Robin], t)?.Verdict);
    }

    [Fact]
    public void Check_AListNamesWhatNobodyChecked_AndWhatMustBeFresh()
    {
        var histamine = Robin with { Settings = new IntoleranceSettings(true, false, true) };
        var fish = Flag("Lachs", "lachs", "Supporting") with { Lactose = "None", HistamineClass = "Uncertain", FreshnessDependent = true };
        var unknown = Flag("Quarxyz", "quarxyz", "Supporting") with { Lactose = "None", Gap = "unknown" };

        var answer = HostCheck.ForList(
            Detail("", [Line("Lachs", "lachs"), Line("Quarxyz", "quarxyz")], [fish, unknown], null, ""), [histamine], Texts.For(UiLanguage.German));

        Assert.Equal(["Quarxyz"], answer.Open);
        Assert.Equal(["Lachs"], answer.Fresh);
        Assert.NotEqual(Verdict.Green, answer.Verdict);
    }

    [Fact]
    public async Task Check_RatesAListWithoutSignIn_AndForgetsIt()
    {
        await using var factory = new HostFactory(_dir, _recipes, importer: new FakeRecipeImporter { RatedList = CreamList });
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var (home, url) = Open(factory);

        var answer = await PostAsync(client, url, "2 dl Rahm\n100 g Reis");
        var html = await AnswerAsync(client, answer);

        Assert.Contains("verdict-panel", html, StringComparison.Ordinal);
        Assert.Contains("Rahm", html, StringComparison.Ordinal);
        Assert.Equal(1, Assert.Single(home.HostGuides.Open(DateOnly.MinValue)).Checks);

        var folder = Assert.Single(Directory.GetDirectories(home.Drafts.Root));
        Directory.SetLastWriteTimeUtc(folder, DateTime.UtcNow.AddDays(-1));
        home.Drafts.SweepHostLists();
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public async Task Check_SaysWhenRatingFailed()
    {
        await using var factory = new HostFactory(_dir, _recipes, importer: new FakeRecipeImporter());
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var (_, url) = Open(factory);

        var html = await AnswerAsync(client, await PostAsync(client, url, "2 dl Rahm\n100 g Reis"));

        Assert.Contains("nicht geklappt", html, StringComparison.Ordinal);
        Assert.DoesNotContain("verdict-panel", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Check_StopsAtTheLimits_AndForUnknownLinks()
    {
        await using var factory = new HostFactory(_dir, _recipes, importer: new FakeRecipeImporter { RatedList = CreamList });
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var (home, url) = Open(factory);
        var link = Assert.Single(home.HostGuides.Open(DateOnly.MinValue));

        Assert.Contains("problem=long", await PostAsync(client, url, new string('x', HostCheck.MaxText + 1)), StringComparison.Ordinal);
        Assert.Contains("problem=long", await PostAsync(client, url, string.Concat(Enumerable.Repeat("1 Ei\n", 61))), StringComparison.Ordinal);
        for (var i = 0; i < HostGuideStore.MaxChecks; i++)
        {
            Assert.True(home.HostGuides.TakeCheck(link.Id));
        }

        Assert.Contains("problem=limit", await PostAsync(client, url, "Reis, Rahm"), StringComparison.Ordinal);
        Assert.Equal("/host/nope", await PostAsync(client, url, "Reis, Rahm", "/host/nope"));
        Assert.False(Directory.Exists(home.Drafts.Root) && Directory.GetDirectories(home.Drafts.Root).Length > 0);
    }

    [Fact]
    public async Task Check_NamesTracesWithEveryAnswer()
    {
        Add("Erdnusscurry", [Line("Reis", "reis")]);
        await using var factory = new HostFactory(_dir, _recipes);
        using var client = factory.CreateClient();
        var (_, url) = Open(factory, new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Peanut) { TracesToo = FoodTraits.Peanut });

        var before = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri(url, UriKind.Relative)));
        var after = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri($"{url}?q=curry", UriKind.Relative)));

        Assert.DoesNotContain("host__traces", before, StringComparison.Ordinal);
        Assert.Matches("host__traces[^§]*Auch keine Spuren: Erdn", after);
    }

    private static (HouseholdStores Home, string Url) Open(HostFactory factory, IntoleranceSettings? settings = null)
    {
        var home = factory.Services.GetRequiredService<HouseholdRegistry>().Home;
        var person = home.People.Save(null, "Robin", settings ?? Robin.Settings);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return (home, HostGuideEndpoints.PageUrl(home.HostGuides.Create(today.AddDays(3), [person.Id], today)!));
    }

    /// <summary>Sends the form as the page does and returns where it leads.</summary>
    private static async Task<string> PostAsync(HttpClient client, string url, string text, string? to = null)
    {
        using var response = await client.PostFormAsync(url, $"{to ?? url}/check", [new("text", text)]);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.OriginalString;
    }

    /// <summary>The page once the queue has rated the list.</summary>
    private static async Task<string> AnswerAsync(HttpClient client, string url)
    {
        for (var i = 0; i < 100; i++)
        {
            var html = WebUtility.HtmlDecode(await client.GetStringAsync(new Uri(url, UriKind.Relative)));
            if (!html.Contains("Wir prüfen", StringComparison.Ordinal))
            {
                return html;
            }

            await Task.Delay(50);
        }

        throw new TimeoutException("The list was not rated.");
    }

    private IReadOnlyList<HostAnswer> Check(string name, IngredientInfo? food = null, PersonProfile? person = null) =>
        HostCheck.ForName(name, new OneFood(food), _recipes, _extras, [person ?? Robin], Texts.For(UiLanguage.German));

    private static IngredientInfo Food(string name, FlaggedIngredientDto? flag = null) => new(name.ToUpperInvariant(), name, flag, 1);

    private sealed class OneFood(IngredientInfo? food) : IIngredientCatalog
    {
        public IReadOnlyList<IngredientInfo> Ingredients(IReadOnlySet<string>? excludeIds = null) => food is null ? [] : [food];

        public IngredientInfo? FindIngredient(string? query, ContentLanguage? language = null, IReadOnlySet<string>? excludeIds = null) =>
            IngredientCatalog.Find(Ingredients(), query, language);
    }
}
