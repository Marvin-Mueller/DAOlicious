using System.IO.Compression;
using System.Net;
using System.Text.Json;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Accounts;
using DAOlicious.Web.Operations;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using DAOlicious.Web.Shopping;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>"Download everything": the household's files and every recipe, nothing that signs in.</summary>
public sealed class DataExportTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 18, 30, 0, TimeSpan.Zero);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dao-export-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRecipeQuery _query = new();

    public DataExportTests()
    {
        _ = Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Zip_HoldsTheHouseholdFiles_ButNoSignInDataOrSharedLink()
    {
        File.WriteAllText(Path.Combine(_dir, "profiles.json"), """{"people":[]}""");
        File.WriteAllText(Path.Combine(_dir, "groups.json"), "[]");
        File.WriteAllText(Path.Combine(_dir, ShoppingListStore.FileName), """{"lines":[]}""");
        File.WriteAllText(Path.Combine(_dir, RecipeExtrasStore.FileName), "{}");
        File.WriteAllText(Path.Combine(_dir, AccountStore.FileName), """{"secret":true}""");
        File.WriteAllText(Path.Combine(_dir, ShoppingShareStore.FileName), """{"token":"abc"}""");

        var names = Entries(Export([]));

        Assert.Contains("profiles.json", names);
        Assert.Contains("groups.json", names);
        Assert.Contains(ShoppingListStore.FileName, names);
        Assert.Contains(RecipeExtrasStore.FileName, names);
        Assert.Contains(DataExport.RecipesEntry, names);
        Assert.Contains("export.json", names);
        Assert.DoesNotContain(AccountStore.FileName, names);
        Assert.DoesNotContain(ShoppingShareStore.FileName, names);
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

        var html = await client.GetStringAsync(new Uri("/datenschutz", UriKind.Relative));
        Assert.Contains($"href=\"{DataExportEndpoints.Path}\"", html, StringComparison.Ordinal);
    }

    private byte[] Export(Dictionary<string, RecipeExtras> extras)
    {
        var paths = new OpsPaths(
            Path.Combine(_dir, "recipes.db"), Path.Combine(_dir, "profiles.json"), Path.Combine(_dir, "groups.json"),
            Path.Combine(_dir, "recipe-images"), "test", Now);
        using var output = new MemoryStream();
        _ = DataExport.Write(paths, _query, extras, output, Now);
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
