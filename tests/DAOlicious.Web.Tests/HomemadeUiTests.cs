using System.Net;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Import;
using DAOlicious.Web.Recipes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Homemade ingredients on the recipe page (ADR 0073, stage c): the sheet on the own recipe,
/// the quiet link on a linked line, "in …" in the "Why?" sheet, and the job a link starts.
/// </summary>
public sealed class HomemadeUiTests : ProfileHostTestBase
{
    private static readonly StoredHomemadeLink Stock = new("gemüsebouillon", "stock", "Unsere Gemüsebouillon");

    private void SetupSoupAndStock(params FlaggedIngredientDto[] soupFlags)
    {
        Query.Setup("soup", TestData.MakeDetail("soup", soupFlags.Length == 0 ? Verdict.Green : Verdict.Yellow) with
        {
            Title = "Kürbissuppe",
            Ingredients =
            [
                new("500 g Kürbis", "kürbis", 500, "g", "Defining"),
                new("100 ml Gemüsebouillon", "gemüsebouillon", 100, "ml", "Supporting"),
            ],
            Flags = soupFlags,
        });
        Query.Setup("stock", TestData.MakeDetail("stock", Verdict.Green) with
        {
            Title = "Unsere Gemüsebouillon",
            Ingredients = [new("2 Rüebli", "rüebli", 2, null, "Supporting")],
            Flags = [],
        });
    }

    private async Task<string> PageAsync(string id) =>
        WebUtility.HtmlDecode(await Client.GetStringAsync(new Uri($"/recipe/{id}", UriKind.Relative)));

