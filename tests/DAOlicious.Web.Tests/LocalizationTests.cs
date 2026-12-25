using System.Text.RegularExpressions;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Journey;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Tests;

/// <summary>
/// CI gate for UI texts (docs/adr/0008-multilingual-ui.md): every language has every key,
/// placeholders match, every key in the code exists and is used, and no visible text is
/// written straight into markup.
/// </summary>
public sealed partial class LocalizationTests
{
    private static readonly string Root = FindRoot();
    private static readonly string Web = Path.Combine(Root, "src", "DAOlicious.Web");

    /// <summary>The shared components (ADR 0084) use the same texts as the web app.</summary>
    private static readonly string Ui = Path.Combine(Root, "src", "DAOlicious.UI");

    /// <summary>Every source folder whose files use UI texts.</summary>
    private static readonly string[] TextSources = [Web, Ui];

    /// <summary>The native app has a few texts of its own; its demo recipes are German data.</summary>
    private static readonly string App = Path.Combine(Root, "src", "DAOlicious.App");
    private static readonly IReadOnlyDictionary<string, string> German = TextCatalog.ReadFile(UiLanguage.German);

    /// <summary>Internal tool page with sample content, not part of the user-facing app.</summary>
    private static readonly string[] ExemptRazor = ["DesignSystem.razor", "DesignSettingsRows.razor", "DesignTypeRoles.razor", "DesignIcons.razor", "DesignMenu.razor", "DesignCode.razor", "DesignFoundations.razor", "DesignColors.razor", "DesignTimeline.razor", "DesignGuideAndRows.razor", "DesignQuestion.razor", "DesignVerdict.razor", "DesignChips.razor", "DesignControls.razor", "DesignIngredients.razor", "DesignCooking.razor", "DesignChoiceTiles.razor", "DesignMarkets.razor"];

    public static TheoryData<string> CompleteLanguages() =>
        [.. UiLanguage.All.Where(l => l.MustBeComplete && l != UiLanguage.German).Select(l => l.Code)];

