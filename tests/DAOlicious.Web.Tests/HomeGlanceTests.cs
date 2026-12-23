using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Widgets;

namespace DAOlicious.Web.Tests;

/// <summary>What the native app's home screen widgets show (docs/plans/native-app.md, 18e-3 and 18e-3b).</summary>
public sealed partial class HomeGlanceTests
{
    private static readonly DateOnly Today = new(2026, 12, 22);
    private static readonly Texts German = Texts.For(UiLanguage.German);

    private static readonly PersonProfile Kim = new("p-kim", "Kim", new IntoleranceSettings(HistamineActive: true, LactoseActive: false, AssumeFresh: true));
    private static readonly PersonProfile Luca = new("p-luca", "Luca", new IntoleranceSettings(HistamineActive: false, LactoseActive: false, AssumeFresh: true));

    private static readonly RecipeDetail Shakshuka = Recipe("r 1", "Shakshuka",
        new FlaggedIngredientDto("Tomate", "Defining", "Avoid", [], FreshnessDependent: false, "None", null, CanonicalName: "tomate"));

    [Fact]
    public void EachDish_IsRatedForItsOwnParty()
    {
        var glance = Glance([Meal("1", Today, MealSlot.Dinner, "p-kim"), Meal("2", Today, MealSlot.Lunch, "p-luca")], []);

        Assert.Equal(
            [
                new GlanceDish(Today, "Mittagessen", "Shakshuka", "ok", "Passt", "Luca", "/recipe/r%201"),
                new GlanceDish(Today, "Abendessen", "Shakshuka", "stop", "Passt nicht", "Kim", "/recipe/r%201"),
            ],
            glance.On(Today));
    }

    [Fact]
    public void AVerdict_SaysForWhom_UnlessOnlyOnePersonEatsHere()
    {
        PlannedMeal[] plan = [Meal("1", Today, MealSlot.Dinner, PartySelection.AllKey)];

        var alone = HomeGlance.Of(plan, [], Today, eaters: 1, key => PartySelection.Resolve(key, null, [Kim], []), _ => Shakshuka, German);

        Assert.Null(Assert.Single(alone.Dishes).Party);
        Assert.Equal(German["Audience.Everyone"], Assert.Single(Glance(plan, []).Dishes).Party);
    }

    [Fact]
    public void AGuestsVerdict_DoesNotReadAsTheOnlyResidentsOwn()
    {
        var guest = Luca with { Guest = new GuestVisit("invite", Today) };
        PlannedMeal[] plan = [Meal("1", Today, MealSlot.Lunch, guest.Id), Meal("2", Today, MealSlot.Dinner, $"{Kim.Id},{guest.Id}")];

        var glance = HomeGlance.Of(plan, [], Today, eaters: 2, key => PartySelection.Resolve(key, null, [Kim, guest], []), _ => Shakshuka, German);

        Assert.Equal([("Passt", "Luca"), ("Passt nicht", "Kim und Luca")], glance.Dishes.Select(dish => (dish.Verdict, dish.Party)));
    }

    [Fact]
    public void ALineSomebodyDoesNotTolerate_SaysSo()
    {
        var glance = Glance([], [Line("Tomaten", ShoppingDepartments.Other) with { NoSubstituteKnown = true, ForPeople = ["Kim"] }]);

        var warning = Assert.Single(glance.Lines).Warning;
        Assert.Contains("kein Ersatz bekannt", warning, StringComparison.Ordinal);
        Assert.Contains("Kim", warning, StringComparison.Ordinal);
    }

    [Fact]
    public void SignedOut_IsWritten_AndIsNotTheSameAsNothing()
    {
        Assert.True(HomeGlance.Read(HomeGlance.ForNobody.Write())!.SignedOut);
        Assert.False(HomeGlance.Read(Glance([], []).Write())!.SignedOut);
    }

    [Fact]
    public void ANewDay_ShowsItsOwnDishes_WithoutTheApp()
    {
        var glance = Glance(
            [
                Meal("0", Today.AddDays(-1), MealSlot.Dinner),
                Meal("1", Today.AddDays(1), MealSlot.Dinner),
                Meal("2", Today.AddDays(6), MealSlot.Dinner),
                Meal("3", Today.AddDays(7), MealSlot.Dinner),
            ],
            []);

        Assert.Empty(glance.On(Today));
        _ = Assert.Single(glance.On(Today.AddDays(1)));
        Assert.Equal([Today.AddDays(1), Today.AddDays(6)], glance.Dishes.Select(dish => dish.Day));
    }

