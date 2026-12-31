using System.Net;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DAOlicious.Web.Tests;

/// <summary>"New finds" on the recipe list: which finds show, and that a tap imports them (ADR 0094).</summary>
public sealed class NewFindsTests
{
    private static readonly IntoleranceSettings Histamine = new(HistamineActive: true, LactoseActive: false, AssumeFresh: true);
    private static readonly IntoleranceSettings Nothing = new(HistamineActive: false, LactoseActive: false, AssumeFresh: true);

    [Fact]
    public void WhatSomebodyCannotEat_IsLeftOut()
    {
        Discovery[] finds = [Find("tomato", flags: [Tomato("Defining")]), Find("rice")];

        Assert.Equal(["rice"], Shown(finds, Person("Kim", Histamine), Person("Luca", Nothing)));
        Assert.Equal(["tomato", "rice"], Shown(finds, Person("Luca", Nothing)));
    }

    [Fact]
    public void WhatFitsAsItIs_ComesBeforeWhatNeedsAChange_ThenTheNewest()
    {
        Discovery[] finds =
        [
            Find("changed", day: 24, flags: [Tomato("Garnish")]),
            Find("older", day: 20),
            Find("newer", day: 23),
        ];

        Assert.Equal(["newer", "older", "changed"], Shown(finds, Person("Kim", Histamine)));
    }

    [Fact]
    public void WhatTheyProbablyLike_ComesFirst_ButNeverBeforeWhatFitsBetter()
    {
        var kim = Person("Kim", Histamine);
        string[] liked = ["linse-1", "linse-2", "linse-3"];
        var taste = LearnedTaste.Learn(
            [kim],
            [.. liked.Select(id => new TasteDish(id, ["linse"], ["linse"], [])), new TasteDish("other", ["reis"], ["reis"], [])],
            liked.ToDictionary(id => id, id => new RecipeExtras(id, Ratings: [new RatingEntry(kim.Id, 5, new DateOnly(2026, 12, 1))])),
            [],
            []);
        Discovery[] finds =
        [
            Find("newest", day: 24),
            Find("lentils", day: 20, line: "linse"),
            Find("lentils-changed", day: 24, line: "linse", flags: [Tomato("Garnish")]),
        ];

        Assert.Equal(["lentils", "newest", "lentils-changed"], NewFinds.Fitting(finds, Party(kim), taste).Select(f => f.Find.Id));
    }

    [Fact]
    public void AnUncheckedFind_IsLeftOut()
    {
        var unknown = new FlaggedIngredientDto(
            "Zauberwurzel", "Supporting", "WellTolerated", [], FreshnessDependent: false, "None", null, CanonicalName: "zauberwurzel", Gap: "unknown");

        Assert.Empty(Shown([Find("a", flags: [unknown])], Person("Kim", Histamine)));
    }

    [Fact]
    public void ADislike_AndAnOwnIntolerance_CountToo()
    {
        Discovery[] finds = [Find("a", line: "koriander")];

        Assert.Empty(Shown(finds, Person("Kim", Nothing) with { Dislikes = ["Koriander"] }));
        Assert.Empty(Shown(finds, Person("Kim", Nothing with { NotTolerated = ["koriander"] })));
        Assert.Equal(["a"], Shown(finds, Person("Kim", Nothing)));
    }

    [Fact]
    public void ARecipeTheHouseholdHas_IsLeftOut_AndTheListStaysShort()
    {
        using var dir = new TestDataDir("dao-finds-");
        var recipes = new FakeRecipeQuery();
        recipes.Setup("r0", TestData.MakeDetail("r0", Verdict.Green));
        var finds = new NewFinds(
            new Stored([.. Enumerable.Range(0, 6).Select(i => Find($"r{i}"))]), recipes, Portals(new HouseholdIndex(dir, TimeProvider.System)), NullLogger<NewFinds>.Instance);

        Assert.Equal(["r1", "r2", "r3"], finds.For(Party(Person("Kim", Histamine))).Select(f => f.Find.Id));
    }

