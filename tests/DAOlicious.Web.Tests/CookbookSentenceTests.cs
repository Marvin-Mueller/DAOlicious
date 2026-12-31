using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Cookbooks;
using DAOlicious.Web.Household;
using DAOlicious.Web.Import;
using DAOlicious.Web.Planning;
using DAOlicious.Web.Profiles;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DAOlicious.Web.Tests;

/// <summary>One sentence fills in the whole cookbook (docs/features/printed-cookbook.md, "One sentence").</summary>
public sealed partial class CookbookSentenceTests : IDisposable
{
    private const string Working = "Dein Design entsteht";
    private const string Answer = """
        {"v":1,"name":"Lavendel","palette":"lavender","ornament":"none","lettering":"italic","title":"Für Oma","dedication":"Von uns","gift":true,"recipes":["suppe","fremd"],"cover":"suppe"}
        """;

    private readonly TestDataDir _dir = new("dao-cookbook-sentence-");
    private readonly FakeRecipeImporter _importer = new();
    private readonly FakeRecipeQuery _query = new();
    private readonly WebApplicationFactory<Program> _app = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly CookbookStore _books;
    private string _offered = "";
    private string _now = "";

    public CookbookSentenceTests()
    {
        var people = new ProfileStore(Path.Combine(_dir, "profiles.json"));
        _ = people.Save(ProfileStore.DefaultId, "Luca", IntoleranceSettings.Default);
        var extras = new RecipeExtrasStore(Path.Combine(_dir, "recipe-extras.json"));
        foreach (var (id, title, tag) in new[] { ("suppe", "Rahmsuppe", "vorspeise"), ("kuchen", "Kuchen", "dessert") })
        {
            AddRecipe(id, title, tag, "manual");
            extras.SetFavorite(id, true);
        }

        _books = new CookbookStore(new HouseholdFolder(_dir));
        _importer.OnExtract = folder =>
        {
            _offered = File.ReadAllText(Path.Combine(folder, "recipes.json"));
            _now = File.ReadAllText(Path.Combine(folder, "now.json"));
            File.WriteAllText(Path.Combine(folder, "design.json"), Answer);
        };
        _factory = _app.WithWebHostBuilder(b =>
        {
            _ = b.UseSetting("Daolicious:DbPath", Path.Combine(_dir, "recipes.db")).UseSetting("Daolicious:ProfilesPath", people.FilePath);
            _ = b.ConfigureServices(s =>
            {
                _ = s.RemoveAll<IRecipeQuery>().AddSingleton<IRecipeQuery>(_query);
                _ = s.RemoveAll<IRecipeImporter>().AddSingleton<IRecipeImporter>(_importer);
                _ = s.RemoveAll<DraftReading>().AddSingleton(new DraftReading(true));
            });
        });
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _app.Dispose();
        _dir.Dispose();
    }

    private void AddRecipe(string id, string title, string tag, string source)
    {
        _query.Items.Add(new RecipeListItem(id, title, source, Verdict.Green, false, [], ImagePath: $"/recipe-images/{id}.jpg", Tags: [tag]));
        _query.Setup(id, new RecipeDetail(id, title, source, Verdict.Green, false, [], [], ["Kochen."], ImagePath: $"/recipe-images/{id}.jpg", Tags: [tag]));
    }

    private static string Cover(string page)
    {
        var cover = page[page.IndexOf("data-testid=\"cookbook-cover\"", StringComparison.Ordinal)..];
        return cover[..cover.IndexOf("</section>", StringComparison.Ordinal)];
    }

    private async Task<string> SayAsync(params string[] sentence)
    {
        using var sent = await _client.PostFormAsync("/cookbook", CookbookEndpoints.DescribePath, sentence.Select(t => KeyValuePair.Create(MenuDesignEndpoints.TextField, t)));
        for (var i = 0; ; i++)
        {
            var page = WebUtility.HtmlDecode(await _client.GetStringAsync(sent.Headers.Location));
            if (i == 300 || !page.Contains(Working, StringComparison.Ordinal))
            {
                return page;
            }

            await Task.Delay(10);
        }
    }

