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

        var back = await PostAsync(client, review, review, F("name", "Robin"), F("shown", "trait:Hazelnut"));

        Assert.EndsWith("?words=none", back, StringComparison.Ordinal);
        Assert.DoesNotContain(People.GetAll(), p => p.Name == "Robin");
        var page = await PageAsync(client, back);
        Assert.Contains("value=\"Robin\"", page, StringComparison.Ordinal);
        Assert.DoesNotMatch("name=\"pick\" value=\"trait:Hazelnut\"[^>]*\\schecked", page);
    }

    [Fact]
    public async Task SingleFoods_AreSavedWithAllTheirNames_AndStandInTheListOfPeople()
    {
        await using var app = App();
        using var client = ClientOf(app);
        var review = await DescribeAsync(client, "Allergic to carrots");
        Assert.Contains("Karotte, R\u00FCebli, M\u00F6hre", await PageAsync(client, review), StringComparison.Ordinal);

        _ = await PostAsync(client, review, review, F("name", "Robin"), F("shown", "own:Karotte"), F("pick", "own:Karotte"));

        Assert.Equal(["Karotte", "R\u00FCebli", "M\u00F6hre"], Assert.Single(People.GetAll(), p => p.Name == "Robin").Settings.NotTolerated);
        Assert.Contains("Karotte, R\u00FCebli, M\u00F6hre", await PageAsync(client, "/profile"), StringComparison.Ordinal);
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
    public async Task EveryProposalStartsOn_AndOneSwitchedOffByHandStaysOffAfterTheReading()
    {
        await using var app = App();
        using var client = ClientOf(app);
        var review = await DescribeAsync(client, "Vertr\u00E4gt Haseln\u00FCsse. Sellerieallergie. Reagiert auf Blubber");
        var before = await PageAsync(client, review);
        Assert.Matches("name=\"pick\" value=\"trait:Hazelnut\"[^>]*\\schecked", before);
        Assert.Matches("name=\"pick\" value=\"trait:Celery\"[^>]*\\schecked", before);
        Assert.Contains("\u201EVertr\u00E4gt Haseln\u00FCsse\u201C", WebUtility.HtmlDecode(before), StringComparison.Ordinal);

        var job = await PostAsync(client, review, review, F("name", "Robin"), F("step", "read"),
            F("shown", "trait:Hazelnut"), F("shown", "trait:Celery"), F("pick", "trait:Hazelnut"));
        _ = await app.Services.GetRequiredService<IImportJobScheduler>().WaitForCompletionAsync(Guid.Parse(job.Split("job=")[1]), CancellationToken.None);
        await File.WriteAllTextAsync(Path.Combine(app.Services.GetRequiredService<DraftStore>().FolderOf(IdOf(review)), "person.json"), """
            {"v":1,"asked":true,"lines":[],"items":[{"choice":"trait:Celery","food":"","traces":false,"sure":true,"quote":"Blubber"},{"choice":"trait:Egg","food":"","traces":false,"sure":true,"quote":"Blubber"}],"left":[]}
            """);

        var after = await PageAsync(client, job);
        Assert.Matches("name=\"pick\" value=\"trait:Hazelnut\"[^>]*\\schecked", after);
        Assert.Matches("name=\"pick\" value=\"trait:Egg\"[^>]*\\schecked", after);
        Assert.DoesNotMatch("name=\"pick\" value=\"trait:Celery\"[^>]*\\schecked", after);
        // Only the row the reading added moves in.
        Assert.Equal(2, after.Split("data-just-read").Length);
    }

    /// <summary>The model may name a food by another of its names: still one row, not new, and off stays off.</summary>
    [Fact]
    public async Task FoodSwitchedOff_StaysOff_WhenTheReadingNamesItOtherwise()
    {
        await using var app = App();
        using var client = ClientOf(app);
        var review = await DescribeAsync(client, "Reagiert auf Karotten und Blubber");
        var job = await PostAsync(client, review, review, F("name", "Robin"), F("step", "read"), F("shown", "own:Karotten"));
        _ = await app.Services.GetRequiredService<IImportJobScheduler>().WaitForCompletionAsync(Guid.Parse(job.Split("job=")[1]), CancellationToken.None);
        await File.WriteAllTextAsync(Path.Combine(app.Services.GetRequiredService<DraftStore>().FolderOf(IdOf(review)), "person.json"), """
            {"v":1,"asked":true,"lines":[],"items":[{"choice":"avoid_food","food":"M\u00F6hren","traces":false,"sure":true,"quote":"Karotten"},{"choice":"trait:Egg","food":"","traces":false,"sure":true,"quote":"Blubber"}],"left":[]}
            """);

        var after = WebUtility.HtmlDecode(await PageAsync(client, job));
        Assert.Equal(3, after.Split("name=\"pick\"").Length);
        Assert.Matches("name=\"pick\" value=\"trait:Egg\"[^>]*\\schecked", after);
        Assert.DoesNotMatch("name=\"pick\" value=\"own:M\u00F6hren\"[^>]*\\schecked", after);
        Assert.Contains("value=\"own:M\u00F6hren\"", after, StringComparison.Ordinal);
        Assert.Equal(2, after.Split("data-just-read").Length);
    }

    /// <summary>Before the reading the list names what is sent; afterwards a statement stands in its row or in the list.</summary>
    [Fact]
    public async Task StatementShownInItsRow_IsNotListedAgainAfterTheReading()
    {
        await using var app = App();
        using var client = ClientOf(app);
        const string Statement = "Vertr\u00E4gt Haseln\u00FCsse, aber nicht roh";
        var review = await DescribeAsync(client, Statement);
        Assert.Equal(3, WebUtility.HtmlDecode(await PageAsync(client, review)).Split(Statement).Length);

        await File.WriteAllTextAsync(Path.Combine(app.Services.GetRequiredService<DraftStore>().FolderOf(IdOf(review)), "person.json"), """
            {"v":1,"asked":true,"lines":[],"items":[],"left":[]}
            """);

        var after = WebUtility.HtmlDecode(await PageAsync(client, review));
        Assert.Equal(2, after.Split(Statement).Length);
        Assert.Contains("Bitte pr\u00FCfen", after, StringComparison.Ordinal);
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

    [Fact]
    public async Task NothingToRead_ComesBackWithAReason()
    {
        await using var app = App();
        using var client = ClientOf(app);

        var back = await DescribeAsync(client, "");

        Assert.Equal($"{NewPage}?words=empty", back);
        Assert.Contains("notice--error", await PageAsync(client, back), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TooLongText_ComesBackToBeShortened_AndItsCopyGoesWithTheNextTry()
    {
        await using var app = App();
        using var client = ClientOf(app);
        var text = new string('x', PersonWordsEndpoints.MaxChars + 1);

        var back = await DescribeAsync(client, text);

        Assert.StartsWith($"{NewPage}?words=long&refused=", back, StringComparison.Ordinal);
        var page = await PageAsync(client, back);
        Assert.Contains("notice--error", page, StringComparison.Ordinal);
        Assert.Contains($">{text}</textarea>", page, StringComparison.Ordinal);

        var refused = back.Split("refused=")[1];
        _ = await DescribeAsync(client, "Haselnussallergie", F("refused", refused));
        Assert.False(Directory.Exists(app.Services.GetRequiredService<DraftStore>().FolderOf(refused)));
    }

    /// <summary>A form sends two characters for a line break, the field counts one.</summary>
    [Fact]
    public async Task LineBreaks_CountOnce()
    {
        await using var app = App();
        using var client = ClientOf(app);
        var text = string.Join("\r\n", Enumerable.Repeat(new string('x', 57), 17));
        Assert.True(text.Length > PersonWordsEndpoints.MaxChars);

        Assert.StartsWith(PersonWordsEndpoints.Path + "/", await DescribeAsync(client, text), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TracesAlone_AreSavedWithTheirAllergy()
    {
        await using var app = App();
        using var client = ClientOf(app);
        var review = await DescribeAsync(client, "Nussallergie, auch Spuren");

        _ = await PostAsync(client, review, review, F("name", "Robin"), F("shown", "trait:TreeNuts"), F("shown", "traces:TreeNuts"), F("pick", "traces:TreeNuts"));

        var saved = Assert.Single(People.GetAll(), p => p.Name == "Robin").Settings;
        Assert.Equal((FoodTraits.TreeNuts, FoodTraits.TreeNuts), (saved.Avoid, saved.TracesToo));
    }

    [Fact]
    public async Task WordsThatOnlyRepeatTheFood_AreNotShownTwice()
    {
        await using var app = App();
        using var client = ClientOf(app);

        var page = WebUtility.HtmlDecode(await PageAsync(client, await DescribeAsync(client, "Mag keine Pilze. Vertr\u00E4gt keine Tomaten")));

        Assert.Contains("Mag nicht: Pilze", page, StringComparison.Ordinal);
        Assert.Contains("Vertr\u00E4gt nicht: Tomaten", page, StringComparison.Ordinal);
        Assert.DoesNotContain("\u201EPilze\u201C", page, StringComparison.Ordinal);
        Assert.DoesNotContain("\u201ETomaten\u201C", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reading_IsNotListedAmongTheHouseholdsImports()
    {
        await using var app = App();
        using var client = ClientOf(app);
        var review = await DescribeAsync(client, "Reagiert auf Blubber");
        var job = (await PostAsync(client, review, review, F("name", "Robin"), F("step", "read"))).Split("job=")[1];

        Assert.DoesNotContain(job, await PageAsync(client, "/import"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task UploadThatBreaksOff_IsKeptNoLongerThanAPerson()
    {
        var drafts = new DraftStore(Path.Combine(Dir, "drafts"), TimeProvider.System);
        await using var broken = new BrokenStream();

        _ = await Assert.ThrowsAsync<IOException>(() => drafts.CreatePersonAsync(
            new PersonWords(null, null, "", ForToday: false, null), [new DraftFile("pass.jpg", "image/jpeg", broken)], CancellationToken.None));

        var folder = Assert.Single(Directory.GetDirectories(Path.Combine(Dir, "drafts")));
        Directory.SetLastWriteTimeUtc(folder, DateTime.UtcNow - DraftStore.PersonLifetime - TimeSpan.FromMinutes(1));
        drafts.RemoveExpired();
        Assert.False(Directory.Exists(folder));
    }

    private sealed class BrokenStream : MemoryStream
    {
        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken) => throw new IOException("broken");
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