    [Fact]
    public async Task TheRecipeList_ShowsAFind_AndATapImportsItsStoredAddress()
    {
        using var dir = new TestDataDir("dao-finds-");
        await using var factory = new Factory(dir, [Find("web-1")]);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var page = await client.GetStringAsync(new Uri("/recipes", UriKind.Relative));
        using var answer = await client.PostFormAsync("/recipes", NewFindEndpoints.ImportPath, [new("id", "web-1")]);

        Assert.Contains("data-testid=\"new-finds\"", page, StringComparison.Ordinal);
        Assert.Contains("Gericht web-1", page, StringComparison.Ordinal);
        var job = Assert.Single(
            factory.Services.GetRequiredService<IImportJobScheduler>().Recent(10), j => j.Kind == ImportJobKind.Recipe);
        Assert.Equal("https://example.org/web-1", job.Url);
        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.Equal($"/import/status/{job.Id}", answer.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task AFindThatIsGone_ImportsNothing()
    {
        using var dir = new TestDataDir("dao-finds-");
        await using var factory = new Factory(dir, [Find("web-1")]);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var answer = await client.PostFormAsync("/recipes", NewFindEndpoints.ImportPath, [new("id", "https://example.org/other")]);

        Assert.Equal("/recipes", answer.Headers.Location?.OriginalString);
        Assert.DoesNotContain(
            factory.Services.GetRequiredService<IImportJobScheduler>().Recent(10), j => j.Kind == ImportJobKind.Recipe);
    }

    [Fact]
    public void APortalForPrivateUse_IsGoneAsSoonAsThereIsASecondHousehold()
    {
        using var dir = new TestDataDir("dao-finds-");
        var index = new HouseholdIndex(dir, TimeProvider.System);
        var portals = Portals(index);
        var finds = new NewFinds(
            new Stored([Find("fooby"), Find("migusto") with { Portal = "Migusto" }]),
            new FakeRecipeQuery(), portals, NullLogger<NewFinds>.Instance);
        var party = Party(Person("Kim", Histamine));
        Assert.Equal(["Migusto"], portals.Readable);
        Assert.Equal(["fooby", "migusto"], finds.For(party).Select(f => f.Find.Id));

        _ = index.Create("Zweiter");

        Assert.Empty(portals.Readable);
        Assert.Equal(["fooby"], finds.For(party).Select(f => f.Find.Id));
        Assert.Null(finds.Find("migusto"));
        Assert.Empty(new RecipeImportOptions().HouseholdOnlyPortals);
    }

    [Fact]
    public void APortalForPrivateUse_StaysHidden_WhenNobodyNamesIt()
    {
        using var dir = new TestDataDir("dao-finds-");
        var index = new HouseholdIndex(dir, TimeProvider.System);
        var portals = Portals(index, []);
        Assert.False(portals.MayShow("Migusto"));

        _ = index.Create("Zweiter");

        Assert.False(portals.MayShow("Migusto"));
        Assert.True(portals.MayShow("Fooby"));
    }

    [Theory]
    [InlineData("{ damaged", false)]
    [InlineData("[{\"id\":\"../x\"}]", false)]
    [InlineData("[]", true)]
    public void AnUnreadableListOfHouseholds_CountsAsMoreThanOne(string content, bool readable)
    {
        using var dir = new TestDataDir("dao-finds-");
        _ = Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, HouseholdIndex.FileName), content);

        Assert.Equal(readable, Portals(new HouseholdIndex(dir, TimeProvider.System)).MayShow("Migusto"));
    }

    [Fact]
    public async Task TheApp_HandsTheNamedPortalsToTheSearch()
    {
        using var dir = new TestDataDir("dao-finds-");
        await using var factory = new Factory(dir, []);

        Assert.Equal(["Migusto"], factory.Services.GetRequiredService<HouseholdOnlyPortals>().Readable);
    }

    [Fact]
    public async Task ASearch_ShowsNoFinds()
    {
        using var dir = new TestDataDir("dao-finds-");
        await using var factory = new Factory(dir, [Find("web-1")]);
        using var client = factory.CreateClient();

        var page = await client.GetStringAsync(new Uri("/recipes?q=suppe", UriKind.Relative));

        Assert.DoesNotContain("data-testid=\"new-finds\"", page, StringComparison.Ordinal);
    }

    private static HouseholdOnlyPortals Portals(HouseholdIndex index, string[]? named = null) => new(
        Options.Create(new RecipeImportOptions { HouseholdOnlyPortals = named ?? ["Migusto"] }),
        new HouseholdRegistry(
            new HouseholdStores(HouseholdRegistry.HomeId, new HouseholdFolder(index.DataRoot), TimeProvider.System), index));

    private static IEnumerable<string> Shown(Discovery[] finds, params PersonProfile[] people) =>
        NewFinds.Fitting(finds, Party(people)).Select(f => f.Find.Id);

    private static ActiveAudience Party(params PersonProfile[] people) => new("x", TextRef.Raw("x"), people, null, false);

    private static PersonProfile Person(string name, IntoleranceSettings settings) => new($"p-{name}", name, settings);

    private static FlaggedIngredientDto Tomato(string role) =>
        new("Tomate", role, "Avoid", [], FreshnessDependent: false, "None", null, CanonicalName: "tomate");

    private static Discovery Find(string id, int day = 24, string line = "reis", IReadOnlyList<FlaggedIngredientDto>? flags = null) => new(
        id, $"https://example.org/{id}", "Fooby", $"Gericht {id}", 30,
        [new RecipeIngredientDto("", line, null, null, "Defining")], flags ?? [], new DateOnly(2026, 12, day));

    private sealed class Stored(IReadOnlyList<Discovery> finds) : IDiscoveries
    {
        public IReadOnlyList<Discovery> All() => finds;
    }

    private sealed class Factory(string dir, IReadOnlyList<Discovery> finds) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:Ingest:HouseholdOnlyPortals:0", "Migusto")
                .UseSetting("Daolicious:ProfilesPath", Path.Combine(dir, "profiles.json"))
                .ConfigureTestServices(services =>
                {
                    _ = services.AddTransient<IRecipeQuery>(_ => new FakeRecipeQuery());
                    _ = services.AddTransient<IRecipeImporter>(_ => new FakeRecipeImporter());
                    _ = services.AddTransient<IDiscoveries>(_ => new Stored(finds));
                });
    }
}
