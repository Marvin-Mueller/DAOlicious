using System.Net;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.EatingOut;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>Link for whoever cooks for the household (docs/features/host-guide.md): store, dishes, page.</summary>
public sealed partial class HostGuideTests : IDisposable
{
    private const string Secret = "geheim";
    private static readonly DateOnly Today = new(2026, 12, 12);
    private static readonly string[] Someone = ["p1"];

    private readonly TestDataDir _dir = new("dao-host-");
    private readonly HostGuideStore _links;
    private readonly FakeRecipeQuery _recipes = new();
    private readonly Dictionary<string, RecipeExtras> _extras = [];

    public HostGuideTests()
    {
        _links = new HostGuideStore(new HouseholdFolder(_dir));
    }

    /// <inheritdoc/>
    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Create_StoresOnlyTheHash_AndTheLinkWorksUntilTheEndOfTheDay()
    {
        var token = _links.Create(Today.AddDays(2), Someone, Today)!;

        Assert.DoesNotContain(token, File.ReadAllText(_links.FilePath), StringComparison.Ordinal);
        Assert.Equal(Someone, _links.Find(token, Today.AddDays(2))?.People);
        Assert.Null(_links.Find(token, Today.AddDays(3)));
        Assert.Null(_links.Find(token[..^1], Today));
        Assert.Null(_links.Find(null, Today));
    }

    [Fact]
    public void Create_RefusesNobody_DaysOutOfRange_AndTooManyLinks()
    {
        Assert.Null(_links.Create(Today, [], Today));
        Assert.Null(_links.Create(Today.AddDays(-1), Someone, Today));
        Assert.Null(_links.Create(Today.AddDays(HostGuideStore.MaxDaysAhead + 1), Someone, Today));

        for (var i = 0; i < HostGuideStore.MaxLinks; i++)
        {
            Assert.NotNull(_links.Create(Today, Someone, Today));
        }

        Assert.Null(_links.Create(Today, Someone, Today));
        Assert.NotNull(_links.Create(Today.AddDays(1), Someone, Today.AddDays(1)));
        _ = Assert.Single(_links.Open(Today));
    }

    [Fact]
    public void End_DeletesOneLink_AndSweepThePastOnes()
    {
        var kept = _links.Create(Today.AddDays(1), Someone, Today)!;
        var ended = _links.Create(Today, Someone, Today)!;

        _links.End(_links.Find(ended, Today)!.Id);

        Assert.Null(_links.Find(ended, Today));
        Assert.NotNull(_links.Find(kept, Today));
        _links.Sweep(Today.AddDays(2));
        Assert.Empty(_links.Open(DateOnly.MinValue));
    }

    [Fact]
    public void Dishes_NameEveryChange_AndLinkToTheSource()
    {
        var cream = new SubstitutionDto("Laktosefreier Rahm", "Any", "Equivalent", "", Product: "Rahm mit „laktosefrei“");
        Add("curry", [Line("200 ml Rahm", "sahne", 200, "ml"), Line("Butter", "butter")],
            [Flag("Sahne", "sahne", "Supporting", cream), Flag("Butter", "butter", "Garnish")]);

        var dish = Assert.Single(Assert.Single(Dishes()).Dishes);

        Assert.Equal("example.org", dish.Website);
        Assert.Equal(2, dish.Changes.Count);
        Assert.Contains("Laktosefreier Rahm", dish.Changes[0].To, StringComparison.Ordinal);
        Assert.Equal("Rahm mit „laktosefrei“", dish.Changes[0].Product);
        Assert.Equal(new HostChange("Butter", null, CheckLabel: false, null), dish.Changes[1]);
    }

    [Fact]
    public void Dishes_AFlagWithoutALineIsStillNamed()
    {
        Add("curry", [Line("Reis", "reis")], [Flag("Sahne", "sahne", "Garnish")]);

        Assert.Equal("Sahne", Assert.Single(Assert.Single(Assert.Single(Dishes()).Dishes).Changes).From);
    }

