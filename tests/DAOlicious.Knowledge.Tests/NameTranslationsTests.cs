using System.Text.Json;
using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge.Tests;

/// <summary>names.json covers every name ingest can write, in English and Spanish.</summary>
public sealed partial class NameTranslationsTests
{
    private static readonly NameTranslations Names = new();

    private static readonly string[] SighiFiles = ["sighi-cache.json", "sighi-demo.json"];

    private static readonly JsonSerializerOptions Lenient = new()
    {
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private static string RepoRoot =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    [Fact]
    public void Loads_EmbeddedFile()
    {
        Assert.True(Names.Count > 300);
        Assert.Equal("Cream", Names.For("Sahne (Rahm)")!["en"]);
        Assert.Equal("Rahm", Names.For("Sahne (Rahm)")!["de-CH"]);
        Assert.Null(Names.For("Unbekannt"));
    }

    [Fact]
    public void EitherOrName_JoinsItsPartsPerLanguage()
    {
        var names = Names.For("Sahne (Rahm) oder Milch")!;

        Assert.Equal("Cream or Milk", names["en"]);
        Assert.Equal("Nata o Leche", names["es"]);
        Assert.Equal("Rahm oder Milch", names["de-CH"]);
        Assert.Null(Names.For("Milch oder Unbekannt"));
        Assert.Equal("The recipe leaves the choice to you: take this option.", Names.For(KnowledgeBase.EitherOrNote)!["en"]);
    }

    [Fact]
    public void EverySubstitution_HasEnglishAndSpanish()
    {
        var json = File.ReadAllText(Path.Combine(RepoRoot, "src", "DAOlicious.Knowledge", "data", "substitutions.json"));
        var missing = SubstitutionRepository.LoadFromJson(json)
            .SelectMany(s => new[] { s.ToDisplay, s.Note, s.Product })
            .OfType<string>()
            .Where(text => !Complete(text))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        Assert.Empty(missing);
    }

    /// <summary>"Texte: Einfach" shows these instead of the note (docs/design/README.md, "Plain language").</summary>
    [Fact]
    public void EverySubstitutionNote_HasPlainVersions()
    {
        var json = File.ReadAllText(Path.Combine(RepoRoot, "src", "DAOlicious.Knowledge", "data", "substitutions.json"));
        var missing = SubstitutionRepository.LoadFromJson(json)
            .Select(s => s.Note)
            .Distinct(StringComparer.Ordinal)
            .Where(note => note.Length > 0)
            .SelectMany(note => PlainCodes.Where(code => Names.For(note)?.ContainsKey(code) != true).Select(code => $"{code}: {note}"))
            .ToList();

        Assert.Empty(missing);
    }

    /// <summary>
    /// One idea per sentence. docs/design/README.md asks for about twelve words; the statement of what
    /// the list says needs a few more in English and Spanish, so the hard limit sits above that.
    /// </summary>
    [Fact]
    public void PlainNotes_HaveShortSentences()
    {
        var json = File.ReadAllText(Path.Combine(RepoRoot, "src", "DAOlicious.Knowledge", "data", "names.json"));
        var tooLong = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(json, Lenient)!
            .SelectMany(n => n.Value.Where(v => PlainCodes.Contains(v.Key)))
            .SelectMany(v => SentenceEndRegex().Split(v.Value))
            .Where(sentence => sentence.Split(' ').Length > 16)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        Assert.Empty(tooLong);
    }

    private static readonly string[] PlainCodes = ["de.Plain", "en.Plain", "es.Plain"];

    [GeneratedRegex(@"(?<=[.?!])\s")]
    private static partial Regex SentenceEndRegex();

    [Fact]
    public void EveryTraitAlternative_HasEnglishAndSpanish()
    {
        var missing = TraitMatcher.LoadEmbedded().Entries
            .SelectMany(e => e.Alternatives)
            .SelectMany(a => new[] { a.ToDisplay, a.Note })
            .Where(text => text.Length > 0 && !Complete(text))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        Assert.Empty(missing);
    }

    /// <summary>The substitute sheet tells a line's swaps apart by the shown name.</summary>
    [Theory]
    [InlineData("en")]
    [InlineData("es")]
    public void SwapsOfOneEntry_KeepDistinctNames(string language)
    {
        var merged = TraitMatcher.LoadEmbedded().Entries
            .SelectMany(e => e.Alternatives.Select(a => a.ToDisplay).Distinct(StringComparer.Ordinal)
                .GroupBy(german => Names.For(german)![language], StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .Select(g => $"{e.Key}: {string.Join(", ", g)}"))
            .ToList();

        Assert.Empty(merged);
    }

    [Theory]
    [InlineData(KnowledgeBase.LabelCheckNote)]
    [InlineData(KnowledgeBase.EitherOrNote)]
    public void EveryNoteFromCode_HasEnglishAndSpanish(string note) => Assert.True(Complete(note));

    [Fact]
    public void EveryLactoseOnlyName_HasEnglishAndSpanish()
    {
        var json = File.ReadAllText(Path.Combine(RepoRoot, "src", "DAOlicious.Knowledge", "data", "lactose.json"));
        var entries = JsonSerializer.Deserialize<List<LactoseEntry>>(json, Lenient)!;
        var missing = entries
            .Select(e => char.ToUpperInvariant(e.CanonicalName[0]) + e.CanonicalName[1..])
            .Where(name => !Complete(name))
            .ToList();

        Assert.Empty(missing);
    }

    [Fact]
    public void EverySighiName_HasEnglishAndSpanish()
    {
        // The SIGHI list may live outside the repo (private data); check whichever copy is present.
        var path = SighiFiles
            .Select(f => Path.Combine(RepoRoot, "data", f))
            .FirstOrDefault(File.Exists);
        if (path is null)
        {
            return;
        }

        var missing = NameRegex().Matches(File.ReadAllText(path))
            .Select(m => m.Groups["name"].Value)
            .Where(name => !Complete(name))
            .ToList();

        Assert.Empty(missing);
    }

    private static bool Complete(string german) =>
        Names.For(german) is { } names && names.ContainsKey("en") && names.ContainsKey("es");

    [GeneratedRegex("\"name\"\\s*:\\s*\"(?<name>[^\"]+)\"")]
    private static partial Regex NameRegex();

    private sealed record LactoseEntry(string CanonicalName);
}