    [Fact]
    public void AfterAWeekWithoutTheApp_TheDayIsUnknown_NotEmpty()
    {
        var read = HomeGlance.Read(Glance([], []).Write())!;

        Assert.True(read.Knows(Today.AddDays(6)));
        Assert.False(read.Knows(Today.AddDays(7)));
        Assert.True(HomeGlance.ForNobody.Knows(Today.AddDays(7)));
    }

    [Fact]
    public void ARecipeThatIsGone_KeepsItsTitle_AndGetsNoVerdict()
    {
        var glance = Glance([Meal("1", Today, MealSlot.Dinner) with { RecipeId = "gone", RecipeTitle = "Risotto" }], []);

        Assert.Equal(new GlanceDish(Today, "Abendessen", "Risotto", Tone: null, Verdict: null, "Luca", "/week"), Assert.Single(glance.Dishes));
    }

    [Fact]
    public void OnlyOpenLines_AreShown_InTheListsOrder()
    {
        ShoppingLine[] list =
        [
            Line("Reis", ShoppingDepartments.Other), Line("Milch", ShoppingDepartments.Other, done: true),
            Line("Zucchini", ShoppingDepartments.Order[0]),
        ];

        var glance = Glance([], list);

        Assert.Equal([new GlanceLine("Zucchini", "2", null), new GlanceLine("Reis", "2", null)], glance.Lines);
        Assert.Equal(2, glance.Open);
        Assert.False(glance.Bought);
    }

    [Fact]
    public void ALongList_CountsWhatItLeavesOut()
    {
        var glance = Glance([], [.. Enumerable.Range(1, 45).Select(i => Line($"Zutat {i}", ShoppingDepartments.Other))]);

        Assert.Equal(30, glance.Lines.Count);
        Assert.Equal(45, glance.Open);
    }

    [Fact]
    public void EverythingTickedOff_IsNotAnEmptyList()
    {
        Assert.True(Glance([], [Line("Milch", ShoppingDepartments.Other, done: true)]).Bought);
        Assert.False(Glance([], []).Bought);
    }

    [Fact]
    public void WhatWasWritten_IsReadAgain()
    {
        var glance = Glance([Meal("1", Today, MealSlot.Dinner)], [Line("Reis", ShoppingDepartments.Other)]);

        var read = HomeGlance.Read(glance.Write());

        Assert.NotNull(read);
        Assert.Equal(glance.Dishes, read.Dishes);
        Assert.Equal(glance.Lines, read.Lines);
        Assert.Equal(glance.Open, read.Open);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{\"dishes\":[]}")]
    public void NothingReadable_IsNoGlance(string json) => Assert.Null(HomeGlance.Read(json));

    /// <summary>Launcher and extension draw the widgets, so their colours are further copies that have to stay the same.</summary>
    [Theory]
    [InlineData("widget_paper", "paper", "--color-bg")]
    [InlineData("widget_text", "text", "--color-text")]
    [InlineData("widget_text_2", "textQuiet", "--color-text-2")]
    [InlineData("widget_accent", "accent", "--accent-blueberry")]
    [InlineData("widget_ok", "ok", "--color-ok-dot")]
    [InlineData("widget_warn", "warn", "--color-warn-dot")]
    [InlineData("widget_stop", "stop", "--color-stop-dot")]
    [InlineData("widget_warn_text", "warning", "--color-warn")]
    public void WidgetColours_AreTheTokens(string name, string swiftName, string token)
    {
        var css = File.ReadAllText(Path.Combine(AppFrameTests.Root, "src", "DAOlicious.Web", "wwwroot", "css", "tokens.css"));
        var colour = Pair().Matches(css).First(match => match.Groups["name"].Value == token);

        Assert.Equal(colour.Groups["light"].Value, Resource("values", "widget_colors", name));
        Assert.Equal(colour.Groups["dark"].Value, Resource("values-night", "widget_colors", name));
        Assert.Contains(
            $"static let {swiftName} = Token(light: \"{colour.Groups["light"].Value}\", dark: \"{colour.Groups["dark"].Value}\")",
            Swift("GlanceViews.swift"), StringComparison.Ordinal);
    }

