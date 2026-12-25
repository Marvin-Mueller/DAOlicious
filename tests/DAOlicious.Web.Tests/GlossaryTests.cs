using System.Text.RegularExpressions;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Same thing, same word: German UI texts never use a "Don't say" word of the glossary
/// (docs/design/README.md, "Glossary") and quote with „…“, never with the Swiss «…».
/// Only words that are wrong in every context are listed; words that are fine elsewhere
/// ("Tag", "Spuren", "Besuch" for a restaurant visit) stay out or get an exact exception.
/// </summary>
public sealed class GlossaryTests
{
    /// <summary>"Don't say" word → what the glossary says instead (shown in the failure).</summary>
    private static readonly (string Word, string Say)[] DontSay =
    [
        ("Urteil", "Bewertung, Ampel"),
        ("Verdict", "Bewertung, Ampel"),
        ("Score", "Bewertung, Ampel"),
        ("Grün", "Passt"),
        ("Gelb", "Mit Anpassung"),
        ("Substitution", "Ersatz"),
        ("kein geeigneter Ersatz", "Ohne Ersatz: weglassen oder sparsam verwenden"),
        ("laktosearm", "wenig Laktose"),
        ("Strukturrolle", "tragende Zutat"),
        ("Profil", "Person, Einstellungen, bei <Name> unter „Verträgt nicht“"),
        ("Profile", "Einstellungen"),
        ("Nutzer", "Person"),
        ("User", "Person"),
        ("Haushalt-Profil", "Gruppe"),
        ("Audience", "Gruppe"),
        ("Bewertet für", "Heute für"),
        ("Gast-Profil", "Gäste"),
        ("Besuch zum Essen", "Gäste"),
        ("Servings", "Portionen"),
        ("Ausbeute", "Portionen"),
        ("Yield", "Portionen"),
        ("HIT", "Histaminintoleranz"),
        ("SIGHI", "die Liste"),
        ("Wissensbasis", "die Liste"),
        ("Küchenkarte", "Allergiekarte"),
        ("Allergiepass", "Allergiekarte"),
        ("Chef-Card", "Allergiekarte"),
        ("Scrapen", "Importieren"),
        ("Refresh", "Neu bewerten"),
        ("Settings", "Einstellungen"),
        ("Facette", "Filter"),
        ("Schlagwort", "Kategorie"),
        ("Lieblingsrezept", "Favorit"),
        ("Merkliste", "Favoriten"),
        ("Lektion", "Kochkurs, Schritt"),
        ("Challenge", "Kochkurs, Schritt"),
        ("Abzeichen", "gekocht"),
        ("Changelog", "Neuigkeiten"),
        ("Release Notes", "Neuigkeiten"),
        ("Tutorial", "Rundgang"),
        ("Onboarding", "Rundgang"),
        ("Kochansicht", "Kochmodus"),
        ("Step-Modus", "Kochmodus"),
        ("Kurzzeitmesser", "Timer"),
        ("Lockscreen", "Sperrbildschirm"),
        ("Makros", "Nährwerte"),
        ("Nährstoffe", "Nährwerte"),
    ];

    /// <summary>Real exceptions: key → word that is right there.</summary>
    private static readonly HashSet<(string Key, string Word)> Allowed =
    [
        // A verdict on the restaurant, not on a recipe.
        ("Restaurants.Private", "Urteil"),
        ("Help.EatingOut.A", "Urteil"),
        // The name of the Nutri-Score method.
        ("People.Nutrition.NutriScore", "Score"),
        ("Score.Nutri.Hidden", "Score"),
        ("Area.Nutrition.Hint", "Score"),
        // The card a doctor hands out, not the app's own card for restaurants.
        ("People.Words.Photo", "Allergiepass"),
        ("Privacy.Legal.Health", "Allergiepass"),
    ];

    /// <summary>The German files: the full one and the Swiss overrides.</summary>
    public static TheoryData<string> GermanFiles() => [UiLanguage.German.Code, UiLanguage.SwissGerman.Code];

    [Theory]
    [MemberData(nameof(GermanFiles))]
    public void GermanTexts_AvoidTheDontSayWords(string code)
    {
        var findings =
            from entry in TextCatalog.ReadFile(UiLanguage.Find(code)!)
            from rule in DontSay
            where !Allowed.Contains((entry.Key, rule.Word)) && Contains(entry.Value, rule.Word)
            select $"{code}: {entry.Key} says \"{rule.Word}\", say \"{rule.Say}\"";

        Assert.Empty(findings);
    }

    [Theory]
    [MemberData(nameof(GermanFiles))]
    public void GermanTexts_QuoteWithGermanMarks(string code)
    {
        var findings =
            from entry in TextCatalog.ReadFile(UiLanguage.Find(code)!)
            where entry.Value.IndexOfAny(['«', '»']) >= 0
                || entry.Value.Count(c => c == '„') != entry.Value.Count(c => c == '“')
            select $"{code}: {entry.Key}";

        Assert.Empty(findings);
    }

    [Theory]
    [InlineData("Im Profil gemerkt.", "Profil", true)]
    [InlineData("Profil ansehen", "Profil", true)]
    [InlineData("Profile verwalten", "Profil", false)]
    [InlineData("Tag für Tag", "Tag", true)]
    [InlineData("Heute Tagesmenü", "Tag", false)]
    [InlineData("Nutri-Score", "Score", true)]
    public void Contains_MatchesWholeWordsOnly(string text, string word, bool expected) =>
        Assert.Equal(expected, Contains(text, word));

    private static bool Contains(string text, string word) =>
        Regex.IsMatch(text, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(word)}(?![\p{{L}}\p{{N}}])", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
}