    [Fact]
    public async Task ASentence_FillsInTheBook_AndOneTapTakesItBack()
    {
        _books.Change(b => b with { Title = "Alt", Dedication = "Für alle" });

        // An example that was tapped comes after the empty field.
        var page = await SayAsync("", "Für Oma, nur Suppen");
        var book = _books.Get();

        Assert.Equal(("Für Oma", "Von uns", true, "suppe"), (book.Title, book.Dedication, book.Gift, book.Cover));
        Assert.Equal(["kuchen"], book.LeftOut);
        Assert.Contains("menu-look--lavender menu-lettering--italic", page, StringComparison.Ordinal);
        Assert.Empty(new MenuDesignStore(new HouseholdFolder(_dir)).GetAll());

        using var undone = await _client.PostFormAsync("/cookbook", CookbookEndpoints.UndoPath, []);
        Assert.Equal(new Cookbook("Alt", "Für alle"), _books.Get());
    }

    /// <summary>What the forms of a page would send, untouched.</summary>
    private static List<KeyValuePair<string, string>> Fields(string page, string action)
    {
        var form = page[page.IndexOf($"action=\"{action}\"", StringComparison.Ordinal)..];
        form = form[..form.IndexOf("</form>", StringComparison.Ordinal)];
        return
        [
            .. InputTag().Matches(form).Select(m => m.Value)
                .Where(tag => !tag.Contains("__RequestVerificationToken", StringComparison.Ordinal) && (!CheckTag().IsMatch(tag) || CheckedTag().IsMatch(tag)))
                .Select(tag => KeyValuePair.Create(NameOf().Match(tag).Groups[1].Value, ValueOf().Match(tag).Groups[1].Value)),
        ];
    }

    [GeneratedRegex("<input [^>]*>")]
    private static partial Regex InputTag();

    [GeneratedRegex("type=\"(?:radio|checkbox)\"")]
    private static partial Regex CheckTag();

    [GeneratedRegex(" checked\\b")]
    private static partial Regex CheckedTag();

    [GeneratedRegex(" name=\"([^\"]*)\"")]
    private static partial Regex NameOf();

    [GeneratedRegex(" value=\"([^\"]*)\"")]
    private static partial Regex ValueOf();

