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
        {"title": "", "headings": [], "flags_version": {{RecipeDbSchema.FlagsVersion.ToString(CultureInfo.InvariantCulture)}},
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
        var lasagne = Flag("Lasagne", "lasagne", "Defining") with { Lactose = "None", Gap = "histamine" };

        Assert.Null(HostCheck.ForRatedName(List([Line("Lasagne", "lasagne")], [lasagne]), Table(Robin)));
        Assert.Null(HostCheck.ForRatedName(List([Line("Schnitzel", "schnitzel")], []), Table(Robin)));
        Assert.Equal(Verdict.Green, HostCheck.ForRatedName(List([Line("Hirse", "hirse")], []), Table(Robin))?.Verdict);
    }

    [Fact]
    public void Check_AListNamesWhatNobodyChecked_AndWhatMustBeFresh()
    {
        var histamine = Robin with { Settings = new IntoleranceSettings(true, false, true) };
        var fish = Flag("Lachs", "lachs", "Supporting") with { Lactose = "None", HistamineClass = "Uncertain", FreshnessDependent = true };
        var unknown = Flag("Quarxyz", "quarxyz", "Supporting") with { Lactose = "None", Gap = "unknown" };

        var answer = HostCheck.ForList(
            List([Line("Lachs", "lachs"), Line("Quarxyz", "quarxyz")], [fish, unknown]), Table(histamine));

        Assert.Equal(["Quarxyz"], answer.Open);
        Assert.Equal(["Lachs"], answer.Fresh);
        Assert.NotEqual(Verdict.Green, answer.Verdict);
    }

    [Theory]
    [InlineData("erdnuss", null, false, true)]
    [InlineData("erdnuss-curry", null, false, true)]
    [InlineData("lasagne", "histamine", true, false)]
    [InlineData("F\u00fcr die Erdnusssauce", null, true, false)]
    [InlineData("sauce", "unknown", false, false)]
    public void Check_AHeadingIsShown_WhenAListKnowsAProblemInIt(string name, string? gap, bool open, bool change)
    {
        var peanut = Robin with { Settings = new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Peanut) };
        var flag = Flag(name, name, "Defining") with { Lactose = "None", Gap = gap, Contains = gap == "unknown" ? [] : ["Peanut"] };

        var answer = HostCheck.ForList(new RatedList(
            Detail(name, [Line("200 g Mehl", "mehl")], [], null, ""), [Detail("", [Line(name, name)], [flag], null, "")]), Table(peanut));

        Assert.Equal(open || change ? Verdict.Yellow : Verdict.Green, answer.Verdict);
        Assert.Equal(open ? 1 : 0, answer.Open.Count);
        Assert.Equal(change ? 1 : 0, answer.Changes.Count);
        Assert.Equal(open || change, answer.Title is null);
    }

    [Theory]
    [InlineData("F\u00fcr den Fisch", null)]
    [InlineData("Fischlasagne", "histamine")]
    [InlineData("Lachs", null)]
    public void Check_AHeadingKeepsWhatMustBeFresh(string name, string? gap)
    {
        var histamine = Robin with { Settings = new IntoleranceSettings(true, false, true) };
        var fish = Flag(name, name, "Supporting") with { Lactose = "None", HistamineClass = "Uncertain", FreshnessDependent = true, Gap = gap };

        var answer = HostCheck.ForList(new RatedList(
            Detail(name, [Line("4 Filets", "filets")], [], null, ""), [Detail("", [Line(name, name)], [fish], null, "")]), Table(histamine));

        Assert.Equal([name], answer.Fresh);
        Assert.Empty(answer.Changes);
        Assert.Null(answer.Title);
    }

    [Fact]
    public void Check_ComparesOwnWordsWithHeadingsAndTitles()
    {
        var robin = Robin with { Dislikes = ["Pilz"] };
        var list = new RatedList(Detail("", [Line("200 g Reis", "reis")], [], null, ""), [Detail("", [Line("Pilzsauce", "pilzsauce")], [], null, "")]);
        Add("Pilzrisotto", [Line("Reis", "reis")]);

        Assert.Equal("Pilzsauce", Assert.Single(HostCheck.ForList(list, Table(robin)).Changes).From);
        Assert.Equal(["Pilzrisotto"], Assert.Single(Check("risotto", person: robin)).Open);
    }

    [Theory]
    [InlineData("rice", "Reis")]
    [InlineData("rice", "Basmatireis")]
    [InlineData("arroz", "Basmatireis")]
    [InlineData("courgettes", "Zucchini")]
    public void Check_FindsOwnWordsOfAnotherLanguage_InUnflaggedFoods(string word, string food)
    {
        ArgumentNullException.ThrowIfNull(food);
        _recipes.Translated["Reis"] = ["rice", "arroz"];
        _recipes.Translated["zucchini"] = ["courgette", "calabacín"];
        var robin = Robin with { Settings = Robin.Settings with { NotTolerated = [word] } };
        Add("Pfanne", [Line(food, food)]);

        Assert.Empty(Table(robin).Unplaced);
        Assert.Equal(Verdict.Red, Assert.Single(Check(food, Food(food), robin)).Verdict);
        Assert.Equal(Verdict.Yellow, Assert.Single(Check("pfanne", person: robin)).Verdict);
        Assert.Equal(Verdict.Yellow, HostCheck.ForList(List([Line(food, food), Line("Salz", "salz")], []), Table(robin)).Verdict);
    }

    [Fact]
    public void Check_FindsAWordTheRecipesOnlyTranslateAsPartOfAName()
    {
        _recipes.Translated["reis"] = ["basmati rice"];

        var table = Table(Robin with { Dislikes = ["rice"] });

        Assert.Equal(Verdict.Yellow, HostCheck.ForList(List([Line("200 g Jasminreis", "jasminreis"), Line("Salz", "salz")], []), table).Verdict);
        Assert.Equal(["rice"], table.Unplaced);
    }

    [Theory]
    [InlineData("rice", true)]
    [InlineData("corn", true)]
    [InlineData("courgette", false)]
    [InlineData("Zucchini", false)]
    [InlineData("Kokos", false)]
    public void Check_NamesTheOwnWordsItCannotCompare(string word, bool unplaced)
    {
        _recipes.Translated["basmatireis"] = ["basmati rice"];
        _recipes.Translated["zucchini"] = ["courgette"];
        _recipes.Translated["cornflakes"] = ["corn flakes"];
        _recipes.Translated["kokosmilch"] = ["coconut milk"];

        Assert.Equal(unplaced ? [word] : [], Table(Robin with { Dislikes = [word] }).Unplaced);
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
        Assert.Contains("2 dl Rahm\n100 g Reis</textarea>", html, StringComparison.Ordinal);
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
        var kept = Directory.GetDirectories(home.Drafts.Root).Length;
        Assert.Equal(2, kept); // refused texts stay to be shortened, and count
        for (var i = kept; i < HostGuideStore.MaxChecks; i++)
        {
            Assert.True(home.HostGuides.TakeCheck(link.Id));
        }

        Assert.Contains("problem=limit", await PostAsync(client, url, "Reis, Rahm"), StringComparison.Ordinal);
        Assert.Equal("/host/nope", await PostAsync(client, url, "Reis, Rahm", "/host/nope"));
        Assert.Equal(kept, Directory.GetDirectories(home.Drafts.Root).Length);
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

        Assert.DoesNotContain("host__note", before, StringComparison.Ordinal);
        Assert.Matches("host__note[^§]*Auch keine Spuren: Erdn", after);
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
            if (!html.Contains("Wird geprüft", StringComparison.Ordinal))
            {
                return html;
            }

            await Task.Delay(50);
        }

        throw new TimeoutException("The list was not rated.");
    }

    private IReadOnlyList<HostAnswer> Check(string name, IngredientInfo? food = null, PersonProfile? person = null) =>
        HostCheck.ForName(name, new OneFood(food), _recipes, _extras, Table(person ?? Robin));

    private HostTable Table(PersonProfile person) => new([person], _recipes.Translated, Texts.For(UiLanguage.German));

    private static RatedList List(IReadOnlyList<RecipeIngredientDto> lines, IReadOnlyList<FlaggedIngredientDto> flags) =>
        new(Detail("", lines, flags, null, ""), []);

    private static IngredientInfo Food(string name, FlaggedIngredientDto? flag = null) => new(name.ToUpperInvariant(), name, flag, 1);

    private sealed class OneFood(IngredientInfo? food) : IIngredientCatalog
    {
        public IReadOnlyList<IngredientInfo> Ingredients(IReadOnlySet<string>? excludeIds = null) => food is null ? [] : [food];

        public IngredientInfo? FindIngredient(string? query, ContentLanguage? language = null, IReadOnlySet<string>? excludeIds = null) =>
            IngredientCatalog.Find(Ingredients(), query, language);
    }
}