    [Fact]
    public void Dishes_LeaveOutWhatOnlyTheHouseholdCanCook()
    {
        Add("ok", [Line("Reis", "reis")]);
        Add("disliked", [Line("Oliven", "oliven")]);
        Add("homemade", [Line("Bouillon", "bouillon")]);
        Add("carried", [Line("Reis", "reis")], [Flag("Sahne", "sahne", "Garnish") with { Via = "own" }]);
        Add("edited", [Line("Reis", "reis")], origin: "edited");
        Add("unknown", [Line("Gewürz", "gewuerz")], [Flag("Gewürz", "gewuerz", "Garnish") with { Lactose = "None", Gap = "unknown" }]);
        Add("red", [Line("Rahm", "sahne")], [Flag("Sahne", "sahne", "Defining")]);
        Add("nosource", [Line("Reis", "reis")], source: "");
        Add("script", [Line("Reis", "reis")], source: "javascript:alert(1)");
        Add("deleted", [Line("Reis", "reis")]);
        _extras["deleted"] = new RecipeExtras("deleted", DeletedAt: DateTimeOffset.UnixEpoch);
        _recipes.Links.Add(new StoredHomemadeLink("Bouillon", "own", "Eigene Bouillon"));

        Assert.Equal("ok", Assert.Single(Assert.Single(Dishes()).Dishes).Title);
    }

    [Fact]
    public void Dishes_JudgeTheOriginal_NotTheHouseholdsOwnVersion()
    {
        Add("curry", [Line("Reis", "reis")]);
        _recipes.Originals["curry"] = Detail("curry", [Line("Rahm", "sahne")], [Flag("Sahne", "sahne", "Defining")], null, "https://example.org/curry");

        Assert.Empty(Dishes());
    }

    [Fact]
    public void Dishes_FavouritesFirst_AndTheSameForEveryView()
    {
        for (var i = 0; i < 12; i++)
        {
            Add($"r{i}", [Line("Reis", "reis")]);
        }

        _extras["r7"] = new RecipeExtras("r7", Favorite: true);

        var first = Dishes().Single().Dishes.Select(d => d.Title).ToList();

        Assert.Equal(6, first.Count);
        Assert.Equal("r7", first[0]);
        Assert.Equal(first, Dishes().Single().Dishes.Select(d => d.Title));
    }

