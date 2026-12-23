using System.Text.Json;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Rye apart from gluten (sources LBK and BFR): what is named after rye carries
/// <see cref="FoodTraits.Rye"/>, bread and muesli that name no rye may hold some, and flour,
/// pasta and the other grains hold none.
/// </summary>
public class RyeTraitTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();
    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("200 g Roggenmehl Type 1150")]
    [InlineData("200 g Roggen-Vollkornmehl")]
    [InlineData("100 g Roggenflocken")]
    [InlineData("100 g Roggen, geschrotet")]
    [InlineData("100 g Roggensauerteig")]
    [InlineData("4 Scheiben Roggenbrot")]
    [InlineData("2 Scheiben Roggen-Sauerteigbrot")]
    [InlineData("4 Roggenbrötchen")]
    [InlineData("1 Mischbrot")]
    [InlineData("2 Scheiben Pumpernickel")]
    [InlineData("100 g Triticale")]
    [InlineData("200 g Triticalemehl")]
    [InlineData("200 g Roggen-Piroggen")]
    public void NamedAfterRye_CarriesRyeAndGluten(string line)
    {
        var match = Matcher.Match(string.Empty, line);
        Assert.True(match.Contains.HasFlag(FoodTraits.Rye | FoodTraits.Gluten), line);
    }

    [Theory]
    [InlineData("1 Brot")]
    [InlineData("1 Weizenbrot")]
    [InlineData("4 Brötchen")]
    [InlineData("2 Scheiben Toast")]
    [InlineData("100 g Sauerteig")]
    [InlineData("80 g Müsli")]
    [InlineData("80 g Müesli")]
    [InlineData("80 g Müesli ohne Weizen")]
    [InlineData("200 g Lebkuchen")]
    [InlineData("100 g Getreideflocken")]
    [InlineData("50 g Semmelbrösel")]
    [InlineData("50 g Paniermehl")]
    [InlineData("50 g Brosmen")]
    [InlineData("50 g Brösel")]
    [InlineData("50 g Weckmehl")]
    [InlineData("50 g Croutons")]
    [InlineData("4 Semmelknödel")]
    [InlineData("4 panierte Schnitzel")]
    [InlineData("4 Frikadellen")]
    [InlineData("4 Buletten")]
    [InlineData("8 Kroketten")]
    [InlineData("4 Fischplätzchen")]
    [InlineData("2 Weggli")]
    [InlineData("1 Brot ohne Triticale")]
    [InlineData("1 Fladenbrot")]
    [InlineData("2 Laugenbrezeln")]
    [InlineData("4 Scheiben Knäckebrot")]
    public void MayHoldRye_WhenTheLineLeavesItOpen(string line)
    {
        var match = Matcher.Match(string.Empty, line);
        Assert.False(match.Contains.HasFlag(FoodTraits.Rye), line);
        Assert.True(match.MayContain.HasFlag(FoodTraits.Rye), line);
    }

    [Theory]
    [InlineData("300 g Mehl")]
    [InlineData("200 g Dinkelmehl")]
    [InlineData("500 g Spaghetti")]
    [InlineData("100 g Haferflocken")]
    [InlineData("1 EL Gerstenmalz")]
    [InlineData("1 Brot ohne Roggen")]
    [InlineData("1 glutenfreies Brot")]
    [InlineData("50 g glutenfreies Paniermehl")]
    [InlineData("50 g Panko")]
    [InlineData("4 Zwieback")]
    [InlineData("500 g Piroggen")]
    [InlineData("80 g glutenfreies Müesli")]
    public void OtherGrainsAndRyeFree_HoldNoRye(string line)
    {
        var match = Matcher.Match(string.Empty, line);
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.Rye), line);
    }

    /// <summary>Rows rated before the trait existed know the wheat only: every entry with rye must be asked about.</summary>
    [Fact]
    public void EveryRyeEntryWithWheat_IsAskedAboutInOldRows()
    {
        using var stream = typeof(TraitMatcher).Assembly.GetManifestResourceStream("DAOlicious.Knowledge.data.traits.json")!;
        using var json = JsonDocument.Parse(stream, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        static bool Names(JsonElement entry, string field, string trait)
        {
            return entry.TryGetProperty(field, out var traits) && traits.EnumerateArray().Any(t => t.GetString() == trait);
        }

        var missed = json.RootElement.GetProperty("entries").EnumerateArray()
            .Where(e => (Names(e, "contains", "Rye") || Names(e, "may", "Rye")) && Names(e, "contains", "Wheat"))
            .Select(e => e.GetProperty("key").GetString()!)
            .Where(key => !GrainKinds.OldFlagMayBeRye(FoodTraits.Gluten | FoodTraits.Wheat, FoodTraits.None, key));

        Assert.Empty(missed);
    }

    [Theory]
    [InlineData("roggenmehl", "200 g Roggenmehl", "Dinkelmehl")]
    [InlineData("roggen", "100 g Roggen", "Dinkel")]
    [InlineData("roggenbrot", "4 Scheiben Roggenbrot", "Brot ohne Roggen")]
    [InlineData("paniermehl", "50 g Paniermehl", "Paniermehl ohne Roggen")]
    [InlineData("semmelbrösel", "50 g Semmelbrösel", "Paniermehl ohne Roggen")]
    [InlineData("brötchen", "4 Brötchen", "Brötchen ohne Roggen")]
    public void RyeSwap_SettlesRyeOnly(string name, string line, string swap)
    {
        var found = Knowledge.FindAll(name, line, CookingContext.Any).Single(s => s.ToDisplay == swap);
        Assert.Equal(FoodTraits.Rye, found.Fixes!.Traits & (FoodTraits.Rye | FoodTraits.Gluten | FoodTraits.Wheat));
        Assert.False((Matcher.Match(swap).Contains | Matcher.Match(swap).MayContain).HasFlag(FoodTraits.Rye));
    }

    [Fact]
    public void RyeSwap_IsNotOffered_WhenAnotherRyeFoodStaysInTheLine() =>
        Assert.DoesNotContain(
            Knowledge.FindAll("roggenmehl und roggenflocken", "200 g Roggenmehl und Roggenflocken", CookingContext.Any),
            s => s.Fixes!.Traits.HasFlag(FoodTraits.Rye));
}