    [Fact]
    public async Task AFieldChangedWhileTheSentenceIsAnswered_SavesOnlyItself()
    {
        _books.Change(b => b with { Title = "Alt" });
        var old = WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/cookbook", UriKind.Relative)));
        _ = await SayAsync("F\u00fcr Oma, nur Suppen");
        var answered = _books.Get();

        // The page still showed the old values when the field was left.
        var fields = Fields(old, CookbookEndpoints.SavePath);
        fields[fields.FindIndex(f => f.Key == "dedication")] = KeyValuePair.Create("dedication", "In Liebe");
        using var saved = await _client.PostFormAsync("/cookbook", CookbookEndpoints.SavePath, fields);
        Assert.Equivalent(answered with { Dedication = "In Liebe" }, _books.Get(), strict: true);
        Assert.True(_books.Get().Gift);

        // The same with the list of recipes: a tick that was not touched does not undo the choice.
        using var picked = await _client.PostFormAsync("/cookbook", CookbookEndpoints.RecipesPath, Fields(old, CookbookEndpoints.RecipesPath));
        Assert.Equal(["kuchen"], _books.Get().LeftOut);
        Assert.NotNull(_books.Get().Before);

        // Once the answer was seen, a change by hand ends the way back.
        var seen = Fields(WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/cookbook", UriKind.Relative))), CookbookEndpoints.SavePath);
        seen[seen.FindIndex(f => f.Key == "title")] = KeyValuePair.Create("title", "Omas Buch");
        using var again = await _client.PostFormAsync("/cookbook", CookbookEndpoints.SavePath, seen);
        Assert.Equal(("Omas Buch", true, null), (_books.Get().Title, _books.Get().Gift, _books.Get().Before));
        Assert.Equal(answered.Design, _books.Get().Design);
    }

    /// <summary>Two taps in a row: the second form still says that the page showed what it goes back to.</summary>
    [Theory]
    [InlineData("purpose", "own", "gift")]
    [InlineData("title", "Omas Buch", "")]
    [InlineData("design", "summer", "")]
    public async Task AChoiceTakenBackBeforeThePageAnswered_IsTheLastWord(string field, string first, string back)
    {
        _books.Change(b => b with { Gift = true });
        var before = _books.Get();
        var fields = Fields(WebUtility.HtmlDecode(await _client.GetStringAsync(new Uri("/cookbook", UriKind.Relative))), CookbookEndpoints.SavePath);
        var at = fields.FindIndex(f => f.Key == field);
        Assert.Equal(back, fields[at].Value);

        fields[at] = KeyValuePair.Create(field, first);
        using var changed = await _client.PostFormAsync("/cookbook", CookbookEndpoints.SavePath, fields);
        Assert.NotEqual(before with { Cover = null }, _books.Get() with { Cover = null });
        fields[at] = KeyValuePair.Create(field, back);
        using var taken = await _client.PostFormAsync("/cookbook", CookbookEndpoints.SavePath, fields);
        Assert.Equal(before with { Cover = null }, _books.Get() with { Cover = null });
    }

    [Fact]
    public async Task WhileItIsAnswered_EveryWayOnThePage_KeepsTheJob()
    {
        using var answer = new ManualResetEventSlim();
        _importer.OnExtract = _ => answer.Wait(TimeSpan.FromSeconds(30));
        using var sent = await _client.PostFormAsync("/cookbook", CookbookEndpoints.DescribePath, [KeyValuePair.Create(MenuDesignEndpoints.TextField, "Herbst")]);
        var address = sent.Headers.Location!.OriginalString;
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync(sent.Headers.Location));

        Assert.Contains($"{address}#cookbook-adjust\"", page, StringComparison.Ordinal);
        using var picked = await _client.PostFormAsync("/cookbook", CookbookEndpoints.RecipesPath, Fields(page, CookbookEndpoints.RecipesPath));
        Assert.Equal(address, picked.Headers.Location?.OriginalString);
        answer.Set();
    }

    [Fact]
    public async Task WhenTheRecipesCannotBeRead_NoSentenceIsUsedUp()
    {
        _query.Failure = new InvalidOperationException("no database");
        using var sent = await _client.PostFormAsync("/cookbook", CookbookEndpoints.DescribePath, [KeyValuePair.Create(MenuDesignEndpoints.TextField, "Herbst")]);

        Assert.Equal("/cookbook", sent.Headers.Location?.OriginalString);
        Assert.Empty(_offered);
    }

    [Fact]
    public async Task AChange_IsTold_HowTheBookLooks_AndWhatIsInIt()
    {
        _ = await SayAsync("Für Oma, nur Suppen");
        _ = await SayAsync("Weniger verspielt");

        using var now = JsonDocument.Parse(_now);
        Assert.Equal("lavender", now.RootElement.GetProperty("palette").GetString());
        Assert.Equal("Für Oma", now.RootElement.GetProperty("title").GetString());
        using var offered = JsonDocument.Parse(_offered);
        Assert.Equal(
            ["Rahmsuppe:True", "Kuchen:False"],
            offered.RootElement.GetProperty("recipes").EnumerateArray().Select(r => $"{r.GetProperty("title")}:{r.GetProperty("in")}"));
    }

