using System.Net;
using System.Net.Http.Headers;
using DAOlicious.Domain;
using DAOlicious.Web.Import;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Profiles.Words;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>A new person described in own words (docs/features/person-in-own-words.md): nothing counts before it is confirmed.</summary>
public sealed class PersonWordsTests : ProfileHostTestBase
{
    private const string NewPage = "/profile/person/new";

    private WebApplicationFactory<Program> App(bool reading = true) => Factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
    {
        _ = s.RemoveAll<DraftReading>().AddSingleton(new DraftReading(reading));
        _ = s.RemoveAll<DraftStore>().AddSingleton(new DraftStore(Path.Combine(Dir, "drafts"), TimeProvider.System));
        _ = s.RemoveAll<IRecipeImporter>().AddSingleton<IRecipeImporter>(new FakeRecipeImporter());
    }));

    private static HttpClient ClientOf(WebApplicationFactory<Program> app) =>
        app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    private static KeyValuePair<string, string> F(string name, string value) => new(name, value);

    private static async Task<string> PostAsync(HttpClient client, string page, string action, params KeyValuePair<string, string>[] fields)
    {
        using var resp = await client.PostFormAsync(page, action, fields);
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        return resp.Headers.Location!.OriginalString;
    }

    private static Task<string> DescribeAsync(HttpClient client, string text, params KeyValuePair<string, string>[] more) =>
        PostAsync(client, NewPage, PersonWordsEndpoints.Path, [F("text", text), .. more]);

    private static string IdOf(string location) => location[(PersonWordsEndpoints.Path.Length + 1)..].Split('?')[0];

    private static Task<string> PageAsync(HttpClient client, string url) => client.GetStringAsync(new Uri(url, UriKind.Relative));

    [Fact]
    public async Task Description_BecomesProposals_AndNothingIsSavedYet()
    {
        await using var app = App();
        using var client = ClientOf(app);

        var review = await DescribeAsync(client, "Robin hat eine Haselnussallergie und isst vegetarisch");
        var page = await PageAsync(client, review);

        Assert.DoesNotContain("Haselnuss", review, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("value=\"Robin\"", page, StringComparison.Ordinal);
        Assert.Matches("value=\"trait:Hazelnut\"[^>]*\\schecked", page);
        Assert.Matches("value=\"diet:Vegetarian\"[^>]*\\schecked", page);
        Assert.Contains("Haselnussallergie", page, StringComparison.Ordinal);
        Assert.DoesNotContain(People.GetAll(), p => p.Name == "Robin");
    }

    [Fact]
    public async Task OnlyWhatStaysSwitchedOn_IsSaved_AndTheWordsAreDeleted()
    {
        await using var app = App();
        using var client = ClientOf(app);
        var review = await DescribeAsync(client, "Haselnussallergie, vegetarisch");

        var back = await PostAsync(client, review, review, F("name", "Robin"),
            F("shown", "trait:Hazelnut"), F("shown", "diet:Vegetarian"), F("pick", "trait:Hazelnut"));

        Assert.Equal("/profile?saved=1", back);
        var saved = Assert.Single(People.GetAll(), p => p.Name == "Robin").Settings;
        Assert.Equal((FoodTraits.Hazelnut, Diet.Omnivore), (saved.Avoid, saved.Diet));
        Assert.False(saved.HistamineActive || saved.LactoseActive);
        Assert.False(Directory.Exists(app.Services.GetRequiredService<DraftStore>().FolderOf(IdOf(review))));
    }

    [Fact]
    public async Task EverythingSwitchedOff_IsNoAnswer()
    {
        await using var app = App();
        using var client = ClientOf(app);
        var review = await DescribeAsync(client, "Haselnussallergie");

        var back = await PostAsync(client, review, review, F("name", "Robin"), F("shown", "trait:Hazelnut"), F("proposed", "trait:Hazelnut"));

        Assert.EndsWith("?words=none", back, StringComparison.Ordinal);
        Assert.DoesNotContain(People.GetAll(), p => p.Name == "Robin");
        var page = await PageAsync(client, back);
        Assert.Contains("value=\"Robin\"", page, StringComparison.Ordinal);
        Assert.DoesNotMatch("name=\"pick\" value=\"trait:Hazelnut\"[^>]*\\schecked", page);
    }

    [Fact]
    public async Task OpenSentences_AreOnlySentOnRequest_AndTheDoubtIsSaidAfterSaving()
    {
        await using var app = App();
        using var client = ClientOf(app);
        var review = await DescribeAsync(client, "Haselnussallergie. Reagiert auf Blubber");
        var folder = app.Services.GetRequiredService<DraftStore>().FolderOf(IdOf(review));
        Assert.Contains("(Anthropic, USA)", await PageAsync(client, review), StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(folder, "person-request.json")));

        var reading = await PostAsync(client, review, review, F("name", "Robin"), F("step", "read"), F("shown", "trait:Hazelnut"), F("pick", "trait:Hazelnut"));

        Assert.Contains("?job=", reading, StringComparison.Ordinal);
        var sent = await File.ReadAllTextAsync(Path.Combine(folder, "person-request.json"));
        Assert.Contains("\"sentences\":[\"Reagiert auf Blubber\"]", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("Robin", sent, StringComparison.Ordinal);

        var back = await PostAsync(client, review, review, F("name", "Robin"), F("shown", "trait:Hazelnut"), F("pick", "trait:Hazelnut"));
        var robin = Assert.Single(People.GetAll(), p => p.Name == "Robin");
        Assert.Equal($"/profile/person/{robin.Id}?words=open", back);
        Assert.Contains("Ein Teil wurde nicht verstanden", await PageAsync(client, back), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SwitchNobodyTouched_FollowsTheNextReading_AndOneSwitchedOffByHandStaysOff()
    {
        await using var app = App();
        using var client = ClientOf(app);
        var review = await DescribeAsync(client, "Vertr\u00E4gt Haseln\u00FCsse. Sellerieallergie. Reagiert auf Blubber");
        var before = await PageAsync(client, review);
        Assert.DoesNotMatch("name=\"pick\" value=\"trait:Hazelnut\"[^>]*\\schecked", before);
        Assert.Contains("\u201EVertr\u00E4gt Haseln\u00FCsse\u201C", WebUtility.HtmlDecode(before), StringComparison.Ordinal);
        Assert.Contains("name=\"proposed\" value=\"trait:Celery\"", before, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"proposed\" value=\"trait:Hazelnut\"", before, StringComparison.Ordinal);

        // Celery is switched off by hand, hazelnut was never on.
        _ = await PostAsync(client, review, review, F("name", "Robin"), F("step", "read"),
            F("shown", "trait:Hazelnut"), F("shown", "trait:Celery"), F("proposed", "trait:Celery"));
        await File.WriteAllTextAsync(Path.Combine(app.Services.GetRequiredService<DraftStore>().FolderOf(IdOf(review)), "person.json"), """
            {"v":1,"asked":true,"lines":[],"items":[{"choice":"trait:Hazelnut","food":"","traces":false,"sure":true,"quote":"Blubber"}],"left":[]}
            """);

        var after = await PageAsync(client, review);
        Assert.Matches("name=\"pick\" value=\"trait:Hazelnut\"[^>]*\\schecked", after);
        Assert.DoesNotMatch("name=\"pick\" value=\"trait:Celery\"[^>]*\\schecked", after);
    }

    [Fact]
    public async Task Photo_IsRead_AndItsAnswerProposed()
    {
        await using var app = App();
        using var client = ClientOf(app);
        using var token = new StringContent(await client.TokenAsync(NewPage));
        using var file = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3]);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        using var form = new MultipartFormDataContent { { token, PageForm.TokenField }, { file, "file", "pass.jpg" } };

        using var resp = await client.PostAsync(new Uri(PersonWordsEndpoints.Path, UriKind.Relative), form);
        var location = resp.Headers.Location!.OriginalString;
        var job = await app.Services.GetRequiredService<IImportJobScheduler>().WaitForCompletionAsync(Guid.Parse(location.Split("job=")[1]), CancellationToken.None);

        Assert.Equal(ImportJobKind.ReadPerson, job!.Kind);
        var folder = app.Services.GetRequiredService<DraftStore>().FolderOf(IdOf(location));
        Assert.False(Directory.Exists(Path.Combine(folder, "input")));
        Assert.Contains("Lesen hat gerade nicht geklappt", await PageAsync(client, location), StringComparison.Ordinal);

        await File.WriteAllTextAsync(Path.Combine(folder, "person.json"), """
            {"v":1,"asked":false,"lines":["Sellerie ++"],"items":[{"choice":"trait:Celery","food":"","traces":false,"sure":true,"quote":"Sellerie"}],"left":[]}
            """);
        Assert.Matches("name=\"pick\" value=\"trait:Celery\"[^>]*\\schecked", await PageAsync(client, location));
    }

    [Fact]
    public async Task WithoutReading_NoPhotoAndNothingToSend()
    {
        await using var app = App(reading: false);
        using var client = ClientOf(app);
        Assert.DoesNotContain("Allergiepass fotografieren", await PageAsync(client, NewPage), StringComparison.Ordinal);

        var review = await DescribeAsync(client, "Reagiert auf Blubber");

        Assert.DoesNotContain("Von Claude lesen lassen", await PageAsync(client, review), StringComparison.Ordinal);
        Assert.DoesNotContain("job=", await PostAsync(client, review, review, F("name", ""), F("step", "read")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AddedForToday_GoesBackToTheList_AndIsAVisitor()
    {
        await using var app = App();
        using var client = ClientOf(app);
        var review = await DescribeAsync(client, "Haselnussallergie", F("today", "true"), F("returnUrl", "/week"));

        Assert.Equal("/week", await PostAsync(client, review, review, F("name", "Robin"), F("shown", "trait:Hazelnut"), F("pick", "trait:Hazelnut")));

        Assert.True(Assert.Single(People.GetAll(), p => p.Name == "Robin").Visitor);
    }

    [Fact]
    public async Task StoredPerson_OnlyGetsStricter()
    {
        var alex = People.Save(null, "Alex", IntoleranceSettings.Unrestricted with { Diet = Diet.Vegan, Avoid = FoodTraits.Egg });
        await using var app = App();
        using var client = ClientOf(app);
        var review = await DescribeAsync(client, "Haselnussallergie, vegetarisch", F("id", alex.Id));

        _ = await PostAsync(client, review, review, F("name", "Alex"),
            F("shown", "trait:Hazelnut"), F("pick", "trait:Hazelnut"), F("pick", "diet:Vegetarian"));

        var saved = People.Find(alex.Id)!.Settings;
        Assert.Equal((FoodTraits.Egg | FoodTraits.Hazelnut, Diet.Vegan), (saved.Avoid, saved.Diet));
    }

    [Theory]
    [InlineData("", "empty")]
    [InlineData("long", "long")]
    public async Task NothingToRead_ComesBackWithAReason(string text, string problem)
    {
        await using var app = App();
        using var client = ClientOf(app);

        var back = await DescribeAsync(client, text == "long" ? new string('x', PersonWordsEndpoints.MaxChars + 1) : text);

        Assert.Equal($"{NewPage}?words={problem}", back);
        Assert.Contains("notice--error", await PageAsync(client, back), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WordsThatWereNeverConfirmed_AreGoneAfterADay()
    {
        var drafts = new DraftStore(Path.Combine(Dir, "drafts"), TimeProvider.System);
        var id = await drafts.CreatePersonAsync(new PersonWords(null, null, "Haselnussallergie", ForToday: false, null), [], CancellationToken.None);
        Directory.SetLastWriteTimeUtc(drafts.FolderOf(id), DateTime.UtcNow - DraftStore.PersonLifetime - TimeSpan.FromMinutes(1));

        Assert.Null(drafts.PersonOf(id));
        drafts.RemoveExpired();

        Assert.False(Directory.Exists(drafts.FolderOf(id)));
    }

    [Fact]
    public async Task UnknownFolder_SaysSo() =>
        Assert.Contains("nicht mehr da", await PageAsync(Client, $"{PersonWordsEndpoints.Path}/{new string('a', 32)}"), StringComparison.Ordinal);
}
