using System.Text.Json;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;
using DAOlicious.Web.Profiles.Words;

namespace DAOlicious.Web.Tests;

/// <summary>
/// A confirmed single food must reach the recipe lines, whatever word it was written with: the app picks the
/// German word itself, so nobody would notice that "carrots" misses "M\u00F6hren".
/// </summary>
public sealed class PersonFoodNamesTests
{
    [Fact]
    public void EveryFood_ReachesAllItsNames_HoweverItWasWritten()
    {
        var reader = new PersonReader(Texts.For(UiLanguage.German), []);
        var missed = new List<string>();
        foreach (var (german, other) in Foods())
        {
            var lines = german.SelectMany(n => new[] { n, "getrocknete " + n, "frische " + n }).Select(TasteRule.Normalize).ToList();
            foreach (var typed in german.Concat(other).Select(w => $"allergisch: {w}").Concat(german.Select(w => w + "allergie")))
            {
                var keys = reader.Read(typed).Proposals.Select(p => p.Key).ToList();
                var saved = PersonChoice.Apply(IntoleranceSettings.Unrestricted, null, keys);
                missed.AddRange(lines.Where(l => saved is not { } s || !s.Settings.DoesNotTolerate(l)).Select(l => $"{typed} -> {l}"));
            }

            foreach (var word in german.Concat(other))
            {
                var keys = reader.Read($"mag nicht: {word}").Proposals.Select(p => p.Key).ToList();
                var tastes = PersonChoice.Apply(IntoleranceSettings.Unrestricted, null, keys)?.Dislikes ?? [];
                missed.AddRange(lines.Where(l => !tastes.Any(t => TasteRule.Matches(t, l))).Select(l => $"dislikes {word} -> {l}"));
            }
        }

        Assert.Empty(missed);
    }

    [Theory]
    [InlineData("Allergic to carrots", "gesch\u00E4lte m\u00F6hren")]
    [InlineData("Allergic to carrots", "r\u00FCebli")]
    [InlineData("Allergic to strawberries", "frische erdbeeren")]
    [InlineData("Al\u00E9rgico a los tomates", "kirschtomaten")]
    [InlineData("Zwiebelallergie", "rote zwiebeln")]
    [InlineData("Allergisch auf \u00C4pfel", "s\u00E4uerliche \u00E4pfel")]
    [InlineData("Allergic to beef", "rind")]
    public void AConfirmedFood_FlagsTheLine(string text, string line)
    {
        var keys = new PersonReader(Texts.For(UiLanguage.English), []).Read(text).Proposals.Select(p => p.Key);
        var saved = PersonChoice.Apply(IntoleranceSettings.Unrestricted, null, keys);
        Assert.True(saved?.Settings.DoesNotTolerate(line));
    }

    [Fact]
    public void OtherNames_AreShownBeforeTheyAreSaved()
    {
        var german = Texts.For(UiLanguage.German);
        Assert.Contains("Karotte, R\u00FCebli, M\u00F6hre", PersonChoice.Name(german, "own:Karotte"), StringComparison.Ordinal);
        Assert.Equal(["Kirschtomaten"], PersonVocabulary.Names("Kirschtomaten"));
        Assert.Equal(["Tomaten"], PersonVocabulary.Names("Tomaten"));
    }

    private static List<(List<string> German, List<string> Other)> Foods()
    {
        using var stream = typeof(PersonVocabulary).Assembly.GetManifestResourceStream("DAOlicious.Web.Profiles.person-words.json");
        Assert.NotNull(stream);
        using var words = JsonDocument.Parse(stream);
        return [.. words.RootElement.GetProperty("foods").EnumerateArray().Select(f => (List(f, "de"), List(f, "other")))];

        static List<string> List(JsonElement food, string name)
        {
            return [.. food.GetProperty(name).EnumerateArray().Select(w => w.GetString() ?? "")];
        }
    }
}
