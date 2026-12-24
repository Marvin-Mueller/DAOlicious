using System.Net;
using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Appearance;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Plain language (docs/plans/display-settings.md, point 4): the device switch, the ".Plain"
/// lookup with fallback, and the plain set that must exist in every complete language.
/// </summary>
public sealed partial class PlainLanguageTests : IDisposable
{
    /// <summary>
    /// The texts that decide what is safe to eat, plus the recipe list's empty states. Each needs
    /// a plain version; extending the set means adding the key here and its ".Plain" in every complete language.
    /// </summary>
    private static readonly string[] PlainKeys =
    [
        "About.Disclaimer", "About.Text",
        "Home.Empty.Text", "Home.NoneTolerated.Text", "Home.NotFound.TextTolerated",
        "Verdict.Green.Explanation", "Verdict.Green.Own", "Verdict.Green.Small",
        "Verdict.Yellow.Explanation", "Verdict.Red.Explanation", "Verdict.Uncertain.Explanation",
        "Why.Contains", "Why.Content.Amines", "Why.DaoInhibitor", "Why.Defining", "Why.Fallback", "Why.Fodmap",
        "Why.FreshOnly", "Why.Gap.Allergens", "Why.Gap.Histamine", "Why.Gap.Unknown", "Why.Garnish", "Why.Gut", "Why.ListedAvoid", "Why.ListedUncertain",
        "Why.ListedUncertainFresh", "Why.MayContain", "Why.Partial", "Why.Personal", "Why.Releases",
        "Why.Salicylates", "Why.SmallAmount", "Why.Sparingly", "Why.Tolerated", "Why.ToleratedUpTo",
        // Substitutes: the sheet, the short actions next to a line and the step notes (cooking mode too).
        "Adapted.StepRatio", "Swap.ReplaceWith", "Swap.Sheet.Title", "Swap.Sheet.Amount.Same", "Swap.Sheet.Amount.Half", "Swap.Sheet.Amount.Double", "Swap.Sheet.Amount.Third", "Swap.Sheet.Amount.Times",
        "Swap.Sheet.Use", "Swap.Sheet.Use.Any", "Swap.Sheet.Taste.Equivalent", "Swap.Sheet.Taste.Acceptable",
        "Swap.Sheet.Brings", "Swap.Sheet.Brings.Nothing", "Swap.Sheet.LabelCheck",
        "Why.Short.Label", "Why.Short.Omit", "Why.Short.Sparingly",
    ];

    public static TheoryData<string> PlainSet() => [.. PlainKeys];

    private static readonly UiLanguage[] Written = [.. UiLanguage.All.Where(l => l.MustBeComplete)];

    private readonly TestDataDir _dir = new("dao-plain-");
    private readonly ProfileTestFactory _factory;
    private readonly HttpClient _client;

    public PlainLanguageTests()
    {
        _factory = new ProfileTestFactory(new FakeRecipeQuery(), new ProfileStore(Path.Combine(_dir, "profiles.json")));
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _dir.Dispose();
    }

    [Theory]
    [MemberData(nameof(PlainSet))]
    public void EveryKeyOfThePlainSet_HasAPlainVersion_WithTheSamePlaceholders(string key)
    {
        foreach (var lang in Written)
        {
            var file = TextCatalog.ReadFile(lang);
            Assert.True(file.ContainsKey(key), $"{lang.Code}: {key}");
            Assert.True(file.TryGetValue(key + TextCatalog.PlainSuffix, out var plain), $"{lang.Code}: {key}.Plain missing");
            Assert.Equal(Placeholders(file[key]), Placeholders(plain));
        }
    }

    [Fact]
    public void EveryPlainKey_BelongsToThePlainSet()
    {
        var outside = TextCatalog.ReadFile(UiLanguage.German).Keys
            .Where(k => k.EndsWith(TextCatalog.PlainSuffix, StringComparison.Ordinal))
            .Select(k => k[..^TextCatalog.PlainSuffix.Length])
            .Except(PlainKeys, StringComparer.Ordinal);

        Assert.Empty(outside);
    }

