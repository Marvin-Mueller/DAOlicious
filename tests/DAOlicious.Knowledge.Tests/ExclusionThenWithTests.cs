using DAOlicious.Domain;
using Xunit;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// "ohne …" ends at a later "mit": the food behind it is in the line ("Brot ohne Zucker mit
/// Haselnüssen"), and what is left out never rates it.
/// </summary>
public sealed class ExclusionThenWithTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    [Theory]
    [InlineData("Brot ohne Zucker mit Haselnüssen", FoodTraits.TreeNuts | FoodTraits.Hazelnut)]
    [InlineData("Kuchen ohne Mehl mit Nüssen", FoodTraits.TreeNuts)]
    [InlineData("Schokolade ohne Zucker mit Milch", FoodTraits.Milk)]
    [InlineData("Suppe ohne Fleisch mit Sellerie", FoodTraits.Celery)]
    [InlineData("Suppe ohne Fleisch und mit Sellerie", FoodTraits.Celery)]
    [InlineData("Suppe ohne Fleisch, dafür mit Sellerie", FoodTraits.Celery)]
    [InlineData("Suppe ohne Fleisch dafür mit Sellerie", FoodTraits.Celery)]
    [InlineData("Brot (ohne Zucker mit Sesam)", FoodTraits.Sesame)]
    [InlineData("Brot ohne Milch mit Sesam ohne Ei", FoodTraits.Sesame)]
    [InlineData("Nudeln ohne Ei mit Eiweiss", FoodTraits.Egg)]
    public void FoodAfterWith_IsInTheLine(string line, FoodTraits expected) =>
        Assert.Equal(expected, Matcher.Match(string.Empty, line).Contains & expected);

    [Theory]
    [InlineData("Müsli ohne Nüsse mit Mandeln")]
    [InlineData("Müsli ohne Nüsse, mit Mandeln")]
    [InlineData("Müsli ohne Nüsse mit Rosinen, Mandeln")]
    public void OneNutAfterWithoutNuts_IsTheOnlyNut(string line)
    {
        var match = Matcher.Match(string.Empty, line);

        Assert.Equal(FoodTraits.TreeNuts | FoodTraits.Almond, match.Contains & (FoodTraits.TreeNuts | TreeNutKinds.All));
        Assert.Equal(FoodTraits.None, match.MayContain & TreeNutKinds.All);
    }

    [Fact]
    public void NutsAfterWithoutAlmonds_AreEveryOtherNut()
    {
        var match = Matcher.Match(string.Empty, "Müsli ohne Mandeln mit Nüssen");

        Assert.True(match.Contains.HasFlag(FoodTraits.TreeNuts));
        Assert.Equal(TreeNutKinds.All & ~FoodTraits.Almond, match.MayContain & TreeNutKinds.All);
    }

    [Fact]
    public void ChocolateAfterWithoutNuts_BringsNoNutBack()
    {
        var match = Matcher.Match(string.Empty, "Müsli ohne Nüsse mit Schokolade");

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (FoodTraits.TreeNuts | TreeNutKinds.All));
    }

    [Fact]
    public void SausageAfterWithoutMeat_MayBePork()
    {
        var match = Matcher.Match(string.Empty, "Suppe ohne Fleisch mit Wurst");

        Assert.True(match.Contains.HasFlag(FoodTraits.Meat));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Pork | FoodTraits.MammalMeat));
    }

    [Fact]
    public void MinceAfterWithoutPork_IsNoPork() =>
        Assert.False(Matcher.Match(string.Empty, "Suppe ohne Schweinefleisch mit Hackfleisch").MayContain.HasFlag(FoodTraits.Pork));

    [Fact]
    public void WithoutAAndB_LeavesBothOut()
    {
        var match = Matcher.Match(string.Empty, "Kekse ohne Sesam und Nüsse");

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (FoodTraits.Sesame | FoodTraits.TreeNuts | TreeNutKinds.All));
    }

    [Theory]
    [InlineData("tomatensauce ohne zucker", "tomatensauce")]
    [InlineData("suppe ohne fleisch mit sellerie", "suppe mit sellerie")]
    [InlineData("brot mit nüssen ohne milch mit sesam ohne ei", "brot mit nüssen mit sesam")]
    [InlineData("bohnen mit speck", "bohnen mit speck")]
    [InlineData("ohne zucker", "ohne zucker")]
    public void WithoutExclusions_KeepsTheFood(string name, string expected) =>
        Assert.Equal(expected, TraitMatcher.WithoutExclusions(name));

    [Theory]
    [InlineData("tomate ohne zucker", "tomate")]
    [InlineData("reis ohne tomate", "reis")]
    [InlineData("reis ohne zucker mit tomate", "tomate")]
    public void Histamine_GoesByTheFoodNotByWhatIsLeftOut(string name, string ratedAs)
    {
        var kb = KnowledgeBase.Create(TestSighi.Load());

        Assert.NotNull(kb.LookupProfile(ratedAs));
        Assert.Equal(kb.LookupProfile(ratedAs)!.Histamine, kb.LookupProfile(name)!.Histamine);
    }

    [Fact]
    public void OnlyTheLeftOutFoodIsKnown_TheLineStaysUnknown() =>
        Assert.Equal(KnowledgeGap.Unknown, KnowledgeBase.Create(TestSighi.Load()).GapOf("blubber ohne zucker", "Blubber ohne Zucker"));
}
