using System.Text.RegularExpressions;
using DAOlicious.Data;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Tests;

/// <summary>
/// The sentences the app itself gives as examples (help, placeholder, news) are read as written, in
/// every language of the UI: an example the reader does not understand teaches a wrong way.
/// </summary>
public sealed partial class EveningExamplesTests
{
    /// <summary>A Monday, so "Saturday" lies ahead.</summary>
    private static readonly DateTime Now = new(2027, 1, 4, 10, 0, 0);

    [GeneratedRegex("[„“«]([^„“”«»]+)[“”»]")]
    private static partial Regex Quoted();

    private static EveningReading? Read(string sentence, UiLanguage language) =>
        EveningSentence.Read(sentence, language.BaseLanguage, Now, []);

    /// <summary>The name of the row ("Guests are coming") is quoted too and is a sentence of its own, without a day.</summary>
    private static List<EveningReading> Examples(string text, UiLanguage language) =>
        [.. Quoted().Matches(text).Select(m => Read(m.Groups[1].Value, language)).OfType<EveningReading>().Where(r => r.DaySaid)];

    public static TheoryData<string> Languages => [.. UiLanguage.All.Where(l => l.MustBeComplete).Select(l => l.Code)];

    [Theory]
    [MemberData(nameof(Languages))]
    public void HelpExample_IsRead_WithItsDayGuestsAndTime(string code)
    {
        var language = UiLanguage.Find(code)!;
        var reading = Assert.Single(Examples(TextCatalog.ReadFile(language)["Help.Evening.A"], language));
        var time = language.BaseLanguage == "es" ? new TimeOnly(20, 30) : new TimeOnly(19, 30);
        Assert.Equal((new DateOnly(2027, 1, 9), 4, time), (reading.Day, reading.Guests, reading.ServeAt));
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void Placeholder_IsRead(string code)
    {
        var language = UiLanguage.Find(code)!;
        var text = TextCatalog.ReadFile(language)["Evening.Placeholder"];

        // Behind the abbreviation for "for example", whose last dot is followed by a space.
        var reading = Read(text[(text.LastIndexOf(". ", StringComparison.Ordinal) + 2)..], language);

        Assert.Equal((new DateOnly(2027, 1, 9), 4), (reading?.Day, reading?.Guests));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("es")]
    public void NewsExample_IsRead(string code)
    {
        var root = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(root, "changelog.d")))
        {
            root = Path.GetDirectoryName(root) ?? throw new InvalidOperationException("No changelog.d above the tests.");
        }

        var fragment = File.ReadAllText(Path.Combine(root, "changelog.d", "evening-from-one-sentence.md"));
        var section = fragment.Split($"## {code}")[1].Split("\n## ")[0];

        var reading = Assert.Single(Examples(section, UiLanguage.Find(code)!));
        Assert.Equal((new DateOnly(2027, 1, 9), 4), (reading.Day, reading.Guests));
    }
}
