using System.IO.Compression;
using System.Net;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using System.Security.Claims;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Diary;
using DAOlicious.Web.Household;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DAOlicious.Web.Tests;

/// <summary>"Download everything": the household's files and every recipe, nothing that signs in.</summary>
public sealed class DataExportTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 18, 30, 0, TimeSpan.Zero);

    private readonly TestDataDir _dir = new("dao-export-");
    private readonly FakeRecipeQuery _query = new();

    public DataExportTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Zip_HoldsTheHouseholdFiles_ButNoSignInDataOrSharedLink()
    {
        File.WriteAllText(Path.Combine(_dir, "profiles.json"), """{"people":[]}""");
        File.WriteAllText(Path.Combine(_dir, "groups.json"), "[]");
        File.WriteAllText(Path.Combine(_dir, ShoppingListStore.FileName), """{"lines":[]}""");
        File.WriteAllText(Path.Combine(_dir, RecipeExtrasStore.FileName), "{}");
        File.WriteAllText(Path.Combine(_dir, AccountStore.FileName), """{"secret":true}""");
        File.WriteAllText(Path.Combine(_dir, ShoppingShareStore.FileName), """{"token":"abc"}""");
        File.WriteAllText(Path.Combine(_dir, History.HistoryStore.FileName), """[{"personId":"robin"}]""");

        var names = Entries(Export([]));

        Assert.Contains("profiles.json", names);
        Assert.Contains("groups.json", names);
        Assert.Contains(ShoppingListStore.FileName, names);
        Assert.Contains(RecipeExtrasStore.FileName, names);
        Assert.Contains(DataExport.RecipesEntry, names);
        Assert.Contains("export.json", names);
        Assert.DoesNotContain(AccountStore.FileName, names);
        Assert.DoesNotContain(ShoppingShareStore.FileName, names);
        Assert.DoesNotContain(History.HistoryStore.FileName, names); // whose meals were added when
        Assert.DoesNotContain(names, n => n.EndsWith(".db", StringComparison.Ordinal));
    }

    [Fact]
    public void MissingFiles_AreLeftOut_NotAnError()
    {
        var names = Entries(Export([]));

        Assert.Equal(["export.json", DataExport.RecipesEntry], names.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Recipes_AreReadable_RedOnesIncluded_TrashedOnesLeftOut()
    {
        Seed("b", "Shakshuka", Verdict.Red);
        Seed("a", "Apfelkuchen", Verdict.Green);
        Seed("weg", "Gelöscht", Verdict.Green);
        var extras = new Dictionary<string, RecipeExtras>(StringComparer.Ordinal)
        {
            ["weg"] = new("weg", DeletedAt: Now.AddDays(-1)),
            ["a"] = new("a", Favorite: true),
        };

        var recipes = DataExport.Recipes(_query, extras);

        Assert.Equal(["Apfelkuchen", "Shakshuka"], recipes.Select(r => r.Title));
        var cake = recipes[0];
        Assert.Equal("green", cake.Verdict);
        Assert.Equal(["200 g Mehl", "3 Äpfel"], cake.Ingredients);
        Assert.Equal(["Alles mischen.", "Backen."], cake.Instructions);
        Assert.Equal(4, cake.Servings);
        Assert.Equal("red", recipes[1].Verdict);
    }

    [Fact]
    public void Recipes_KeepTheOriginal_AndCarryOurVersionNextToIt()
    {
        Seed("a", "Apfelkuchen", Verdict.Green);
        Seed("b", "Brot", Verdict.Green);
        var withOurs = new OursQuery(_query, "a");

        var recipes = DataExport.Recipes(withOurs, new Dictionary<string, RecipeExtras>(StringComparer.Ordinal));

        var cake = recipes[0];
        Assert.Equal("Apfelkuchen", cake.Title);
        Assert.Equal(["200 g Mehl", "3 Äpfel"], cake.Ingredients);
        Assert.NotNull(cake.Ours);
        Assert.Equal("Unser Apfelkuchen", cake.Ours.Title);
        Assert.Equal(["200 g Dinkelmehl", "3 Äpfel"], cake.Ours.Ingredients);
        Assert.Null(recipes[1].Ours);
    }

    /// <summary>A reader that keeps an own version of one recipe, as <see cref="OwnVersionRecipeQuery"/> would.</summary>
    private sealed class OursQuery(IRecipeQuery inner, string ours) : RecipeQueryDecorator(inner)
    {
        public override RecipeDetail? GetById(string id, ContentLanguage? language = null) =>
            Inner.GetById(id, language) is { } original && id == ours
                ? original with
                {
                    Title = "Unser " + original.Title,
                    Ingredients = [original.Ingredients[0] with { RawText = "200 g Dinkelmehl" }, .. original.Ingredients.Skip(1)],
                    Own = new OwnVersionNote(1, 0),
                }
                : Inner.GetById(id, language);

        public override RecipeDetail? GetOriginal(string id, ContentLanguage? language = null) => Inner.GetById(id, language);
    }

    [Fact]
    public void RecipesJson_InTheZip_HasTheRecipes()
    {
        Seed("a", "Apfelkuchen", Verdict.Yellow);

        using var zip = new ZipArchive(new MemoryStream(Export([])), ZipArchiveMode.Read);
        using var stream = zip.GetEntry(DataExport.RecipesEntry)!.Open();
        using var doc = JsonDocument.Parse(stream);

        var recipe = Assert.Single(doc.RootElement.EnumerateArray());
        Assert.Equal("Apfelkuchen", recipe.GetProperty("title").GetString());
        Assert.Equal("yellow", recipe.GetProperty("verdict").GetString());
        Assert.Equal("https://example.org/a", recipe.GetProperty("sourceUrl").GetString());
    }

    [Fact]
    public async Task Download_IsAZip_AndThePrivacyPageLinksIt()
    {
        await using var factory = new ProfileTestFactory(_query, new ProfileStore(Path.Combine(_dir, "profiles.json")));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var response = await client.GetAsync(new Uri(DataExportEndpoints.Path, UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/zip", response.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("daolicious-", response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName, StringComparison.Ordinal);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Contains(DataExport.RecipesEntry, Entries(bytes));

        var html = await client.GetStringAsync(new Uri("/privacy", UriKind.Relative));
        Assert.Contains($"href=\"{DataExportEndpoints.Path}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Diary_OnlyTheVisibleEntries_NeverTheWholeFile()
    {
        var store = new DiaryStore(Path.Combine(_dir, DiaryStore.FileName));
        _ = store.Add(new DiaryEntry("", "kim", Now, DiaryKind.Meal, Title: "Kims Geheimnis"), Now);
        _ = store.Add(new DiaryEntry("", "robin", Now, DiaryKind.Complaint, Complaints: Complaints.Headache, Strength: 2), Now);
        PersonProfile[] people = [new("kim", "Kim", IntoleranceSettings.Default), new("robin", "Robin", IntoleranceSettings.Default)];
        var accounts = new AccountStore(Path.Combine(_dir, AccountStore.FileName), TimeProvider.System);
        Assert.True(accounts.TryCreate(new Account { Id = "a1", Name = "Kim", ProfileId = "kim", SecurityStamp = "s" }));
        Assert.True(accounts.TryCreate(new Account { Id = "a2", Name = "Robin", ProfileId = "robin", SecurityStamp = "s" }));
        var services = new ServiceCollection()
            .AddSingleton(accounts)
            .AddSingleton(new HouseholdRegistry(new HouseholdStores(HouseholdRegistry.HomeId, new HouseholdFolder(_dir), TimeProvider.System)))
            .AddHttpContextAccessor()
            .BuildServiceProvider();
        var asRobin = new DefaultHttpContext
        {
            RequestServices = services,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "a2")], "test")),
        };

        var visible = DiaryAccess.Visible(asRobin, people).SelectMany(p => store.For(p.Id)).ToList();
        var bytes = Export([], visible);

        using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        var entry = Assert.Single(zip.Entries, e => e.FullName == DiaryStore.FileName);
        using var reader = new StreamReader(entry.Open());
        var json = reader.ReadToEnd();
        Assert.Contains("robin", json, StringComparison.Ordinal);
        Assert.Contains("Headache", json, StringComparison.Ordinal);
        Assert.DoesNotContain("Kim", json, StringComparison.Ordinal);
        Assert.DoesNotContain(DiaryStore.FileName, Entries(Export([])));
    }

    [Fact]
    public void Reminders_BelongToADevice_AndStayWhereTheyAre()
    {
        File.WriteAllText(Path.Combine(_dir, Reminders.ReminderStore.FileName), "[]");

        Assert.DoesNotContain(Reminders.ReminderStore.FileName, Entries(Export([])));
        Assert.DoesNotContain(Reminders.ReminderStore.FileName, DataRestore.Restorable);
    }

    private byte[] Export(Dictionary<string, RecipeExtras> extras, IReadOnlyList<DiaryEntry>? diary = null)
    {
        var files = new HouseholdFiles("home", _dir, Path.Combine(_dir, "profiles.json"));
        using var output = new MemoryStream();
        _ = DataExport.Write(files, "test", _query, extras, output, Now, diary);
        return output.ToArray();
    }

    private static List<string> Entries(byte[] zipBytes)
    {
        using var zip = new ZipArchive(new MemoryStream(zipBytes), ZipArchiveMode.Read);
        return [.. zip.Entries.Select(e => e.FullName)];
    }

    private void Seed(string id, string title, Verdict verdict)
    {
        _query.Items.Add(new RecipeListItem(id, title, $"https://example.org/{id}", verdict, false, []));
        _query.Setup(id, new RecipeDetail(
            id, title, $"https://example.org/{id}", verdict, false,
            [new RecipeIngredientDto("200 g Mehl", "Mehl", 200, "g", "secondary"), new RecipeIngredientDto("3 Äpfel", "Apfel", 3, null, "primary")],
            [],
            ["Alles mischen.", "Backen."],
            Servings: 4));
    }
}