    /// <summary>The systems read the names from the app's package, where our locale files do not count.</summary>
    [Theory]
    [InlineData("values", "de")]
    [InlineData("values-en", "en")]
    [InlineData("values-es", "es")]
    public void WidgetNames_AreTheAppsWords(string folder, string language)
    {
        var texts = Texts.For(UiLanguage.Find(language)!);

        Assert.Equal(texts["Today.Title"], Resource(folder, "widget_names", "widget_today"));
        Assert.Equal(texts["Nav.Shopping"], Resource(folder, "widget_names", "widget_shopping"));
        Assert.All(["Today.Title", "Nav.Shopping", "Widget.OpenApp"], key =>
            Assert.Contains($"\"{key}\" = \"{texts[key]}\";", Swift(Path.Combine($"{language}.lproj", "Localizable.strings")), StringComparison.Ordinal));
    }

    /// <summary>The iPhone's extension decodes exactly these names (<c>PhoneGlance.swift</c>); a missing one leaves its widgets empty.</summary>
    [Fact]
    public void TheIPhonesWidgets_GetTheseNames()
    {
        var glance = Glance(
            [Meal("1", Today, MealSlot.Dinner)],
            [Line("Reis", ShoppingDepartments.Other), Line("Milch", ShoppingDepartments.Other)]);

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(PhoneGlance.Of(glance, German).Write()), JsonNode.Parse("""
            {
              "home": {
                "dishes": [{ "day": "2026-12-22", "meal": "Abendessen", "title": "Shakshuka", "tone": "ok", "verdict": "Passt", "party": "Luca", "path": "/recipe/r%201" }],
                "lines": [{ "name": "Reis", "quantity": "2", "warning": null }, { "name": "Milch", "quantity": "2", "warning": null }],
                "open": 2, "bought": false, "until": "2026-12-28", "signedOut": false
              },
              "words": {
                "today": "Heute", "shopping": "Einkauf", "nothing": "Heute ist nichts geplant.", "noLines": "Noch nichts auf der Liste",
                "open": "2 offen", "openApp": "Öffne die App, dann steht es hier.", "signIn": "Anmelden"
              }
            }
            """)), PhoneGlance.Of(glance, German).Write());
    }

    [Fact]
    public void TheIPhonesWords_FitWhatIsMissing()
    {
        Assert.Equal(German["Shopping.AllDone"], PhoneGlance.Of(Glance([], [Line("Milch", ShoppingDepartments.Other, done: true)]), German).Words.NoLines);
        Assert.Equal("", PhoneGlance.Of(HomeGlance.ForNobody, German).Words.Open);
        Assert.Null(PhoneGlance.Of(home: null, German).Home);
    }

    /// <summary>App and extension only meet in the app group both of them name.</summary>
    [Fact]
    public void AppAndExtension_ShareOneGroup()
    {
        const string group = "group.dev.daolicious.app";

        Assert.Contains($"\"{group}\"", Swift("PhoneGlance.swift"), StringComparison.Ordinal);
        Assert.All(
            [Path.Combine("native", "apple", "Phone", "Widgets.entitlements"), Path.Combine("src", "DAOlicious.App", "Platforms", "iOS", "Entitlements.plist")],
            file => Assert.Contains($"<string>{group}</string>", File.ReadAllText(Path.Combine(AppFrameTests.Root, file)), StringComparison.Ordinal));
    }

    private static HomeGlance Glance(IReadOnlyList<PlannedMeal> plan, IReadOnlyList<ShoppingLine> list) => HomeGlance.Of(
        plan, list, Today, eaters: 2, key => PartySelection.Resolve(key, null, [Kim, Luca], []), id => id == Shakshuka.Id ? Shakshuka : null, German);

    private static PlannedMeal Meal(string id, DateOnly day, MealSlot slot, string party = "p-luca") =>
        new(id, day, slot, Shakshuka.Id, Shakshuka.Title, party);

    private static RecipeDetail Recipe(string id, string title, FlaggedIngredientDto flag) =>
        new(id, title, "", Verdict.Green, false, [], [flag], []);

    private static ShoppingLine Line(string name, string department, bool done = false) =>
        new(name, name, "2", [], [], false, [], done, Department: department);

    private static string Resource(string folder, string file, string name) =>
        XDocument.Load(Path.Combine(AppFrameTests.Root, "src", "DAOlicious.App", "Platforms", "Android", "Resources", folder, file + ".xml"))
            .Root!.Elements().Single(element => (string?)element.Attribute("name") == name).Value;

    private static string Swift(string file) =>
        File.ReadAllText(Path.Combine(AppFrameTests.Root, "native", "apple", "Phone", "Shared", file));

    [GeneratedRegex(@"(?<name>--[a-z0-9-]+)\s*:\s*light-dark\((?<light>#[0-9A-Fa-f]{6}),\s*(?<dark>#[0-9A-Fa-f]{6})\)")]
    private static partial Regex Pair();
}