    [Theory]
    [MemberData(nameof(CompleteLanguages))]
    public void CompleteLanguage_HasExactlyTheGermanKeys(string code)
    {
        var lang = UiLanguage.Find(code)!;
        var file = TextCatalog.ReadFile(lang);

        Assert.Empty(German.Keys.Except(file.Keys).Order(StringComparer.Ordinal));
        Assert.Empty(file.Keys.Except(German.Keys).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void PartialLanguages_OnlyOverrideExistingKeys()
    {
        foreach (var lang in UiLanguage.All.Where(l => !l.MustBeComplete))
        {
            Assert.Empty(TextCatalog.ReadFile(lang).Keys.Except(German.Keys));
        }
    }

    /// <summary>Longest text a person meets without asking for it: about two short sentences on a phone.</summary>
    private const int MaxTextLength = 140;

    /// <summary>
    /// Texts that people open to read, with the length they may have. Legal texts, the guides
    /// and the about page are articles and have no limit.
    /// </summary>
    private static readonly (string Prefix, int Max)[] LongerTexts =
    [
        ("Help.", 660), ("Tour.", 160),
        ("Privacy.", int.MaxValue), ("Guide.", int.MaxValue), ("TimerGuide.", int.MaxValue), ("About.", int.MaxValue),
    ];

    [Fact]
    public void Texts_StayShort_InEveryLanguage()
    {
        var tooLong =
            from lang in UiLanguage.All
            from entry in TextCatalog.ReadFile(lang)
                // Plain language explains more on purpose.
            where !entry.Key.EndsWith(TextCatalog.PlainSuffix, StringComparison.Ordinal)
            let max = LongerTexts.Where(t => entry.Key.StartsWith(t.Prefix, StringComparison.Ordinal))
                .Select(t => t.Max).DefaultIfEmpty(MaxTextLength).First()
            where entry.Value.Length > max
            select $"{lang.Code} {entry.Key}: {entry.Value.Length} characters, at most {max}";

        Assert.Empty(tooLong);
    }

    [Fact]
    public void Placeholders_MatchGerman_InEveryLanguage()
    {
        var mismatches =
            from lang in UiLanguage.All
            from entry in TextCatalog.ReadFile(lang)
            where German.ContainsKey(entry.Key)
                && !Placeholders(entry.Value).SequenceEqual(Placeholders(German[entry.Key]))
            select $"{lang.Code}: {entry.Key}";

        Assert.Empty(mismatches);
    }

    [Fact]
    public void Texts_AreNeverEmpty()
    {
        var empty =
            from lang in UiLanguage.All
            from entry in TextCatalog.ReadFile(lang)
            where string.IsNullOrWhiteSpace(entry.Value)
            select $"{lang.Code}: {entry.Key}";

        Assert.Empty(empty);
    }

    [Fact]
    public void PluralKeys_ComeInPairs()
    {
        var bases = German.Keys
            .Where(k => k.EndsWith(".one", StringComparison.Ordinal) || k.EndsWith(".other", StringComparison.Ordinal))
            .Select(k => k[..k.LastIndexOf('.', StringComparison.Ordinal)])
            .Distinct(StringComparer.Ordinal);

        foreach (var b in bases)
        {
            Assert.True(German.ContainsKey($"{b}.one") && German.ContainsKey($"{b}.other"), b);
        }
    }

    [Fact]
    public void EveryKeyInCode_Exists_AndEveryKeyIsUsed()
    {
        var used = UsedKeys();

        Assert.Empty(used.Where(k => !German.ContainsKey(k)).Order(StringComparer.Ordinal));
        Assert.Empty(German.Keys.Where(k => !used.Contains(k)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Razor_HasNoHardcodedText()
    {
        var findings = new List<string>();
        foreach (var file in TextSources.SelectMany(d => Directory.EnumerateFiles(Path.Combine(d, "Components"), "*.razor", SearchOption.AllDirectories)))
        {
            if (ExemptRazor.Contains(Path.GetFileName(file)))
            {
                continue;
            }

            var markup = StripCode(File.ReadAllText(file));
            findings.AddRange(TextNodeRegex().Matches(markup)
                .Select(m => m.Groups[1].Value.Trim())
                .Where(t => t.Length > 0 && t != "DAOlicious" && !IsCode(t))
                .Select(t => $"{Path.GetFileName(file)}: {t}"));
            findings.AddRange(VisibleAttributeRegex().Matches(markup)
                .Select(m => m.Groups[2].Value)
                .Where(v => v.Any(char.IsLetter) && !v.StartsWith('@', StringComparison.Ordinal) && !v.StartsWith("http", StringComparison.Ordinal))
                .Select(v => $"{Path.GetFileName(file)}: {v}"));
        }

        Assert.Empty(findings);
    }

    [Fact]
    public void CSharp_HasNoGermanStringLiterals()
    {
        var findings =
            from file in TextSources.SelectMany(d => Directory.EnumerateFiles(d, "*.cs", SearchOption.AllDirectories))
            where !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.Contains($"{Path.DirectorySeparatorChar}Localization{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            from line in File.ReadLines(file)
            where !line.TrimStart().StartsWith("//", StringComparison.Ordinal)
            from Match m in StringLiteralRegex().Matches(line)
            where m.Value.IndexOfAny(['ä', 'ö', 'ü', 'Ä', 'Ö', 'Ü', 'ß']) >= 0
            select $"{Path.GetFileName(file)}: {m.Value}";

        Assert.Empty(findings);
    }

    [Fact]
    public void SwissStandardGerman_WritesSs_AndKeepsOverrides()
    {
        var swiss = Texts.For(UiLanguage.SwissGerman);

        Assert.Contains("heisst", swiss["About.Disclaimer"], StringComparison.Ordinal);
        Assert.Contains("heißt", Texts.For(UiLanguage.German)["About.Disclaimer"], StringComparison.Ordinal);
        Assert.DoesNotContain(German.Keys, k => swiss[k].Contains('ß', StringComparison.Ordinal));
        Assert.Equal("Nochmals versuchen", swiss["Status.Retry"]);
    }

    [Fact]
    public void Dialects_AreTheirOwnText()
    {
        Assert.Equal("Passt nöd", Texts.For(UiLanguage.Zurich).Label(Verdict.Red));
        Assert.Equal("Passt nid", Texts.For(UiLanguage.Bern).Label(Verdict.Red));
        Assert.Equal("Aui zäme", Texts.For(UiLanguage.Bern)["Audience.Everyone"]);
    }

    [Theory]
    [InlineData("de", 1, "1 Rezept")]
    [InlineData("de", 3, "3 Rezepte")]
    [InlineData("en", 1, "1 recipe")]
    [InlineData("es", 2, "2 recetas")]
    public void Plural_PicksTheForm(string code, int count, string expected) =>
        Assert.Equal(expected, Texts.For(UiLanguage.Find(code)!).Plural("Home.Count", count));

    [Theory]
    [InlineData("en", "A, B and C")]
    [InlineData("es", "A, B y C")]
    [InlineData("gsw-be", "A, B u C")]
    public void List_UsesTheLanguagesAnd(string code, string expected) =>
        Assert.Equal(expected, Texts.For(UiLanguage.Find(code)!).Text(TextRef.List(["A", "B", "C"])));

    [Fact]
    public void Numbers_FollowTheLanguage()
    {
        var de = Texts.For(UiLanguage.German);
        var en = Texts.For(UiLanguage.English);

        Assert.Equal("Läuft seit 1,5 s.", de["Status.RunningFor", 1.5]);
        Assert.Equal("Running for 1.5 s.", en["Status.RunningFor", 1.5]);
        Assert.Equal("1 h 5 min", en.Minutes(65));
    }

    [Theory]
    [InlineData(null, "de")]
    [InlineData("", "de")]
    [InlineData("fr-FR, fr;q=0.9", "de")]
    [InlineData("de-CH,de;q=0.9,en;q=0.8", "de-CH")]
    [InlineData("gsw", "de-CH")]
    [InlineData("de-AT", "de")]
    [InlineData("en-US,en;q=0.9", "en")]
    [InlineData("fr;q=0.9, es-MX;q=0.8", "es")]
    [InlineData("de;q=0.5, en;q=0.9", "en")]
    public void BrowserLanguage_IsDetected(string? header, string expected) =>
        Assert.Equal(expected, UiLanguage.FromAcceptLanguage(header).Code);

    private static HashSet<string> UsedKeys()
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var sources = TextSources.Append(App).SelectMany(d => Directory.EnumerateFiles(d, "*.razor", SearchOption.AllDirectories)
                .Concat(Directory.EnumerateFiles(d, "*.cs", SearchOption.AllDirectories)))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
        foreach (var source in sources)
        {
            var text = string.Join('\n', File.ReadLines(source).Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            foreach (Match m in KeyUseRegex().Matches(text))
            {
                _ = keys.Add(m.Groups["key"].Value);
            }

            foreach (Match m in PluralUseRegex().Matches(text))
            {
                _ = keys.Add($"{m.Groups["key"].Value}.one");
                _ = keys.Add($"{m.Groups["key"].Value}.other");
            }
        }

        _ = keys.Add("Common.ListLast"); // used by TextCatalog for TextRef.List

        // Built from the map's data (JourneyPage, JourneyRow).
        keys.UnionWith(WorldMap.Shared.Countries.Select(c => $"Journey.Country.{c.Code}"));
        keys.UnionWith(WorldMap.Regions.Select(r => $"Journey.Region.{r}"));

        // "Key.Plain" is shown instead of a used "Key" when plain language is on.
        keys.UnionWith(German.Keys.Where(k => k.EndsWith(TextCatalog.PlainSuffix, StringComparison.Ordinal)
            && keys.Contains(k[..^TextCatalog.PlainSuffix.Length])));
        return keys;
    }

    private static string StripCode(string razor)
    {
        var codeStart = razor.IndexOf("@code", StringComparison.Ordinal);
        var markup = codeStart >= 0 ? razor[..codeStart] : razor;
        markup = RazorCommentRegex().Replace(markup, "");
        markup = HtmlCommentRegex().Replace(markup, "");
        markup = ScriptRegex().Replace(markup, "");
        markup = ControlLineRegex().Replace(markup, "");
        return RazorExpressionRegex().Replace(markup, "");
    }

    /// <summary>Leftovers between tags that are Razor control flow, not text.</summary>
    private static bool IsCode(string text) =>
        text.Split('\n').Select(l => l.Trim()).All(l =>
            l.Length == 0 || CodeLineRegex().IsMatch(l) || !l.Any(char.IsLetter));

    private static string[] Placeholders(string text) =>
        [.. PlaceholderRegex().Matches(text).Select(m => m.Value).Distinct().Order(StringComparer.Ordinal)];

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DAOlicious.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex PlaceholderRegex();

    [GeneratedRegex(@"\b(?:[Tt]|texts)(?:\[|\.Text\(new TextRef\()""(?<key>[A-Za-z][A-Za-z0-9.]*)""|new TextRef\(\s*""(?<key>[A-Za-z][A-Za-z0-9.]*)""|""(?<key>[A-Z][A-Za-z]+\.[A-Za-z0-9.]+)""\s*:\s*""")]
    private static partial Regex KeyUseRegex();

    [GeneratedRegex(@"\b[Tt]\.Plural\(""(?<key>[A-Za-z][A-Za-z0-9.]*)""")]
    private static partial Regex PluralUseRegex();

    [GeneratedRegex(@">([^<>]*)<")]
    private static partial Regex TextNodeRegex();

    [GeneratedRegex(@"\b(placeholder|aria-label|title|alt|Title|Label)=""([^""]*)""")]
    private static partial Regex VisibleAttributeRegex();

    [GeneratedRegex(@"@\*.*?\*@", RegexOptions.Singleline)]
    private static partial Regex RazorCommentRegex();

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex HtmlCommentRegex();

    [GeneratedRegex(@"<script\b.*?</script>", RegexOptions.Singleline)]
    private static partial Regex ScriptRegex();

    /// <summary>Razor control flow and local variables on their own line.</summary>
    [GeneratedRegex(@"^\s*(@?(if|else|foreach|for|while|switch)\b.*|var\s[^;]*;|[{}]\s*)$", RegexOptions.Multiline)]
    private static partial Regex ControlLineRegex();

    /// <summary>Razor expressions such as @T["…"], @T.Plural(…), @(…), @Name.Member(…), brackets balanced.</summary>
    [GeneratedRegex(@"@(?:\((?>[^()]+|\((?<p>)|\)(?<-p>))*(?(p)(?!))\)|[A-Za-z_][\w]*(?:\((?>[^()]+|\((?<q>)|\)(?<-q>))*(?(q)(?!))\)|\[(?>[^\[\]]+|\[(?<r>)|\](?<-r>))*(?(r)(?!))\]|!?\.[A-Za-z_]\w*)*)")]
    private static partial Regex RazorExpressionRegex();

    [GeneratedRegex(@"^(@?(if|else|foreach|for|while|switch|var|case|break|return|default|using|inject|page|layout|inherits)\b.*|[{}();]+|@\w.*)$")]
    private static partial Regex CodeLineRegex();

    [GeneratedRegex(@"""(?:[^""\\]|\\.)*""")]
    private static partial Regex StringLiteralRegex();
}
