using System.Net;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Import;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>A dish guessed from a photo: the review page and what reaches the diary (docs/features/plate-photo.md).</summary>
public sealed partial class DiaryEndpointTests
{
    /// <summary>dish.json as the ingest writes it: two foods seen, cream and pepper only likely.</summary>
    private const string GuessedDish = """
        {"v": 1, "dishes": [{"name": "Carbonara", "lines": [
          {"text": "Spaghetti", "likely": false, "canonical_name": "spaghetti", "role": "Defining", "grams": [100, 150], "per_100g": [350, 2, 0.5, 70, 3, 4, 12, 0]},
          {"text": "Speck", "likely": false, "canonical_name": "speck", "role": "Supporting", "grams": [30, 40], "per_100g": [500, 50, 20, 0, 0, 0, 15, 3]},
          {"text": "Sahne", "likely": true, "canonical_name": "rahm", "role": "Supporting", "grams": [30, 100], "per_100g": [300, 30, 20, 3, 3, 0, 2, 0.1]},
          {"text": "Pfeffer", "likely": true, "canonical_name": "pfeffer", "role": "Supporting", "grams": [1, 2], "per_100g": [0, 0, 0, 0, 0, 0, 0, 0]}],
          "flags": [
            {"display_name": "Speck", "canonical_name": "speck", "role": "supporting", "histamine_class": "Avoid", "lactose": "None"},
            {"display_name": "Rahm", "canonical_name": "rahm", "role": "supporting", "histamine_class": "WellTolerated", "lactose": "High"}],
          "likely": ["rahm"]}]}
        """;

    private static async Task<string> GuessedAsync(DraftStore drafts, string recipes = "")
    {
        await using var photo = new MemoryStream([1]);
        var id = await drafts.CreatePlateAsync(new DraftFile("t.jpg", "image/jpeg", photo), ProfileStore.DefaultId, [], "de", CancellationToken.None);
        await File.WriteAllTextAsync(Path.Combine(drafts.FolderOf(id), "dish.json"), GuessedDish);
        await File.WriteAllTextAsync(Path.Combine(drafts.FolderOf(id), "candidates.json"), $$"""{"v":1,"recipes":[{{recipes}}]}""");
        return id;
    }

    private static async Task<HttpResponseMessage> PostDishAsync(HttpClient client, string id, params (string Name, string Value)[] fields)
    {
        using var form = new FormUrlEncodedContent([
            new("__RequestVerificationToken", await TokenOfAsync(client)),
            new("personId", ProfileStore.DefaultId),
            new("name", "Carbonara"),
            new("shown", "spaghetti"), new("shown", "speck"),
            .. fields.Select(f => KeyValuePair.Create(f.Name, f.Value))]);
        return await client.PostAsync(new Uri($"{PlateEndpoints.Path}/{id}", UriKind.Relative), form);
    }

    private static Task<string> DishPageAsync(HttpClient client, string id) =>
        client.GetStringAsync(new Uri(PlateDishEndpoints.PageHref(id), UriKind.Relative));

