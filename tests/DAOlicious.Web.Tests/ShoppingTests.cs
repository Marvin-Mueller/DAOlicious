using System.Net;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>Unit tests for the JSON-file shopping list.</summary>
public sealed class ShoppingListStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-shop-" + Guid.NewGuid().ToString("N"));
    private readonly ShoppingListStore _store;

    public ShoppingListStoreTests()
    {
        _store = new ShoppingListStore(Path.Combine(_dir, "shopping-list.json"));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static ShoppingEntry Entry(string id, string name, string recipe) =>
        new(id, name, 1, "Stück", null, [], false, recipe, recipe, false);

    [Fact]
    public void Missing_File_IsEmptyList() => Assert.Empty(_store.GetAll());

    [Fact]
    public void SetRecipe_Twice_ReplacesInsteadOfDoubling()
    {
        _store.SetRecipe("a", [Entry("1", "Apfel", "a")]);
        _store.SetRecipe("a", [Entry("2", "Birne", "a")]);

        var entry = Assert.Single(new ShoppingListStore(_store.FilePath).GetAll());
        Assert.Equal("Birne", entry.Name);
    }

    [Fact]
    public void Department_SurvivesReload_OldEntriesReadAsNull()
    {
        _store.SetRecipe("a", [Entry("1", "Apfel", "a") with { Department = "produce" }, Entry("2", "Birne", "a")]);

        var entries = new ShoppingListStore(_store.FilePath).GetAll();

        Assert.Equal(["produce", null], entries.Select(e => e.Department));
    }

    [Fact]
    public void SetRecipe_ForAWeek_LeavesOtherWeeks_ButReplacesSingleEntries()
    {
        _store.SetRecipe("a", [Entry("1", "Apfel", "a")]);
        _store.SetRecipe("a", [Entry("2", "Apfel", "a")], "week:2026-12-07");
        _store.SetRecipe("a", [Entry("3", "Apfel", "a")], "week:2026-12-14");
        _store.SetRecipe("a", [Entry("4", "Apfel", "a")], "week:2026-12-14");

        Assert.Equal(["2", "4"], _store.GetAll().Select(e => e.Id));
    }

    [Fact]
    public void Toggle_TicksAllEntriesWithSameName_AndBack()
    {
        _store.SetRecipe("a", [Entry("1", "Apfel", "a")]);
        _store.SetRecipe("b", [Entry("2", "apfel", "b")]);

        _store.Toggle(ShoppingList.KeyOf("Apfel"));
        Assert.All(_store.GetAll(), e => Assert.True(e.Done));

        _store.Toggle(ShoppingList.KeyOf("Apfel"));
        Assert.All(_store.GetAll(), e => Assert.False(e.Done));
    }

    [Fact]
    public void SetRecipe_Again_KeepsTickedOffLines()
    {
        _store.SetRecipe("a", [Entry("1", "Apfel", "a"), Entry("2", "Birne", "a")]);
        _store.Toggle(ShoppingList.KeyOf("Apfel"));

        _store.SetRecipe("a", [Entry("3", "Apfel", "a"), Entry("4", "Birne", "a")]);

        Assert.Equal([true, false], _store.GetAll().Select(e => e.Done));
    }

    [Fact]
    public void AddOwn_TrimsAndRejectsEmpty()
    {
        Assert.False(_store.AddOwn("   "));
        Assert.True(_store.AddOwn("  Brot  "));

        var entry = Assert.Single(_store.GetAll());
        Assert.Equal("Brot", entry.Name);
        Assert.Null(entry.RecipeId);
    }

    [Fact]
    public void RemoveDone_RemoveRecipe_Clear()
    {
        _store.SetRecipe("a", [Entry("1", "Apfel", "a")]);
        _store.SetRecipe("b", [Entry("2", "Birne", "b"), Entry("3", "Zimt", "b")]);
        _ = _store.AddOwn("Brot");

        _store.Toggle(ShoppingList.KeyOf("Birne"));
        _store.RemoveDone();
        Assert.Equal(["Apfel", "Zimt", "Brot"], _store.GetAll().Select(e => e.Name));

        _store.RemoveRecipe("a");
        Assert.Equal(["Zimt", "Brot"], _store.GetAll().Select(e => e.Name));

        _store.Clear();
        Assert.Empty(_store.GetAll());
    }
}