    [Fact]
    public async Task LinkedLine_ShowsTheQuietLinkToTheOwnRecipe()
    {
        SetupSoupAndStock();
        Query.Links.Add(Stock);

        var html = await PageAsync("soup");

        Assert.Contains("data-testid=\"homemade-line\"", html, StringComparison.Ordinal);
        Assert.Contains("Selbst gemacht: Unsere Gemüsebouillon", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/recipe/stock\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithoutLink_TheLineStaysPlain()
    {
        SetupSoupAndStock();

        Assert.DoesNotContain("data-testid=\"homemade-line\"", await PageAsync("soup"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CarriedFlag_NamesTheOwnRecipeInWhy()
    {
        SetupSoupAndStock(new FlaggedIngredientDto("Tomate", "Supporting", "Avoid", [], false, "None", null, CanonicalName: "tomate", Via: "stock"));
        Query.Links.Add(Stock);

        var html = await PageAsync("soup");

        Assert.Contains("in Unsere Gemüsebouillon", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OwnRecipe_SheetOffersTheTitlesIngredient_AndListsItsLinks()
    {
        SetupSoupAndStock();

        var unlinked = await PageAsync("stock");
        Assert.Contains("data-testid=\"homemade-sheet\"", unlinked, StringComparison.Ordinal);
        Assert.DoesNotContain("Nicht mehr selbst gemacht", unlinked, StringComparison.Ordinal);

        Query.Links.Add(Stock);
        var linked = await PageAsync("stock");
        Assert.Contains("Nicht mehr selbst gemacht", linked, StringComparison.Ordinal);
        Assert.DoesNotContain("data-testid=\"homemade-line\"", linked, StringComparison.Ordinal);
    }

    [Fact]
    public void Suggest_TakesWholeWordsAndCompoundEnds_LongestFirst()
    {
        string[] names = ["gemüsebouillon", "bouillon", "ei", "pesto", "griechischer joghurt"];

        Assert.Equal(["gemüsebouillon", "bouillon"], HomemadeSheet.Suggest("Unsere Gemüsebouillon", names));
        Assert.Equal(["griechischer joghurt"], HomemadeSheet.Suggest("Griechischer Joghurt, selbst gemacht", names));
        Assert.Empty(HomemadeSheet.Suggest("Brei", names));
    }

    [Fact]
    public void Ingredient_TypedNameWins_UnsafeNamesAreRefused()
    {
        Assert.Equal("Pesto rosso", HomemadeEndpoints.Ingredient(Form(("ingredient", "pesto"), ("other", "  Pesto   rosso "))));
        Assert.Equal("pesto", HomemadeEndpoints.Ingredient(Form(("ingredient", "pesto"), ("other", ""))));
        Assert.Null(HomemadeEndpoints.Ingredient(Form(("other", "--db"))));
        Assert.Null(HomemadeEndpoints.Ingredient(Form(("other", new string('x', 61)))));
        Assert.Null(HomemadeEndpoints.Ingredient(Form()));
    }

    [Fact]
    public void Arguments_LinkAndUnlink_RejectOptionLikeValues()
    {
        Assert.Equal(["-m", "daolicious_ingest.homemade", "--db", "r.db", "link", "Gemüsebouillon", "stock"],
            PythonRecipeImporter.HomemadeArguments("r.db", null, " Gemüsebouillon ", "stock"));
        Assert.Equal(["-m", "daolicious_ingest.homemade", "--db", "r.db", "--household", "abcdefgh23", "unlink", "pesto"],
            PythonRecipeImporter.HomemadeArguments("r.db", "abcdefgh23", "pesto", null));
        Assert.Equal(["-m", "daolicious_ingest.homemade", "--db", "r.db", "--household", "abcdefgh23", "refresh"],
            PythonRecipeImporter.RefreshArguments("r.db", "abcdefgh23"));
        Assert.Null(PythonRecipeImporter.HomemadeArguments("r.db", null, "-x", "stock"));
        Assert.Null(PythonRecipeImporter.HomemadeArguments("r.db", null, "pesto", "--db"));
        Assert.Null(PythonRecipeImporter.HomemadeArguments("r.db", null, "  ", "stock"));
    }

    [Fact]
    public void Enqueue_KeepsOneJobPerIngredientAndRecipe()
    {
        var jobs = new ImportJobScheduler(TimeProvider.System);

        var first = jobs.EnqueueHomemade("gemüsebouillon", "stock");
        var again = jobs.EnqueueHomemade("gemüsebouillon", "stock");
        var unlink = jobs.EnqueueHomemade("gemüsebouillon", null);

        Assert.Equal(first.Id, again.Id);
        Assert.NotEqual(first.Id, unlink.Id);
        Assert.Equal((ImportJobKind.Homemade, "stock", "gemüsebouillon"), (first.Kind, first.RecipeId, first.Ingredient));
        Assert.Equal("Homemade.Job", ImportJob.TitleOf(ImportJobKind.Homemade)?.Key);
    }

    [Fact]
    public async Task OwnRecipeToTheTrash_UnlinksWhatItStandsFor()
    {
        SetupSoupAndStock();
        Query.Links.Add(Stock);
        var token = await TokenAsync("stock");

        try
        {
            _ = await PostAsync("/recipes/delete", token, ("recipeId", "stock"));
        }
        finally
        {
            Extras.SetDeleted("stock", null);
        }

        var job = Assert.Single(Jobs.Recent(10), j => j.Kind == ImportJobKind.Homemade);
        Assert.Equal("gemüsebouillon", job.Ingredient);
        Assert.Null(job.RecipeId);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public async Task OwnVersionDeleted_RatesTheRecipesMadeWithItAgain(bool hadOwnVersion, bool linked, bool expected)
    {
        SetupSoupAndStock();
        if (linked)
        {
            Query.Links.Add(Stock);
        }

        await using var host = Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddSingleton<IRecipeCommands>(new OwnVersionCommands(hadOwnVersion))));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var response = await client.PostFormAsync("/recipe/stock", OwnVersionEndpoints.DeletePath, [new("recipeId", "stock")]);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var jobs = host.Services.GetRequiredService<IImportJobScheduler>().Recent(10).Where(j => j.Kind == ImportJobKind.Homemade);
        Assert.Equal(expected ? [(null, null)] : [], jobs.Select(j => (j.Ingredient, j.HomemadeRecipe)));
    }

    private sealed class OwnVersionCommands(bool hadOwnVersion) : IRecipeCommands
    {
        public RecipeDeletion? Delete(string id) => null;

        public bool DeleteOwnVersion(string id) => hadOwnVersion;
    }

    [Fact]
    public async Task Refresh_JoinsOneStillWaiting_ButNotOneAlreadyRunning()
    {
        var jobs = new ImportJobScheduler(TimeProvider.System);
        var first = jobs.EnqueueHomemadeRefresh();
        Assert.Equal(first.Id, jobs.EnqueueHomemadeRefresh().Id);

        _ = jobs.MarkRunning(await jobs.DequeueAsync(CancellationToken.None));

        Assert.NotEqual(first.Id, jobs.EnqueueHomemadeRefresh().Id);
    }

    [Fact]
    public async Task Link_RecipeInTheTrash_StartsNoJob()
    {
        SetupSoupAndStock();
        var token = await TokenAsync("stock");
        Extras.SetDeleted("stock", DateTimeOffset.UtcNow);

        try
        {
            _ = await PostAsync(HomemadeEndpoints.LinkPath, token, ("recipeId", "stock"), ("ingredient", "gemüsebouillon"));
        }
        finally
        {
            Extras.SetDeleted("stock", null);
        }

        Assert.DoesNotContain(Jobs.Recent(10), j => j.Kind == ImportJobKind.Homemade);
    }

    [Fact]
    public async Task ChipLinkedElsewhere_NamesThatRecipeInTheChip()
    {
        SetupSoupAndStock();
        Query.Names.Add("gemüsebouillon");
        Query.Links.Add(new StoredHomemadeLink("gemüsebouillon", "soup", "Kürbissuppe"));

        var html = await PageAsync("stock");

        Assert.Contains("class=\"chip__so-far\">bisher Kürbissuppe<", html, StringComparison.Ordinal);
    }

    private static FlaggedIngredientDto StockFlag(SubstitutionDto? swap = null) =>
        new("Gem\u00FCsebouillon", "Supporting", "Avoid", [], false, "None", swap, CanonicalName: "gem\u00FCsebouillon");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FlaggedLine_OffersTheOwnRecipe_WithItsFitAndHowManyRecipesUseIt(bool withSubstitute)
    {
        SetupSoupAndStock(StockFlag(withSubstitute ? new SubstitutionDto("Bouillon ohne Hefeextrakt", "Any", "Acceptable", "") : null));
        Query.ByIngredient[StoredHomemadeLink.Key("gem\u00FCsebouillon")] = (["soup", "stew"], ["soup", "stock"]);

        var html = await PageAsync("soup");

        // The recipe being read never stands in for its own line.
        var group = Assert.Single(html.Split("data-testid=\"homemade-swap\"")[1..]);
        Assert.Contains("Unsere Gem\u00FCsebouillon", group, StringComparison.Ordinal);
        Assert.Contains("Kommt in 2 eurer Rezepte vor", group, StringComparison.Ordinal);
        Assert.Contains("verdict--ok", group, StringComparison.Ordinal);
        Assert.Contains("Bei uns immer selbst gemacht", group, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FlaggedLine_WithoutAnOwnRecipe_OffersNothing()
    {
        SetupSoupAndStock(StockFlag());

        Assert.DoesNotContain("data-testid=\"homemade-swap\"", await PageAsync("soup"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task FlaggedLine_DoesNotOfferARecipeThatContainsTheIngredient()
    {
        SetupSoupAndStock(StockFlag());
        Query.Setup("stock", TestData.MakeDetail("stock", Verdict.Green) with
        {
            Title = "Kr\u00E4uter-Gem\u00FCsebouillon",
            Ingredients = [new("1 l Gem\u00FCsebouillon", "Gem\u00FCsebouillon", 1, "l", "Defining")],
        });
        Query.ByIngredient[StoredHomemadeLink.Key("gem\u00FCsebouillon")] = (["soup", "stock"], ["stock"]);

        Assert.DoesNotContain("data-testid=\"homemade-swap\"", await PageAsync("soup"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task LinkFromTheSubstituteSheet_StaysOnTheRecipeBeingRead()
    {
        SetupSoupAndStock(StockFlag());
        var token = await TokenAsync("soup");

        using var response = await PostAsync(HomemadeEndpoints.LinkPath, token,
            ("recipeId", "stock"), ("ingredient", "gem\u00FCsebouillon"), ("from", "soup"));

        var job = Assert.Single(Jobs.Recent(10), j => j.Kind == ImportJobKind.Homemade);
        Assert.Equal("stock", job.RecipeId);
        Assert.EndsWith("/recipe/soup", (response.Headers.Location ?? response.RequestMessage!.RequestUri!).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void CarriedFlag_MarksTheLinkedLine_AndNoLineOfTheSameName()
    {
        var own = StockFlag() with { DisplayName = "K\u00FCrbis", CanonicalName = "k\u00FCrbis" };
        var carried = new FlaggedIngredientDto("Tomate", "Supporting", "Avoid", [], false, "None", null, CanonicalName: "tomate", Via: "stock");
        RecipeIngredientDto[] lines =
        [
            new("500 g K\u00FCrbis", "k\u00FCrbis", 500, "g", "Defining"),
            new("1 Tomate", "tomate", 1, null, "Supporting"),
        ];

        Assert.Equal([own, null], IngredientMarks.Match(lines, [own, carried]));
        Assert.Equal([carried], IngredientMarks.Carried([own, null], [own, carried], "stock"));
        Assert.Equal([carried], IngredientMarks.Carried([null, null], [carried], "stock"));
        Assert.Empty(IngredientMarks.Carried([own, null], [own, carried], "other"));
        // No line could be matched, so none is marked: a single dot would make the others look safe.
        Assert.Empty(IngredientMarks.Carried([null, null], [own, carried], "stock"));
    }

    [Fact]
    public async Task LineWithSeveralCarriedFlags_OpensEveryReason_BlockingFirst()
    {
        var celery = new FlaggedIngredientDto("Sellerie", "Supporting", "Avoid", [], false, "None", null, CanonicalName: "sellerie", Via: "stock");
        var tomato = celery with { DisplayName = "Tomate", Role = "Defining", CanonicalName = "tomate" };
        SetupSoupAndStock(celery, tomato);
        Query.Links.Add(Stock);

        var html = await PageAsync("soup");

        var line = Assert.Single(html.Split("<li class=\"ingredients__item ")[1..]).Split("</li>")[0];
        Assert.StartsWith("ingredients__item--stop", line, StringComparison.Ordinal);
        Assert.Contains("<sup class=\"print-only\">1, 2</sup>", line, StringComparison.Ordinal);
        Assert.Matches("popovertarget=\"why-1\"[^>]*><span class=\"[^\"]*ingredients__action--stop\">Tomate<", line);
        Assert.Matches("popovertarget=\"why-2\"[^>]*><span class=\"[^\"]*ingredients__action--warn\">Sellerie<", line);
        Assert.Contains("id=\"why-2\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Carried_CountsAFoodListedTwiceOnce_ByItsBlockingFlag()
    {
        var garnish = new FlaggedIngredientDto("Rahm", "Supporting", "WellTolerated", [], false, "High", null, CanonicalName: "rahm", Via: "stock");
        var defining = garnish with { Role = "Defining" };
        var ownCream = garnish with { Via = null };
        FlaggedIngredientDto[] flags = [garnish, defining, ownCream];

        var carried = IngredientMarks.Carried([ownCream, null], flags, "stock");

        Assert.Equal([defining], carried);
        // Neither twin is left over, and cream in this recipe is a reason of its own.
        Assert.Equal([ownCream], IngredientMarks.Unmarked([null, null], flags, carried));
    }

    [Fact]
    public void ACarriedFoodListedTwice_SpeaksThroughTheFlagWithoutASubstitute_AlsoOffItsLine()
    {
        var swapped = new FlaggedIngredientDto("Rahm", "Supporting", "WellTolerated", [], false, "High",
            new SubstitutionDto("Laktosefreier Rahm", "Any", "Good", ""), CanonicalName: "rahm", Via: "stock");
        var open = swapped with { SuggestedSubstitution = null };
        var elsewhere = swapped with { Via = "sauce" };
        FlaggedIngredientDto[] flags = [swapped, elsewhere, open];

        Assert.Equal([open], IngredientMarks.Carried([null], flags, "stock"));
        // Cream from another own recipe is a reason of its own.
        Assert.Equal([elsewhere, open], IngredientMarks.Unmarked([null], flags));
    }

    [Fact]
    public async Task CookingMode_NamesACarriedFoodListedTwiceOnce()
    {
        var celery = new FlaggedIngredientDto("Sellerie", "Supporting", "Avoid", [], false, "None", null, CanonicalName: "sellerie", Via: "stock");
        SetupSoupAndStock(celery, celery with { Grams = 5 });
        Query.Links.Add(Stock);

        var html = await PageAsync("soup/cook");

        var watch = html[html.IndexOf("cook-step__watch", StringComparison.Ordinal)..];
        _ = Assert.Single(watch[..watch.IndexOf("</ul>", StringComparison.Ordinal)].Split("<li").Skip(1));
    }

    [Fact]
    public async Task HomemadeLine_KeepsItsReason_WhenItsOwnRecipeContainsAFoodOfTheSameName()
    {
        // A homemade yoghurt is started with yoghurt: the substitute belongs into that recipe.
        SetupSoupAndStock(StockFlag(new SubstitutionDto("Bouillon ohne Hefeextrakt", "Any", "Acceptable", "")) with { Via = "stock" });
        Query.Links.Add(Stock);

        var html = await PageAsync("soup");

        var line = html.Split("<li class=\"ingredients__item").Single(l => l.Contains("data-testid=\"homemade-line\"", StringComparison.Ordinal));
        Assert.StartsWith(" ingredients__item--warn", line, StringComparison.Ordinal);
        Assert.Contains("popovertarget=\"why-1\"", line, StringComparison.Ordinal);
        Assert.DoesNotContain("ingredients__item--adapted", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HomemadeLine_IsNotTakenOutOfAPortion_AndKeepsItsReasonsAndLink(bool picked)
    {
        // Only one of two people avoids lactose, and the line goes in late: a bought ingredient would split here.
        _ = People.Save(People.GetAll()[0].Id, "Alex", new IntoleranceSettings(false, false, true));
        var swap = new SubstitutionDto("Hafercreme", "Any", "Acceptable", "", Remaining: new LoadDto("WellTolerated", false, "None", [], []));
        var stock = new FlaggedIngredientDto("Gemüsebouillon", "Supporting", "WellTolerated", [], false, "High", swap,
            Contains: ["Milk"], Alternatives: [swap], CanonicalName: "gemüsebouillon", Via: "stock");
        SetupSoupAndStock(stock, stock with { DisplayName = "Rahm", CanonicalName = "rahm" });
        var soup = Query.GetById("soup")!;
        Query.Setup("soup", soup with
        {
            Ingredients = [soup.Ingredients[0], soup.Ingredients[1] with { Split = new SplitPoint(1, SplitKind.Pot) }],
            SplitPicks = picked ? ["gemüsebouillon"] : null,
        });
        Query.Links.Add(Stock);

        var html = await PageAsync("soup");

        Assert.DoesNotContain("data-split-offer", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-split-line", html, StringComparison.Ordinal);
        var line = html.Split("<li class=\"ingredients__item").Single(l => l.Contains("data-testid=\"homemade-line\"", StringComparison.Ordinal));
        Assert.Contains("popovertarget=\"why-1\"", line, StringComparison.Ordinal);
        Assert.Contains("popovertarget=\"why-2\"", line, StringComparison.Ordinal);
        Assert.Contains("href=\"/recipe/stock\"", line, StringComparison.Ordinal);
    }

    [Fact]
    public void Unmarked_SkipsTheSecondFlagOfADoubledIngredient_AndListsCarriedOnes()
    {
        var first = StockFlag() with { DisplayName = "Quark", CanonicalName = "quark" };
        var second = first with { Role = "Garnish" };
        var carried = first with { Via = "stock" };
        RecipeIngredientDto[] lines =
        [
            new("200 g Quark", "quark", 200, "g", "Supporting"),
            new("100 g Quark", "quark", 100, "g", "Garnish"),
        ];
        FlaggedIngredientDto[] flags = [first, second, carried];

        Assert.Equal([carried], IngredientMarks.Unmarked(IngredientMarks.Match(lines, flags), flags));
        Assert.Equal(flags, IngredientMarks.Unmarked([null, null], flags));
    }

    [Fact]
    public async Task ImportPage_ListsALinkButNotTheRefreshAfterASave()
    {
        _ = ((ImportJobScheduler)Jobs).EnqueueHomemadeRefresh(null);
        Assert.DoesNotContain("Selbst gemacht festlegen", await ImportPageAsync(), StringComparison.Ordinal);

        _ = Jobs.EnqueueHomemade("gem\u00FCsebouillon", "stock");
        Assert.Contains("Selbst gemacht festlegen", await ImportPageAsync(), StringComparison.Ordinal);
    }

    private async Task<string> ImportPageAsync() =>
        WebUtility.HtmlDecode(await Client.GetStringAsync(new Uri("/import", UriKind.Relative)));

    [Fact]
    public async Task LinkedLineWithAProblemInside_GetsItsDotAndReason()
    {
        SetupSoupAndStock(new FlaggedIngredientDto("Tomate", "Supporting", "Avoid", [], false, "None", null, CanonicalName: "tomate", Via: "stock"));
        Query.Links.Add(Stock);

        var html = await PageAsync("soup");

        var line = html.Split("<li class=\"ingredients__item").Single(l => l.Contains("data-testid=\"homemade-line\"", StringComparison.Ordinal));
        Assert.StartsWith(" ingredients__item--warn", line, StringComparison.Ordinal);
        // The chip only asks "Warum?" (the fix sits in the own recipe), so paper leaves it out (css/print.css).
        Assert.Contains("ingredients__action--ask", line, StringComparison.Ordinal);
        Assert.Contains("popovertarget=\"why-1\"", line, StringComparison.Ordinal);
    }

    /// <summary>
    /// The household's extras; the test host keeps them in the shared data folder, so a recipe
    /// put in the trash here is taken out again for the other tests.
    /// </summary>
    private RecipeExtrasStore Extras => Factory.Services.GetRequiredService<RecipeExtrasStore>();

    private IImportJobScheduler Jobs => Factory.Services.GetRequiredService<IImportJobScheduler>();

    private async Task<string> TokenAsync(string id) =>
        await Client.TokenAsync($"/recipe/{id}");

    private async Task<HttpResponseMessage> PostAsync(string url, string token, params (string Key, string Value)[] fields)
    {
        using var form = new FormUrlEncodedContent(
            [new(PageForm.TokenField, token), .. fields.Select(f => new KeyValuePair<string, string>(f.Key, f.Value))]);
        return await Client.PostAsync(new Uri(url, UriKind.Relative), form);
    }

    private static FormCollection Form(params (string Key, string Value)[] fields) =>
        new(fields.ToDictionary(f => f.Key, f => new StringValues(f.Value)));
}