    [Fact]
    public void Disclaimer_StaysNoMedicalPromise_InPlainLanguage()
    {
        Assert.Contains("kein medizinisches Versprechen", Texts.For(UiLanguage.German, plain: true)["About.Disclaimer"], StringComparison.Ordinal);
        Assert.Contains("no medical promise", Texts.For(UiLanguage.English, plain: true)["About.Disclaimer"], StringComparison.Ordinal);
        Assert.Contains("promesa médica", Texts.For(UiLanguage.Spanish, plain: true)["About.Disclaimer"], StringComparison.Ordinal);
    }

    [Fact]
    public void Plain_PrefersThePlainVersion_AndFallsBackToTheNormalText()
    {
        var plain = Texts.For(UiLanguage.German, plain: true);
        var normal = Texts.For(UiLanguage.German);

        Assert.Equal("Eine wichtige Zutat passt nicht. Es gibt keinen Ersatz dafür. Oder es fehlen drei Zutaten oder mehr.", plain["Verdict.Red.Explanation"]);
        Assert.Equal("Eine tragende Zutat passt nicht und lässt sich nicht ersetzen, oder ohne drei oder mehr Zutaten schmeckt es zu anders.", normal["Verdict.Red.Explanation"]);
        Assert.Equal(normal["Verdict.Red"], plain["Verdict.Red"]); // labels stay the app's fixed terms
        Assert.Equal(normal["Theme.Title"], plain["Theme.Title"]);
    }

    [Fact]
    public void Dialects_HaveTheirOwnPlainLanguage()
    {
        var zurich = Texts.For(UiLanguage.Zurich, plain: true);
        var bern = Texts.For(UiLanguage.Bern, plain: true);

        Assert.Equal("Das isch kei medizinischs Verspräche. «Passt» heisst: laut Lischte verträglich. Wie vill du vertreisch, testisch du sälber.", zurich["About.Disclaimer"]);
        Assert.Equal("La's wäg", bern["Why.Short.Omit"]);
        Assert.Equal("Passt nöd", zurich["Verdict.Red"]);
    }

    [Fact]
    public void Reason_InPlainLanguage_StillNamesEveryCause()
    {
        var flag = new FlaggedIngredientDto("Tomate", "defining", "Avoid", ["HighHistamineContent", "HistamineLiberator"], false, "None", null);

        var text = Texts.For(UiLanguage.German, plain: true).Reason(flag, new Concerns(true, false, FoodTraits.None, FoodTraits.None));

        Assert.Equal("Hat Histamin drin und lässt den Körper Histamin freisetzen.", text);
    }

    [Fact]
    public void Substitute_InPlainLanguage_SaysWhatToDo()
    {
        var sub = new SubstitutionDto("Mandeldrink", "Any", "Acceptable", "", Ratio: 1.5);
        var plain = Texts.For(UiLanguage.German, plain: true);
        var normal = Texts.For(UiLanguage.German);

        Assert.Equal("nimm 1,5-mal so viel", plain.Amount(sub));
        Assert.Equal("1,5-mal so viel", normal.Amount(sub));
        Assert.Equal("alles", plain.Use(sub));
        Assert.Equal("schmeckt fast gleich", plain.Taste(sub));
        Assert.Equal("Nimm Mandeldrink statt Milch", plain["Swap.Sheet.Title", sub.ToDisplay, "Milch"]);
    }

    private static readonly SubstitutionDto WithPlainNote = new("Laktosefreie Sahne", "Any", "Equivalent", "Weiße Sahne, identisch.", NoteNames: new Dictionary<string, string>
    {
        ["en"] = "Identical.",
        ["es"] = "Idéntica.",
        ["de.Plain"] = "Weiße Sahne. Schmeckt genauso.",
        ["en.Plain"] = "Tastes just the same.",
    });