/// <summary>Integration tests: recipe → list for today's people, page, form protection.</summary>
public sealed partial class ShoppingEndpointsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-shop-int-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();
    private readonly ProfileStore _people;
    private readonly ShoppingListStore _list;
    private readonly ShopFactory _factory;
    private readonly HttpClient _client;
    private readonly PersonProfile _robin;

    public ShoppingEndpointsTests()
    {
        _people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _ = _people.Save(ProfileStore.DefaultId, "Luca", IntoleranceSettings.Default);
        _robin = _people.Save(null, "Robin", new IntoleranceSettings(false, true, true));
        _list = new ShoppingListStore(Path.Combine(_dir, "shopping-list.json"));
        _query.Setup("gratin", new RecipeDetail(
            "gratin", "Kartoffelgratin", "manual", Verdict.Yellow, false,
            [new("200 ml Sahne", "sahne", 200, "ml", "Supporting"), new("800 g Kartoffeln", "kartoffel", 800, "g", "Defining")],
            [new("Sahne", "supporting", "WellTolerated", [], false, "High",
                new SubstitutionDto("Laktosefreie Sahne", "Any", "Equivalent", ""), CanonicalName: "sahne")],
            []));
        _query.Setup("shakshuka", new RecipeDetail(
            "shakshuka", "Shakshuka", "manual", Verdict.Red, true,
            [new("4 Tomaten", "tomate", 4, null, "Defining")],
            [new("Tomate", "defining", "Avoid", [], false, "None", null, CanonicalName: "tomate")],
            []));
        _query.Setup("old-gratin", new RecipeDetail(
            "old-gratin", "Altes Gratin", "manual", Verdict.Yellow, false,
            [new("200 ml Sahne", "sahne", 200, "ml", "Supporting")],
            [new("Sahne (Rahm)", "supporting", "WellTolerated", [], false, "High",
                new SubstitutionDto("Laktosefreie Sahne", "Any", "Equivalent", ""))],
            [],
            HasLegacyFlags: true));
        _factory = new ShopFactory(_query, _people, _list);
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex TokenPattern();

    private async Task<HttpResponseMessage> PostAsync(string page, string action, Dictionary<string, string> fields)
    {
        var html = await _client.GetStringAsync(new Uri(page, UriKind.Relative));
        fields["__RequestVerificationToken"] = TokenPattern().Match(html).Groups[1].Value;
        using var form = new FormUrlEncodedContent(fields);
        return await _client.PostAsync(new Uri(action, UriKind.Relative), form);
    }

    [Fact]
    public async Task AddRecipe_ForRobin_PutsSubstituteOnList()
    {
        _ = await _client.GetAsync(new Uri($"/profile/choose?id={_robin.Id}", UriKind.Relative));

        var resp = await PostAsync("/recipe/gratin", "/shopping/recipes", new() { ["recipeId"] = "gratin" });

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/recipe/gratin?shopping=2", resp.Headers.Location?.OriginalString);
        var cream = Assert.Single(_list.GetAll(), e => e.Replaces == "Sahne");
        Assert.Equal("Laktosefreie Sahne", cream.Name);
        Assert.Equal(["Robin"], cream.ForPeople);

        var page = await _client.GetStringAsync(new Uri("/shopping", UriKind.Relative));
        Assert.Contains("Laktosefreie Sahne", page, StringComparison.Ordinal);
        Assert.Contains("statt Sahne", page, StringComparison.Ordinal);
        Assert.Contains("Robin", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LineWithoutSubstitute_ShowsWarningAndPeople()
    {
        _ = await _client.GetAsync(new Uri($"/profile/choose?id={ProfileStore.DefaultId}", UriKind.Relative));
        _ = await PostAsync("/recipe/shakshuka", "/shopping/recipes", new() { ["recipeId"] = "shakshuka" });

        // Razor encodes dynamic text ("für" → "f&#xFC;r"); compare what the user reads.
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/shopping", UriKind.Relative)));

        Assert.Contains("kein Ersatz bekannt, für Luca", page, StringComparison.Ordinal);
        Assert.DoesNotContain("bekannt@", page, StringComparison.Ordinal);
        Assert.Contains("- Tomaten 4 (kein Ersatz bekannt, für Luca)", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LineTheRecipeLeavesOut_IsNamedUnderTheList_AndBoughtOnATap()
    {
        _query.Setup("nudeln", new RecipeDetail(
            "nudeln", "Nudeln", "manual", Verdict.Yellow, false,
            [new("200 g Nudeln", "nudeln", 200, "g", "Defining"), new("50 ml Sahne", "sahne", 50, "ml", "Supporting")],
            [new("Sahne", "supporting", "WellTolerated", [], false, "High", null, CanonicalName: "sahne")],
            []));
        _ = await _client.GetAsync(new Uri($"/profile/choose?id={_robin.Id}", UriKind.Relative));

        var added = await PostAsync("/recipe/nudeln", "/shopping/recipes", new() { ["recipeId"] = "nudeln" });

        Assert.Equal("/recipe/nudeln?shopping=1", added.Headers.Location?.OriginalString);
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/shopping", UriKind.Relative)));
        Assert.Contains("Weggelassen:", page, StringComparison.Ordinal);
        Assert.Contains("Sahne trotzdem kaufen", page, StringComparison.Ordinal);
        Assert.DoesNotContain("- Sahne", page, StringComparison.Ordinal);

        _ = await PostAsync("/shopping", ShoppingEndpoints.LeftOutPath, new() { ["key"] = "SAHNE" });

        page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/shopping", UriKind.Relative)));
        Assert.DoesNotContain("Weggelassen:", page, StringComparison.Ordinal);
        Assert.Contains("- Sahne 50 ml (kein Ersatz bekannt, für Robin)", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OpenLines_AreGroupedByDepartment_InWalkingOrder()
    {
        _list.SetRecipe("x",
        [
            new("1", "Zucker", 1, null, null, [], false, "x", "X", false, Department: "pantry"),
            new("2", "Äpfel", 1, null, null, [], false, "x", "X", false, Department: "produce"),
            new("3", "Hafersahne", 1, null, null, [], false, "x", "X", false, Department: "chilled"),
        ]);
        _ = _list.AddOwn("Batterien");

        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/shopping", UriKind.Relative)));

        string[] headings = ["Obst & Gemüse", "Vorrat", "Kühlregal", "Weiteres"];
        var positions = headings.Select(h => page.IndexOf($">{h}</h2>", StringComparison.Ordinal)).ToList();
        Assert.All(positions, p => Assert.True(p > 0));
        Assert.Equal(positions.Order(), positions);
        Assert.True(page.IndexOf("Äpfel", StringComparison.Ordinal) < page.IndexOf("Zucker", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OneDepartmentOnly_ShowsNoHeadings()
    {
        _ = _list.AddOwn("Batterien");

        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/shopping", UriKind.Relative)));

        Assert.Contains("Batterien", page, StringComparison.Ordinal);
        Assert.DoesNotContain("shop-group__title", page, StringComparison.Ordinal);
    }

    [Fact]
    public void DepartmentNames_ExistForEveryKey_InEveryLanguage()
    {
        foreach (var language in UiLanguage.All)
        {
            var texts = Texts.For(language);
            var names = ShoppingDepartments.Order.Select(texts.DepartmentName).ToList();
            Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
            Assert.Equal(texts.DepartmentName("other"), texts.DepartmentName("unknown"));
        }
    }

    [Fact]
    public async Task OldRating_IsWarnedOnList()
    {
        _ = await _client.GetAsync(new Uri($"/profile/choose?id={_robin.Id}", UriKind.Relative));
        _ = await PostAsync("/recipe/old-gratin", "/shopping/recipes", new() { ["recipeId"] = "old-gratin" });

        var page = await _client.GetStringAsync(new Uri("/shopping", UriKind.Relative));

        Assert.Contains("Alte Bewertung", page, StringComparison.Ordinal);
        Assert.Contains("Altes Gratin", page, StringComparison.Ordinal);
        Assert.Contains("statt Sahne (Rahm)", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("x")]
    [InlineData("-1")]
    [InlineData("99999999999999")]
    public async Task RecipePage_WithMalformedCount_StillLoads(string value)
    {
        var resp = await _client.GetAsync(new Uri($"/recipe/gratin?shopping={value}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    [Fact]
    public async Task AudiencePicker_DropsSuccessNotice_FromReturnUrl()
    {
        var html = await _client.GetStringAsync(new Uri("/recipe/gratin?shopping=2", UriKind.Relative));

        Assert.Contains("<a href=\"/shopping\">Zur Einkaufsliste</a>", html, StringComparison.Ordinal);
        Assert.Contains("name=\"returnUrl\" value=\"/recipe/gratin\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("shopping=2\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("shakshuka")]
    [InlineData("gratin")]
    public async Task ShoppingButton_InTheDockSubmitsTheRecipeForm(string recipe)
    {
        _ = await _client.GetAsync(new Uri($"/profile/choose?id={ProfileStore.DefaultId}", UriKind.Relative));

        var html = await _client.GetStringAsync(new Uri($"/recipe/{recipe}", UriKind.Relative));

        Assert.Contains("action=\"/shopping/recipes\" id=\"shop-cta\"", html, StringComparison.Ordinal);
        Assert.Matches("class=\"section-dock\"[\\s\\S]*?<button type=\"submit\" form=\"shop-cta\"", html);
    }

    [Fact]
    public async Task ClearList_ShowsOnlyEmptyState()
    {
        _ = _list.AddOwn("Brot");

        var resp = await PostAsync("/shopping", "/shopping/clear", []);
        var html = await _client.GetStringAsync(new Uri(resp.Headers.Location!.OriginalString, UriKind.Relative));

        Assert.Contains("Noch nichts auf der Liste", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Die Liste ist leer", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AddOwnEntry_WithToken_Works()
    {
        var resp = await PostAsync("/shopping", "/shopping/own", new() { ["name"] = "Brot" });

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("Brot", Assert.Single(_list.GetAll()).Name);
    }

    [Theory]
    [InlineData("/shopping/clear")]
    [InlineData("/shopping/own")]
    [InlineData("/shopping/recipes")]
    [InlineData("/shopping/together")]
    [InlineData("/shopping/together/move")]
    [InlineData("/shopping/together/end")]
    public async Task Posts_WithoutAntiforgeryToken_AreRejected(string action)
    {
        _ = _list.AddOwn("Brot");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["name"] = "x", ["recipeId"] = "gratin" });

        var resp = await _client.PostAsync(new Uri(action, UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        Assert.Equal("Brot", Assert.Single(_list.GetAll()).Name);
    }

    [Fact]
    public async Task EmptyList_ShowsGuidance()
    {
        var html = await _client.GetStringAsync(new Uri("/shopping", UriKind.Relative));

        Assert.Contains("Noch nichts auf der Liste", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipePage_AsksForTheUiLanguage_AndOffersTheOriginal()
    {
        _query.Setup("gratin-en", new RecipeDetail(
            "gratin-en", "Potato gratin", "manual", Verdict.Green, false, [], [], [], IsTranslated: true));
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/recipe/gratin-en", UriKind.Relative));
        request.Headers.Add("Cookie", $"{LanguagePreference.CookieName}=en");

        var html = await (await _client.SendAsync(request)).Content.ReadAsStringAsync();

        Assert.Equal(["en"], _query.LastLanguage!.Chain);
        Assert.Contains("Translated.", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/recipe/gratin-en?original=1\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RecipePage_Original_AsksForGerman_AndOffersTheTranslation()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/recipe/gratin?original=1", UriKind.Relative));
        request.Headers.Add("Cookie", $"{LanguagePreference.CookieName}=es");

        var html = await (await _client.SendAsync(request)).Content.ReadAsStringAsync();

        // The page shows the original; the shopping cost prices the names the list would add (UI language).
        Assert.True(_query.Languages[0]!.IsOriginal);
        Assert.Contains(_query.Languages, l => l is { IsOriginal: false } && l.Chain.Contains("es"));
        Assert.Contains("Ver traducción", html, StringComparison.Ordinal);
    }

    private sealed class ShopFactory(IRecipeQuery query, ProfileStore people, ShoppingListStore list)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            _ = builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?> { ["Daolicious:DbPath"] = ":memory:" }));

            _ = builder.ConfigureServices(services =>
            {
                _ = services.RemoveAll<IRecipeQuery>();
                _ = services.RemoveAll<IRecipeImporter>();
                _ = services.RemoveAll<ProfileStore>();
                _ = services.RemoveAll<GroupStore>();
                _ = services.RemoveAll<ShoppingListStore>();
                _ = services.RemoveAll<ShoppingShareStore>();
                _ = services.RemoveAll<ShoppingAisleMemory>();
                _ = services.AddSingleton(new ShoppingAisleMemory(new HouseholdFolder(Path.GetDirectoryName(list.FilePath)!)));
                _ = services.RemoveAll<ShoppingProductStore>();
                _ = services.AddSingleton(new ShoppingProductStore(new HouseholdFolder(Path.GetDirectoryName(list.FilePath)!)));
                _ = services.RemoveAll<PantryStore>();
                _ = services.RemoveAll<StapleStore>();
                var staples = new StapleStore(new HouseholdFolder(Path.GetDirectoryName(list.FilePath)!));
                _ = services.AddSingleton(staples);
                _ = services.AddSingleton(new PantryStore(new HouseholdFolder(Path.GetDirectoryName(list.FilePath)!), staples, list));
                _ = services.AddSingleton(query);
                _ = services.AddSingleton(people);
                _ = services.AddSingleton(new GroupStore(Path.Combine(Path.GetDirectoryName(people.FilePath)!, "groups.json")));
                _ = services.AddSingleton(list);
                _ = services.AddSingleton(new ShoppingShareStore(
                    Path.Combine(Path.GetDirectoryName(list.FilePath)!, "shopping-share.json"), TimeProvider.System));
                _ = services.AddScoped<IRecipeImporter>(_ => new FakeRecipeImporter());
            });
        }
    }
}