    private static HttpClient PhotoClient(WebApplicationFactory<Program> app) => app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Fact]
    public async Task GuessedDish_IsShownAsAnEstimate_WithAQuestionForWhatMatters_AndNeverAsFine()
    {
        await using var app = WithPhotos(new FakeRecipeImporter());
        using var client = PhotoClient(app);
        var id = await GuessedAsync(app.Services.GetRequiredService<DraftStore>());

        var page = await DishPageAsync(client, id);

        Assert.Contains("value=\"Carbonara\"", page, StringComparison.Ordinal);
        Assert.Contains("Ist Rahm drin?", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Ist Pfeffer drin?", page, StringComparison.Ordinal);
        Assert.Contains("Vermutlich auch drin: Pfeffer.", page, StringComparison.Ordinal);
        Assert.DoesNotContain("verdict--ok", page, StringComparison.Ordinal);
        // Seen foods at their fewest grams (350 + 150) up to everything at its most (525 + 200 + 300).
        Assert.Contains("ca. 500\u20131050 kcal", page, StringComparison.Ordinal);
    }

    [Fact]
    public void Reasons_NameAFoodLikeItsChip()
    {
        var dish = new PlateDish("Toast", [new GuessedFood("peanut butter", "Erdnussbutter", Likely: false)], new HashSet<string>(),
            """[{"display_name": "Erdnussbutter", "canonical_name": "Erdnussbutter", "role": "supporting", "histamine_class": "Avoid", "lactose": "None"}]""",
            RecipeDbSchema.FlagsVersion,
            new Dictionary<string, string>());

        var guess = new PlateGuess(dish, GuessAnswers.None, IntoleranceSettings.Default, new ContentLanguage(["en"]));

        Assert.Equal("peanut butter", Assert.Single(guess.Estimate.Points).Name);
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(11, false)]
    public async Task PlateRatedBeforeTheRyeTrait_AsksAboutRye(int flagsVersion, bool asks)
    {
        await using var app = WithPhotos(new FakeRecipeImporter());
        var drafts = app.Services.GetRequiredService<DraftStore>();
        var id = await GuessedAsync(drafts);
        await File.WriteAllTextAsync(Path.Combine(drafts.FolderOf(id), "dish.json"), $$"""
            {"v": 1, "dishes": [{"name": "Znüni", "flags_version": {{flagsVersion}}, "likely": [],
              "lines": [{"text": "Brot", "canonical_name": "brot", "role": "Defining"}],
              "flags": [{"display_name": "Brot", "canonical_name": "brot", "role": "defining", "histamine_class": "WellTolerated", "lactose": "None", "contains": ["Gluten", "Wheat"]}]}]}
            """);
        var noRye = new IntoleranceSettings(false, false, true) { Avoid = FoodTraits.Rye };

        var guess = new PlateGuess(drafts.PlateDishOf(id, ProfileStore.DefaultId)!, GuessAnswers.None, noRye, language: null);

        Assert.Equal(asks, guess.Estimate.Points.Count > 0);
    }

    [Fact]
    public async Task MealSheet_OffersTheGuess_AsTheAnswerOrNextToOwnRecipes()
    {
        await using var app = WithPhotos(new FakeRecipeImporter());
        using var client = PhotoClient(app);
        var drafts = app.Services.GetRequiredService<DraftStore>();

        var alone = await GuessedAsync(drafts);
        var page = await client.GetStringAsync(new Uri($"{DiaryEndpoints.PageHref(ProfileStore.DefaultId)}&plate={alone}", UriKind.Relative));
        Assert.Contains("Carbonara pr", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Kein eigenes Rezept erkannt.", page, StringComparison.Ordinal);

        var both = await GuessedAsync(drafts, "\"pasta\"");
        page = await client.GetStringAsync(new Uri($"{DiaryEndpoints.PageHref(ProfileStore.DefaultId)}&plate={both}", UriKind.Relative));
        Assert.Contains("Ist es eines davon?", page, StringComparison.Ordinal);
        Assert.Contains($"href=\"/diary/plate/{both}\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Correcting_KeepsTheAnswers_AndLogsNothingYet()
    {
        await using var app = WithPhotos(new FakeRecipeImporter());
        using var client = PhotoClient(app);
        var id = await GuessedAsync(app.Services.GetRequiredService<DraftStore>());

        var resp = await PostDishAsync(client, id, ("food", "spaghetti"), ("ask-rahm", "no"), ("ask-unknown", "yes"), ("portion", "Small"));

        Assert.Equal($"/diary/plate/{id}", resp.Headers.Location!.OriginalString);
        var review = app.Services.GetRequiredService<DraftStore>().PlateReviewOf(id)!;
        Assert.Equal(["rahm", "speck"], review.Out.Order());
        Assert.Empty(review.In);
        Assert.Equal(PortionSize.Small, review.Portion);
        // Spaghetti only, a small serving: 245 to 367.5 kcal.
        Assert.Contains("ca. 200", await DishPageAsync(client, id), StringComparison.Ordinal);
        Assert.Empty(Diary.For(ProfileStore.DefaultId));
    }

    [Fact]
    public async Task Saving_LogsOnlyConfirmedFoods_WithTheSpan_AndDropsTheFolder()
    {
        await using var app = WithPhotos(new FakeRecipeImporter());
        using var client = PhotoClient(app);
        var drafts = app.Services.GetRequiredService<DraftStore>();
        var id = await GuessedAsync(drafts);

        var resp = await PostDishAsync(client, id, ("food", "spaghetti"), ("food", "speck"), ("step", "save"));

        Assert.EndsWith("added=mahlzeit", resp.Headers.Location!.OriginalString, StringComparison.Ordinal);
        var meal = Assert.Single(Diary.For(ProfileStore.DefaultId));
        Assert.Equal(("Carbonara", null), (meal.Title, meal.RecipeId));
        Assert.Equal(["spaghetti", "speck"], meal.Foods!.Select(f => f.Name));
        Assert.Equal((500m, 1025m), (meal.Nutrition!.Estimate!.Low.EnergyKcal, meal.Nutrition.Estimate.High.EnergyKcal));
        Assert.False(Directory.Exists(drafts.FolderOf(id)));

        var page = await client.GetStringAsync(new Uri(DiaryEndpoints.PagePath, UriKind.Relative));
        Assert.Contains("ca. 750 von ", page, StringComparison.Ordinal);
        Assert.Contains("ca. 500\u20131050 kcal", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConfirmedLikelyFood_ReachesTheDiary()
    {
        await using var app = WithPhotos(new FakeRecipeImporter());
        using var client = PhotoClient(app);
        var id = await GuessedAsync(app.Services.GetRequiredService<DraftStore>());

        _ = await PostDishAsync(client, id, ("food", "spaghetti"), ("ask-rahm", "yes"), ("step", "save"));

        var foods = Assert.Single(Diary.For(ProfileStore.DefaultId)).Foods!;
        Assert.Equal(["spaghetti", "rahm"], foods.Select(f => f.Name));
        Assert.NotEqual(FoodLoads.None, foods[1].Loads);
    }

    [Fact]
    public async Task WithoutAName_NothingIsLogged()
    {
        await using var app = WithPhotos(new FakeRecipeImporter());
        using var client = PhotoClient(app);
        var id = await GuessedAsync(app.Services.GetRequiredService<DraftStore>());
        using var form = new FormUrlEncodedContent([
            new("__RequestVerificationToken", await TokenOfAsync(client)), new("personId", ProfileStore.DefaultId), new("name", " "), new("step", "save")]);

        var resp = await client.PostAsync(new Uri($"{PlateEndpoints.Path}/{id}", UriKind.Relative), form);

        var page = await client.GetStringAsync(resp.Headers.Location);
        Assert.Contains("Schreib, was es war.", page, StringComparison.Ordinal);
        Assert.Empty(Diary.For(ProfileStore.DefaultId));
    }

    [Fact]
    public async Task AddedFood_GoesToTheIngest_EvenWhenSaveWasPressed()
    {
        var importer = new FakeRecipeImporter();
        await using var app = WithPhotos(importer);
        using var client = PhotoClient(app);
        var drafts = app.Services.GetRequiredService<DraftStore>();
        var id = await GuessedAsync(drafts);

        var resp = await PostDishAsync(client, id, ("food", "spaghetti"), ("food", "speck"), ("add", " Erbsen, Ei "), ("step", "save"));

        var location = resp.Headers.Location!.OriginalString;
        Assert.StartsWith($"/diary/plate/{id}?job=", location, StringComparison.Ordinal);
        _ = await app.Services.GetRequiredService<IImportJobScheduler>().WaitForCompletionAsync(Guid.Parse(location.Split("job=")[1]), CancellationToken.None);
        Assert.Contains(drafts.FolderOf(id), importer.DraftCalls);
        using var added = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(drafts.FolderOf(id), "plate-added.json")));
        Assert.Equal(["Erbsen", "Ei"], added.RootElement.GetProperty("lines").EnumerateArray().Select(l => l.GetString()));
        Assert.Empty(Diary.For(ProfileStore.DefaultId));
    }

    [Fact]
    public async Task FoodNoListKnows_IsNamedAsNotRated_UnlessItIsTakenOut()
    {
        await using var app = WithPhotos(new FakeRecipeImporter());
        using var client = PhotoClient(app);
        var drafts = app.Services.GetRequiredService<DraftStore>();
        var id = await GuessedAsync(drafts);
        Assert.DoesNotContain("nicht einsch", await DishPageAsync(client, id), StringComparison.Ordinal);

        var path = Path.Combine(drafts.FolderOf(id), "dish.json");
        await File.WriteAllTextAsync(path, GuessedDish.Replace("\"role\": \"Defining\",", "\"role\": \"Defining\", \"unrated\": true,", StringComparison.Ordinal));

        Assert.Contains("einschätzen: Spaghetti.", System.Net.WebUtility.HtmlDecode(await DishPageAsync(client, id)), StringComparison.Ordinal);
        using var _ = await PostDishAsync(client, id, ("food", "speck"));
        Assert.DoesNotContain("nicht einsch", await DishPageAsync(client, id), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AddingAFoodUnderAnotherName_BringsItBack_AfterItWasRuledOut()
    {
        await using var app = WithPhotos(new FakeRecipeImporter());
        using var client = PhotoClient(app);
        var drafts = app.Services.GetRequiredService<DraftStore>();
        var id = await GuessedAsync(drafts);
        using var ruledOut = await PostDishAsync(client, id, ("food", "spaghetti"), ("ask-rahm", "no"));
        using var added = await PostDishAsync(client, id, ("food", "spaghetti"), ("ask-rahm", "no"), ("add", "Schlagrahm, Speckwürfel"));
        _ = await RatedAgainAsync(app, added);

        // The rating says which foods the words mean.
        await File.WriteAllTextAsync(Path.Combine(drafts.FolderOf(id), "dish.json"), GuessedDish
            .Replace("\"text\": \"Sahne\", \"likely\": true,", "\"text\": \"Sahne\", \"likely\": false, \"typed\": [\"Schlagrahm\"],", StringComparison.Ordinal)
            .Replace("\"text\": \"Speck\",", "\"text\": \"Speck\", \"typed\": [\"Speckwürfel\"],", StringComparison.Ordinal));
        using var saved = await PostDishAsync(client, id, ("food", "spaghetti"), ("food", "speck"), ("food", "rahm"), ("shown", "rahm"), ("step", "save"));

        Assert.Equal(["rahm", "spaghetti", "speck"], Assert.Single(Diary.For(ProfileStore.DefaultId)).Foods!.Select(f => f.Name).Order());
    }

    [Fact]
    public async Task AddedFood_ThatWasNotRated_GoesBackIntoTheField_UntilItIsTakenOut()
    {
        await using var app = WithPhotos(new FakeRecipeImporter());
        using var client = PhotoClient(app);
        var drafts = app.Services.GetRequiredService<DraftStore>();
        var id = await GuessedAsync(drafts);
        using var added = await PostDishAsync(client, id, ("food", "spaghetti"), ("food", "speck"), ("add", "Erbsen"));
        _ = await RatedAgainAsync(app, added);

        // The fake ingest leaves the dish as it was, like a rating that failed.
        var page = await DishPageAsync(client, id);
        Assert.Contains("value=\"Erbsen\"", page, StringComparison.Ordinal);
        Assert.Contains("nzen hat gerade nicht geklappt", page, StringComparison.Ordinal);

        using var cleared = await PostDishAsync(client, id, ("food", "spaghetti"), ("food", "speck"), ("add", ""));
        Assert.Empty(drafts.PlateReviewOf(id)!.Added);
        Assert.DoesNotContain("nzen hat gerade nicht geklappt", await DishPageAsync(client, id), StringComparison.Ordinal);
    }

    /// <summary>The ingest writes the word back with one space, whatever was typed between the words.</summary>
    [Fact]
    public async Task AddedFood_TypedWithDoubledSpaces_StaysOnThePlate_ThroughTheNextFoodAndSaving()
    {
        await using var app = WithPhotos(new FakeRecipeImporter());
        using var client = PhotoClient(app);
        var drafts = app.Services.GetRequiredService<DraftStore>();
        var id = await GuessedAsync(drafts);
        var dishFile = Path.Combine(drafts.FolderOf(id), "dish.json");
        const string Oil = """{"text": "olive oil", "likely": false, "canonical_name": "olivenöl", "role": "Supporting", "typed": ["olive oil"]}""";
        const string Peas = """{"text": "peas", "likely": false, "canonical_name": "erbsen", "role": "Supporting", "typed": ["peas"]}""";
        (string, string)[] plate = [("food", "spaghetti"), ("food", "speck")];

        using var oil = await PostDishAsync(client, id, [.. plate, ("add", "olive \u00a0 oil")]);
        _ = await RatedAgainAsync(app, oil);
        await File.WriteAllTextAsync(dishFile, WithLines(Oil));
        Assert.DoesNotContain("nzen hat gerade nicht geklappt", await DishPageAsync(client, id), StringComparison.Ordinal);

        plate = [.. plate, ("shown", "olivenöl"), ("food", "olivenöl")];
        using var peas = await PostDishAsync(client, id, [.. plate, ("add", "peas")]);
        _ = await RatedAgainAsync(app, peas);
        Assert.Equal(["olive oil", "peas"], drafts.PlateReviewOf(id)!.Added);
        await File.WriteAllTextAsync(dishFile, WithLines(Oil, Peas));

        using var saved = await PostDishAsync(client, id, [.. plate, ("shown", "erbsen"), ("food", "erbsen"), ("step", "save")]);
        Assert.Equal(["erbsen", "olivenöl", "spaghetti", "speck"], Assert.Single(Diary.For(ProfileStore.DefaultId)).Foods!.Select(f => f.Name).Order());

        static string WithLines(params string[] lines)
        {
            return GuessedDish.Replace("\"lines\": [", $"\"lines\": [{string.Join(", ", lines)}, ", StringComparison.Ordinal);
        }
    }

    private static Task<ImportJob> RatedAgainAsync(WebApplicationFactory<Program> app, HttpResponseMessage added) =>
        app.Services.GetRequiredService<IImportJobScheduler>()
            .WaitForCompletionAsync(Guid.Parse(added.Headers.Location!.OriginalString.Split("job=")[1]), CancellationToken.None);

    [Fact]
    public async Task LikelyFoodNoListKnows_IsNamedAsNotRated_OnlyThere()
    {
        await using var app = WithPhotos(new FakeRecipeImporter());
        using var client = PhotoClient(app);
        var drafts = app.Services.GetRequiredService<DraftStore>();
        var id = await GuessedAsync(drafts);
        await File.WriteAllTextAsync(Path.Combine(drafts.FolderOf(id), "dish.json"), GuessedDish.Replace(
            "\"canonical_name\": \"pfeffer\",", "\"canonical_name\": \"pfeffer\", \"unrated\": true,", StringComparison.Ordinal));

        var page = System.Net.WebUtility.HtmlDecode(await DishPageAsync(client, id));

        Assert.Contains("einschätzen: Pfeffer.", page, StringComparison.Ordinal);
        Assert.DoesNotContain("auch drin: Pfeffer", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EatingOut_SendsNoRecipes_AndWaitsOnTheReviewPage()
    {
        await using var app = WithPhotos(new FakeRecipeImporter());
        using var client = PhotoClient(app);
        var menuPage = await client.GetStringAsync(new Uri("/eating-out/menu", UriKind.Relative));
        Assert.Contains("Gericht fotografieren", menuPage, StringComparison.Ordinal);

        var resp = await UploadAsync(client, await TokenOfAsync(client), "teller.jpg", "image/jpeg", PlateEndpoints.FromEatingOut);

        var location = resp.Headers.Location!.OriginalString;
        Assert.Matches("^/diary/plate/[^?]+\\?from=eating-out&job=", location);
        var id = location["/diary/plate/".Length..].Split('?')[0];
        var sent = await File.ReadAllTextAsync(Path.Combine(app.Services.GetRequiredService<DraftStore>().FolderOf(id), "plate-candidates.json"));
        Assert.DoesNotContain("pasta", sent, StringComparison.Ordinal);
        Assert.Contains("\"de\"", sent, StringComparison.Ordinal);

        resp = await UploadAsync(client, await TokenOfAsync(client), "beleg.pdf", "application/pdf", PlateEndpoints.FromEatingOut);
        Assert.StartsWith("/eating-out/menu?", resp.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.Contains("Das geht nur mit einem Foto", await client.GetStringAsync(resp.Headers.Location), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("gone")]
    [InlineData("..%2Fdrafts")]
    public async Task UnknownPhoto_SaysThatItIsGone(string id)
    {
        await using var app = WithPhotos(new FakeRecipeImporter());
        using var client = PhotoClient(app);

        Assert.Contains("Foto nicht mehr da", await client.GetStringAsync(new Uri($"/diary/plate/{id}", UriKind.Relative)), StringComparison.Ordinal);
        var resp = await PostDishAsync(client, id, ("step", "save"));
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Empty(Diary.For(ProfileStore.DefaultId));
    }

    [Fact]
    public async Task PhotoWithoutFood_SaysSo_AndOffersAnotherPhoto()
    {
        await using var app = WithPhotos(new FakeRecipeImporter());
        using var client = PhotoClient(app);
        var drafts = app.Services.GetRequiredService<DraftStore>();
        var id = await GuessedAsync(drafts);
        File.Delete(Path.Combine(drafts.FolderOf(id), "dish.json"));

        var page = await DishPageAsync(client, id);

        Assert.Contains("kein Essen erkannt", page, StringComparison.Ordinal);
        Assert.Contains("type=\"file\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GuessedDish_OfAnotherPerson_IsNotReadable()
    {
        await using var app = WithPhotos(new FakeRecipeImporter());
        var drafts = app.Services.GetRequiredService<DraftStore>();
        var id = await GuessedAsync(drafts);

        Assert.Equal(ProfileStore.DefaultId, drafts.PlateOwner(id));
        Assert.NotNull(drafts.PlateDishOf(id, ProfileStore.DefaultId));
        Assert.Null(drafts.PlateDishOf(id, "robin"));
    }
}