    [Theory]
    [InlineData("de", true, "Weiße Sahne. Schmeckt genauso.")]
    [InlineData("de", false, "Weiße Sahne, identisch.")]
    [InlineData("de-CH", true, "Weisse Sahne. Schmeckt genauso.")]
    [InlineData("gsw-zh", true, "Weisse Sahne. Schmeckt genauso.")]
    [InlineData("en", true, "Tastes just the same.")]
    [InlineData("en", false, "Identical.")]
    [InlineData("es", true, "Idéntica.")] // no plain version: the normal Spanish note, never the German plain one
    public void SubstituteNote_FollowsLanguageAndPlainSetting(string code, bool plain, string expected)
    {
        var language = UiLanguage.All.Single(l => l.Code == code);
        var flag = new FlaggedIngredientDto("Sahne", "Supporting", "WellTolerated", [], false, "High", WithPlainNote);

        var shown = RecipeTranslations.Localize(flag, language.Content).SuggestedSubstitution!;

        Assert.Equal(expected, Texts.For(language, plain).Note(shown));
    }

    [Fact]
    public void SubstituteNote_OfARecipeInItsOriginal_StaysGerman() =>
        Assert.Equal("Weiße Sahne. Schmeckt genauso.", Texts.For(UiLanguage.English, plain: true).Note(WithPlainNote));

    [Fact]
    public void SubstituteNote_WithoutTranslations_IsTheStoredOne() =>
        Assert.Equal("Notiz", Texts.For(UiLanguage.German, plain: true).Note(new SubstitutionDto("X", "Any", "Equivalent", "Notiz")));

    [Theory]
    [InlineData("an", true)]
    [InlineData("ON", true)]
    [InlineData("aus", false)]
    [InlineData(null, false)]
    [InlineData("\"><script>", false)]
    public void Parse_OnlyOnValuesSwitchItOn(string? value, bool expected) =>
        Assert.Equal(expected, PlainLanguagePreference.Parse(value));

    [Fact]
    public async Task Choose_On_SetsCookie_AndRedirectsBack()
    {
        var resp = await _client.GetAsync(new Uri("/appearance?plain=an&returnUrl=%2Fprofile", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/profile", resp.Headers.Location?.OriginalString);
        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{PlainLanguagePreference.CookieName}=an", cookie, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Choose_Off_DeletesCookie()
    {
        var resp = await _client.GetAsync(new Uri("/appearance?plain=aus", UriKind.Relative));

        var cookie = Assert.Single(resp.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{PlainLanguagePreference.CookieName}=", cookie, StringComparison.Ordinal);
        Assert.Contains("expires=Thu, 01 Jan 1970", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Settings_WithCookie_ShowPlainTexts_AndMarkTheChoice()
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/profile");
        req.Headers.Add("Cookie", $"{PlainLanguagePreference.CookieName}=an");

        var html = await (await _client.SendAsync(req)).Content.ReadAsStringAsync();

        Assert.Contains("Wir prüfen jede Zutat. Dabei schauen wir", html, StringComparison.Ordinal);
        Assert.Contains("plain=an&amp;returnUrl=%2Fprofile%3Fsheet%3Ddarstellung\" class=\"segmented__item\" aria-current=\"page\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Settings_WithoutCookie_ShowNormalTexts()
    {
        var html = await (await _client.GetAsync(new Uri("/profile", UriKind.Relative))).Content.ReadAsStringAsync();

        Assert.Contains("Wir prüfen jede Zutat auf Histamin", html, StringComparison.Ordinal);
        Assert.Contains("plain=aus&amp;returnUrl=%2Fprofile%3Fsheet%3Ddarstellung\" class=\"segmented__item\" aria-current=\"page\"", html, StringComparison.Ordinal);
    }

    private static string[] Placeholders(string text) =>
        [.. PlaceholderRegex().Matches(text).Select(m => m.Value).Distinct().Order(StringComparer.Ordinal)];

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex PlaceholderRegex();
}