    [Fact]
    public async Task WithoutAnAnswer_TheBookStays_AndThePageSaysSo()
    {
        _importer.OnExtract = null;
        _books.Change(b => b with { Title = "Alt" });

        Assert.Contains("Das hat nicht geklappt", await SayAsync("Herbst"), StringComparison.Ordinal);
        Assert.Equal(new Cookbook("Alt"), _books.Get());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AfterTodaysLastSentence_OnlyTheFieldIsGone(bool answered)
    {
        _books.Change(b => b with { Title = "Alt" });
        for (var i = 1; i < DraftStore.MaxDesignsPerDay; i++)
        {
            _ = await SayAsync("Herbst");
        }

        var before = _books.Get();
        _importer.OnExtract = answered ? _importer.OnExtract : null;
        var page = await SayAsync("Herbst");

        Assert.DoesNotContain(CookbookEndpoints.DescribePath, page, StringComparison.Ordinal);
        Assert.Contains("menu-designs", page, StringComparison.Ordinal);
        Assert.Equal(!answered, page.Contains("Das hat nicht geklappt. Morgen geht es weiter.", StringComparison.Ordinal));
        Assert.Contains(CookbookEndpoints.UndoPath, page, StringComparison.Ordinal);

        using var undone = await _client.PostFormAsync("/cookbook", CookbookEndpoints.UndoPath, []);
        Assert.Equal((answered ? before with { Before = null } : before.Before)?.Title, _books.Get().Title);
        Assert.Null(_books.Get().Before);
    }

    [Fact]
    public async Task AGiftThatMayNotPrintThePhoto_GetsADrawing_AndForUsThePhotoIsBack()
    {
        _query.Items.Clear();
        AddRecipe("suppe", "Rahmsuppe", "vorspeise", "https://example.org/suppe");
        AddRecipe("kuchen", "Kuchen", "dessert", "https://example.org/kuchen");

        var gift = await SayAsync("Für Oma, die Suppe vorne");
        Assert.Contains("img/menu/festive", Cover(gift), StringComparison.Ordinal);
        Assert.Contains("menu-look--lavender menu-lettering--italic", gift, StringComparison.Ordinal);

        _books.Change(b => b with { Gift = false });
        var ours = Cover(await _client.GetStringAsync(new Uri("/cookbook", UriKind.Relative)));
        Assert.Contains("/recipe-images/suppe.jpg", ours, StringComparison.Ordinal);
        Assert.DoesNotContain("img/menu/", ours, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, true, "plain")]
    [InlineData(null, false, "festive")]
    [InlineData("Weihnachten", false, "christmas")]
    public void WithoutAPhoto_TheCoverHasADrawing(string? title, bool photo, string expected) =>
        Assert.Equal(expected, new Cookbook(title).DesignFrom([], photo).Key);

    [Theory]
    [InlineData("Weihnachten", MenuOrnament.None, false, MenuOrnament.Fir)]
    [InlineData("Weihnachten", MenuOrnament.None, true, MenuOrnament.None)]
    [InlineData("Weihnachten", MenuOrnament.Stars, false, MenuOrnament.Stars)]
    public void AMadeDesign_WithoutADrawing_NeedsAPhoto(string title, MenuOrnament answer, bool photo, MenuOrnament expected)
    {
        var made = new MenuDesign(MenuDesignStore.IdOf(new string('a', 32)), MenuPalette.Rose, answer, Name: "Rosa");

        Assert.Equal(made with { Ornament = expected }, new Cookbook(title, Design: made.Key, Made: made).DesignFrom([], photo));
    }

    [Fact]
    public void WhatASentenceDoesNotMention_Stays()
    {
        var made = new MenuDesign(MenuDesignStore.IdOf(new string('a', 32)), MenuPalette.Rose, MenuOrnament.None, Name: "Rosa");
        var book = new Cookbook("Alt", "Für alle", Gift: true, LeftOut: ["a"], Cover: "b");

        var changed = book.Follow(new BookWish(null, null, false, [], null, ["a", "b"]), made);

        Assert.Equal(book with { Design = made.Key, Made = made, Before = book }, changed);
        Assert.Equal("Für alle", book.Follow(new BookWish("Alt", null, false, [], null, []), made).Dedication);
        Assert.Null(book.Follow(new BookWish("Neu", null, false, [], null, []), made).Dedication);
        // A dish named only for the cover joins what is in the book by now.
        Assert.Equal(["c"], (book with { LeftOut = ["a", "c"] }).Follow(new BookWish(null, null, false, [], "a", ["a", "b", "c"], "a"), made).LeftOut);
    }
}