    [Fact]
    public async Task Page_OpensWithoutSignIn_NamesNobody_AndEndsWithTheLink()
    {
        Add("curry", [Line("Reis", "reis")]);
        await using var factory = new HostFactory(_dir, _recipes);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var home = factory.Services.GetRequiredService<HouseholdRegistry>().Home;
        var robin = home.People.Save(null, "Robin", new IntoleranceSettings(false, true, true) { NotTolerated = ["Kürbis"] }, ["Oliven"]);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var url = HostGuideEndpoints.PageUrl(home.HostGuides.Create(today.AddDays(3), [robin.Id], today)!);

        using var response = await client.GetAsync(new Uri(url, UriKind.Relative));
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.DoesNotContain("Robin", html, StringComparison.Ordinal);
        Assert.Contains("Laktose", html, StringComparison.Ordinal);
        Assert.Contains("Kürbis", html, StringComparison.Ordinal);
        Assert.Contains("Oliven", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://example.org/curry\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Laktose", TitleTag().Match(html).Value, StringComparison.Ordinal);

        home.HostGuides.End(home.HostGuides.Open(today).Single().Id);
        var ended = await client.GetStringAsync(new Uri(url, UriKind.Relative));
        var unknown = await client.GetStringAsync(new Uri("/host/nope", UriKind.Relative));

        Assert.DoesNotContain("Laktose", ended, StringComparison.Ordinal);
        Assert.Equal(Heading().Match(unknown).Value, Heading().Match(ended).Value);
    }

    [Fact]
    public async Task Page_ClosesWhenSomeoneOnItIsDeleted()
    {
        await using var factory = new HostFactory(_dir, _recipes);
        using var client = factory.CreateClient();
        var home = factory.Services.GetRequiredService<HouseholdRegistry>().Home;
        var robin = home.People.Save(null, "Robin", new IntoleranceSettings(false, true, true));
        var luca = home.People.Save(null, "Luca", new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Peanut));
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var url = new Uri(HostGuideEndpoints.PageUrl(home.HostGuides.Create(today.AddDays(3), [robin.Id, luca.Id], today)!), UriKind.Relative);
        Assert.Contains("Erdn", await client.GetStringAsync(url), StringComparison.Ordinal);

        Assert.True(home.People.Delete(luca.Id));

        Assert.DoesNotContain("name=\"text\"", await client.GetStringAsync(url), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_ShowsTheHouseholdTheLinkBelongsTo()
    {
        await using var factory = new HostFactory(_dir, _recipes);
        using var client = factory.CreateClient();
        var registry = factory.Services.GetRequiredService<HouseholdRegistry>();
        _ = registry.Home.People.Save(null, "Robin", new IntoleranceSettings(false, true, true));
        var other = new HouseholdStores(HouseholdRegistry.DemoId, new HouseholdFolder(Path.Combine(_dir, "other")), TimeProvider.System);
        registry.UseDemo(other);
        var luca = other.People.Save(null, "Luca", new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Peanut));
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var token = other.HostGuides.Create(today.AddDays(3), [luca.Id], today)!;

        var html = await client.GetStringAsync(new Uri(HostGuideEndpoints.PageUrl(token), UriKind.Relative));

        Assert.Contains("Erdn", html, StringComparison.Ordinal);
        Assert.DoesNotContain("(Laktose)", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Links_AreMadeAndEndedOnlyBySomeoneSignedIn()
    {
        await using var factory = new HostFactory(_dir, _recipes);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var fields = new FormUrlEncodedContent([new("day", "2026-12-24")]);

        using var made = await client.PostAsync(new Uri(HostGuideEndpoints.CreatePath, UriKind.Relative), fields);
        using var ended = await client.PostAsync(new Uri(HostGuideEndpoints.EndPath, UriKind.Relative), fields);

        Assert.NotEqual(HttpStatusCode.OK, made.StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, ended.StatusCode);
        Assert.Empty(factory.Services.GetRequiredService<HouseholdRegistry>().Home.HostGuides.Open(DateOnly.MinValue));
    }

    [Fact]
    public void Dishes_FindOwnWordsInAnyLanguage_WhateverTheHostReads()
    {
        Add("olives", [Line("Oliven", "oliven")]);
        _recipes.Items[0] = _recipes.Items[0] with { CanonicalNames = ["oliven"], TranslatedNames = ["olives", "aceitunas"] };
        var robin = new PersonProfile("p1", "Robin", new IntoleranceSettings(false, true, true));

        Assert.NotEmpty(Dishes(robin));
        Assert.Empty(Dishes(robin with { Dislikes = ["olives"] }));
        Assert.Empty(Dishes(robin with { Dislikes = ["aceitunas"] }));
        Assert.Empty(Dishes(robin with { Settings = robin.Settings with { NotTolerated = ["olives"] } }));
        Assert.Empty(Dishes(robin with { Settings = robin.Settings with { NotTolerated = ["Aceituna"] } }));
        Assert.NotEmpty(Dishes(robin with { Settings = robin.Settings with { NotTolerated = ["courgettes"] } }));
    }

    [Theory]
    [InlineData("rice", "basmati rice", true)]
    [InlineData("chicken", "chicken thighs", true)]
    [InlineData("arroz", "arroz basmati", true)]
    [InlineData("tomatoes", "dried tomato", true)]
    [InlineData("olive oil", "extra virgin olive oil", true)]
    [InlineData("olive oil", "olives", false)]
    [InlineData("milk", "buttermilk", true)]
    [InlineData("rice and pasta", "basmati rice", true)]
    [InlineData("ham", "hamburger bun", false)]
    public void Dishes_FindOwnWordsInsideATranslatedName(string word, string translated, bool found)
    {
        Add("dish", [Line("Zutat", "zutat")]);
        _recipes.Items[0] = _recipes.Items[0] with { CanonicalNames = ["zutat"], TranslatedNames = [translated] };
        var robin = new PersonProfile("p1", "Robin", new IntoleranceSettings(false, true, true));

        Assert.Equal(found, Dishes(robin with { Dislikes = [word] }).Count == 0);
        Assert.Equal(found, Dishes(robin with { Settings = robin.Settings with { NotTolerated = [word] } }).Count == 0);
    }

    [Theory]
    [InlineData("Reis und Nudeln")]
    [InlineData("reis")]
    [InlineData("Hähnchen")]
    [InlineData("Soja")]
    [InlineData("Erdnüsse")]
    [InlineData("Ei")]
    [InlineData("Zucchini")]
    [InlineData("Kokos")]
    public void Dishes_FindOwnWordsInTheGermanName(string word)
    {
        var robin = new PersonProfile("p1", "Robin", new IntoleranceSettings(false, true, true) { NotTolerated = [word] });
        foreach (var name in new[] { "basmatireis", "hähnchenschenkel", "sojasauce", "erdnussöl", "eigelb", "kokosmilch" })
        {
            Add(name, [Line(name, name)]);
        }

        // Stored under a general name: the line as the source prints it still counts.
        Add("pfanne", [Line("2 Zucchini", "gemüse allgemein")]);

        Assert.Equal(6, Dishes(robin).Sum(c => c.Dishes.Count));
    }

    [Theory]
    [InlineData("Eier", "1 Ei")]
    [InlineData("Ei", "eiernudeln")]
    [InlineData("Ei", "eierteigwaren")]
    [InlineData("Ei", "hühnerei")]
    [InlineData("Eier", "vollei")]
    [InlineData("Ei", "hartgekochte eier")]
    [InlineData("Nüsse", "Walnusskerne")]
    [InlineData("Nuss", "Haselnusskerne")]
    [InlineData("Nüsse", "gemahlene Haselnüsse")]
    [InlineData("Nuss", "Macadamianüsse")]
    [InlineData("Nüsse", "walnuss")]
    [InlineData("nuts", "hazelnut")]
    [InlineData("nuez", "nueces")]
    [InlineData("Kirsche", "Sauerkirschen")]
    [InlineData("Bohne", "Kidneybohnen")]
    [InlineData("Gurke", "essiggurken")]
    [InlineData("Champignons (roh)", "champignons")]
    [InlineData("rohe Zwiebeln", "zwiebel")]
    public void Dishes_FindOwnWordsInsideALongerOne_AsIngredientAndAsSubstitute(string word, string name)
    {
        var robin = new PersonProfile("p1", "Robin", new IntoleranceSettings(false, true, true));
        PersonProfile[] both = [robin with { Dislikes = [word] }, robin with { Settings = robin.Settings with { NotTolerated = [word] } }];
        Add("dish", [Line(name, "zutat")]);
        Assert.NotEmpty(Dishes(robin));
        Assert.All(both, person => Assert.Empty(Dishes(person)));

        _recipes.Items.Clear();
        Add("swapped", [Line("Rahm", "sahne")], [Flag("Sahne", "sahne", "Supporting", new SubstitutionDto(name, "Any", "Equivalent", ""))]);
        Assert.Contains(Dishes(robin).Single().Dishes.Single().Changes, c => c.To!.Contains(name, StringComparison.Ordinal));
        Assert.All(both, person => Assert.DoesNotContain(
            Dishes(person).SelectMany(c => c.Dishes).SelectMany(d => d.Changes), c => c.To?.Contains(name, StringComparison.Ordinal) == true));
    }

    [Theory]
    [InlineData("Ei", "eisbergsalat")]
    [InlineData("Reis", "preiselbeeren")]
    [InlineData("Rum", "krume")]
    [InlineData("Ei", "reis")]
    [InlineData("Ei", "weizen")]
    public void Dishes_KeepWhatOnlySoundsLikeAnOwnWord(string word, string name)
    {
        Add("dish", [Line(name, name)]);

        Assert.NotEmpty(Dishes(new PersonProfile("p1", "Robin", new IntoleranceSettings(false, true, true) { NotTolerated = [word] })));
    }

    [Theory]
    [InlineData("rice", false)]
    [InlineData("Reis", false)]
    [InlineData("Hirse, arroz", false)]
    [InlineData("Kokos", false)]
    [InlineData("noodles", true)]
    public void Dishes_NeverRecommendAnOwnWordAsSubstitute(string word, bool recommended)
    {
        var rice = new SubstitutionDto("Weisser Reis mit Kokosmilch", "Any", "Equivalent", "",
            ToDisplayNames: new Dictionary<string, string> { ["en"] = "White rice", ["es"] = "Arroz blanco" });
        Add("dish", [Line("Rahm", "sahne")], [Flag("Sahne", "sahne", "Supporting", rice)]);
        var robin = new PersonProfile("p1", "Robin", new IntoleranceSettings(false, true, true));

        Assert.Equal(recommended, NamesRice(robin with { Dislikes = [word] }));
        Assert.Equal(recommended, NamesRice(robin with { Settings = robin.Settings with { NotTolerated = [word] } }));

        // For a German word the verdict already finds another way: the line is left out.
        bool NamesRice(PersonProfile person)
        {
            return Dishes(person).SelectMany(c => c.Dishes).SelectMany(d => d.Changes).Any(c => c.To?.Contains("Reis", StringComparison.Ordinal) == true);
        }
    }

    [Fact]
    public void Dishes_LeaveOutHotOnesForWhoLikesItMild()
    {
        Add("curry", [Line("Chili", "chili") with { Tastes = ["hot"] }]);
        var robin = new PersonProfile("p1", "Robin", new IntoleranceSettings(false, true, true));

        Assert.NotEmpty(Dishes(robin));
        Assert.Empty(Dishes(robin with { Mild = true }));
    }

    [Fact]
    public void Words_KeepEveryWordOfEverybody()
    {
        var one = Enumerable.Range(0, 20).Select(i => $"Wort {i}").ToList();
        var other = Enumerable.Range(18, 20).Select(i => $"wort {i}").ToList();

        Assert.Equal(38, HostGuide.Words([one, null, other]).Count);
    }

    [Theory]
    [InlineData(Diet.Omnivore, FoodTraits.None, null, true)]
    [InlineData(Diet.Omnivore, FoodTraits.Fish, null, false)]
    [InlineData(Diet.Vegetarian, FoodTraits.None, null, false)]
    [InlineData(Diet.Vegan, FoodTraits.None, null, false)]
    [InlineData(Diet.Omnivore, FoodTraits.None, "Fisch", false)]
    [InlineData(Diet.Omnivore, FoodTraits.None, "Fische", false)]
    [InlineData(Diet.Omnivore, FoodTraits.None, "Fisch und Meeresfrüchte", false)]
    [InlineData(Diet.Omnivore, FoodTraits.None, "Shellfish and fish", false)]
    [InlineData(Diet.Omnivore, FoodTraits.None, "Thunfisch", true)]
    [InlineData(Diet.Omnivore, FoodTraits.None, "alle Fische", false)]
    [InlineData(Diet.Omnivore, FoodTraits.None, "geräucherter Fisch", true)]
    [InlineData(Diet.Omnivore, FoodTraits.None, "fish sauce", true)]
    [InlineData(Diet.Omnivore, FoodTraits.None, "Fisch aus der Dose", true)]
    public void Tips_SayNothingAboutFish_WhenSomeoneEatsNone(Diet diet, FoodTraits avoid, string? word, bool expected)
    {
        var settings = new IntoleranceSettings(false, false, true, Diet: diet, Avoid: avoid) { NotTolerated = word is null ? null : [word] };
        var tips = HostGuide.Tips(
        [
            new PersonProfile("p1", "Robin", new IntoleranceSettings(true, false, true)),
            new PersonProfile("p2", "Luca", settings),
        ]);

        Assert.Equal(expected, tips.Contains(AllergyCard.AskFishFresh));
        Assert.Contains(AllergyCard.AskFreshlyCooked, tips);
    }

    [Fact]
    public void Forget_DeletesLinksWithSomeoneWhoIsGone()
    {
        _ = _links.Create(Today, [.. Someone, "p2"], Today);
        _ = _links.Create(Today, Someone, Today);

        _links.Forget(Someone);

        Assert.Equal(Someone, Assert.Single(_links.Open(Today)).People);
    }

    [Fact]
    public async Task Page_NamesAllWordsOfAllPeople()
    {
        await using var factory = new HostFactory(_dir, _recipes);
        using var client = factory.CreateClient();
        var home = factory.Services.GetRequiredService<HouseholdRegistry>().Home;
        string Person(string name)
        {
            return home.People.Save(null, name,
                new IntoleranceSettings(false, true, true) { NotTolerated = [.. Enumerable.Range(0, 14).Select(i => $"{name}wort{i}x")] }).Id;
        }

        var ids = new List<string> { Person("Robin"), Person("Luca") };
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var html = await client.GetStringAsync(new Uri(HostGuideEndpoints.PageUrl(home.HostGuides.Create(today.AddDays(1), ids, today)!), UriKind.Relative));

        Assert.All(Enumerable.Range(0, 14), i => Assert.Contains($"Lucawort{i}x", html, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sheet_NeverPassesOnWhatAGuestAnswered()
    {
        await using var factory = new HostFactory(_dir, _recipes, password: "");
        using var client = factory.CreateClient();
        var home = factory.Services.GetRequiredService<HouseholdRegistry>().Home;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var robin = home.People.Save(null, "Robin", new IntoleranceSettings(false, true, true));
        var lena = home.People.SaveGuest(null, "Lena", new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Sesame), [],
            new GuestVisit("i1", today.AddDays(3)))!;
        var day = MealPlanEndpoints.Iso(today.AddDays(3));

        using var alone = await client.PostFormAsync("/eating-out", HostGuideEndpoints.CreatePath, [new("day", day), new("for", lena.Id)]);
        Assert.Empty(home.HostGuides.Open(today));
        Assert.DoesNotContain("id=\"host-link-day\"", await alone.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        using var both = await client.PostFormAsync("/eating-out", HostGuideEndpoints.CreatePath,
            [new("day", day), new("for", robin.Id), new("for", lena.Id)]);
        Assert.Equal([robin.Id], Assert.Single(home.HostGuides.Open(today)).People);
    }

    [Fact]
    public async Task Sheet_EndsLinksFromAnEmptyCard_AndNamesWhoTheyAreFor()
    {
        await using var factory = new HostFactory(_dir, _recipes, password: "");
        using var client = factory.CreateClient();
        var home = factory.Services.GetRequiredService<HouseholdRegistry>().Home;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var robin = home.People.Save(null, "Robin", new IntoleranceSettings(false, true, true));
        var luca = home.People.Save(null, "Luca", new IntoleranceSettings(false, false, true));
        var card = new Uri($"/eating-out?for={luca.Id}", UriKind.Relative);
        Assert.DoesNotContain("id=\"host-link\"", await client.GetStringAsync(card), StringComparison.Ordinal);

        _ = home.HostGuides.Create(today.AddDays(3), [robin.Id], today);
        var html = await client.GetStringAsync(card);

        Assert.Matches("aria-label=\"[^\"]*Robin\"", html[html.IndexOf("id=\"host-link\"", StringComparison.Ordinal)..]);
        Assert.DoesNotContain("id=\"host-link-day\"", html, StringComparison.Ordinal);

        Assert.True(home.People.Delete(robin.Id));
        Assert.DoesNotContain("id=\"host-link\"", await client.GetStringAsync(card), StringComparison.Ordinal);
    }

    private IReadOnlyList<HostCourse> Dishes(PersonProfile? person = null) =>
        HostGuide.Dishes(_recipes, _extras,
            [person ?? new PersonProfile("p1", "Robin", new IntoleranceSettings(false, true, true), ["Oliven"])],
            Texts.For(UiLanguage.German), "seed");

    private void Add(string id, IReadOnlyList<RecipeIngredientDto> lines, IReadOnlyList<FlaggedIngredientDto>? flags = null,
        string? origin = "web", string? source = null)
    {
        var url = source ?? $"https://example.org/{id}";
        _recipes.Setup(id, Detail(id, lines, flags ?? [], origin, url));
        _recipes.Items.Add(new RecipeListItem(id, id, url, Verdict.Green, HasUnfixableCore: false, []));
    }

    private static RecipeDetail Detail(
        string id, IReadOnlyList<RecipeIngredientDto> lines, IReadOnlyList<FlaggedIngredientDto> flags, string? origin, string url) =>
        new(id, id, url, Verdict.Green, HasUnfixableCore: false, lines, flags, [], Origin: origin);

    private static RecipeIngredientDto Line(string text, string name, double? amount = null, string? unit = null) =>
        new(text, name, amount, unit, "Supporting");

    private static FlaggedIngredientDto Flag(string name, string canonical, string role, SubstitutionDto? swap = null) =>
        new(name, role, "WellTolerated", [], FreshnessDependent: false, Lactose: "High", swap, CanonicalName: canonical);

    [GeneratedRegex("<title>.*?</title>", RegexOptions.Singleline)]
    private static partial Regex TitleTag();

    [GeneratedRegex("<h1.*?</h1>", RegexOptions.Singleline)]
    private static partial Regex Heading();

    private sealed class HostFactory(string dir, FakeRecipeQuery recipes, string password = Secret, FakeRecipeImporter? importer = null, bool reading = false) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder
                .UseSetting("Daolicious:DbPath", Path.Combine(dir, "recipes.db"))
                .UseSetting("Daolicious:Auth:Password", password)
                .ConfigureServices(services =>
                {
                    _ = services.RemoveAll<IRecipeQuery>();
                    _ = services.AddSingleton<IRecipeQuery>(recipes);
                    _ = services.RemoveAll<DraftReading>();
                    _ = services.AddSingleton(new DraftReading(reading));
                    if (importer is not null)
                    {
                        _ = services.RemoveAll<IRecipeImporter>();
                        _ = services.AddSingleton<IRecipeImporter>(importer);
                    }
                });
    }
}
