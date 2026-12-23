using DAOlicious.Domain;
using Xunit;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// A free-from word the recipe only offers ("Mehl, bei Bedarf glutenfrei") frees nothing; the
/// lines of the golden set (traits-golden.txt) hold the everyday wordings.
/// </summary>
public sealed class OfferedFreeWordsTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();
    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("Mehl, {0} glutenfrei")]
    [InlineData("Mehl ({0} glutenfrei)")]
    [InlineData("Mehl, glutenfrei {0}")]
    [InlineData("Mehl (glutenfrei, {0})")]
    [InlineData("Mehl glutenfrei ({0})")]
    [InlineData("200 g {0} glutenfreies Mehl")]
    [InlineData("200 g ({0}) glutenfreies Mehl")]
    [InlineData("Mehl, {0} auch glutenfrei")]
    [InlineData("Mehl, {0} eine glutenfreie Mischung")]
    [InlineData("Mehl, {0} laktose- und glutenfrei")]
    [InlineData("Mehl, {0} vegan und glutenfrei")]
    public void OfferedGlutenFree_KeepsTheGluten(string line)
    {
        string[] offers =
        [
            "bei Bedarf", "nach Bedarf", "je nach Bedarf", "ggf.", "ggfs.", "gegebenenfalls", "evtl.", "eventuell", "falls nötig", "wenn gewünscht",
            "optional", "wahlweise", "auf Wunsch", "nach Wunsch", "nach Belieben", "bei Zöliakie", "bei Glutenunverträglichkeit",
        ];
        foreach (var written in offers.Select(o => line.Replace("{0}", o, StringComparison.Ordinal)))
        {
            Assert.True(Matcher.Match("mehl", written).Contains.HasFlag(FoodTraits.Gluten | FoodTraits.Wheat), written);
        }
    }

    [Theory]
    [InlineData("Mehl (nicht glutenfrei)")]
    [InlineData("Mehl (nicht unbedingt glutenfrei)")]
    [InlineData("Mehl (kein glutenfreies)")]
    [InlineData("Mehl (auch glutenfrei möglich)")]
    [InlineData("Mehl (glutenfrei möglich)")]
    [InlineData("Mehl, glutenfrei nicht nötig")]
    [InlineData("Mehl (nicht vegan und glutenfrei)")]
    [InlineData("Mehl (nicht glutenfrei, auch vegan)")]
    [InlineData("Mehl (gerne glutenfrei)")]
    [InlineData("Mehl (für Allergiker glutenfrei)")]
    [InlineData("Mehl oder nicht glutenfreies Mehl")]
    public void GlutenFreeIsPossibleOrNotMeant_KeepsTheGluten(string line) =>
        Assert.True(Matcher.Match("mehl", line).Contains.HasFlag(FoodTraits.Gluten));

    [Theory]
    [InlineData("mehl", "Mehl (glutenfrei)")]
    [InlineData("glutenfreies mehl", "200 g glutenfreies Mehl nach Bedarf")]
    [InlineData("glutenfreies mehl", "glutenfreies Mehl, bei Bedarf mehr")]
    [InlineData("nudeln", "Nudeln (glutenfrei), bei Bedarf mehr")]
    [InlineData("nudeln", "Nudeln (glutenfrei), evtl. etwas Salz")]
    [InlineData("nudeln", "Nudeln (glutenfrei) nach Bedarf")]
    [InlineData("glutenfreie nudeln", "evtl. glutenfreie Nudeln")]
    [InlineData("glutenfreies mehl", "Optional: glutenfreies Mehl zum Bestäuben")]
    [InlineData("mehl", "Mehl, laktosefrei und auch glutenfrei")]
    [InlineData("mehl", "Mehl (laktosefrei, auch glutenfrei)")]
    [InlineData("mehl", "Mehl, glutenfrei, nach Bedarf")]
    [InlineData("mehl", "Mehl (Type 405), glutenfrei, nach Belieben")]
    [InlineData("brot", "Brot (nicht vegan, glutenfrei)")]
    [InlineData("laktose- und glutenfreie kekse", "evtl. laktose- und glutenfreie Kekse")]
    public void CertainGlutenFree_StaysFree(string name, string line) =>
        Assert.False(Matcher.Match(name, line).Contains.HasFlag(FoodTraits.Gluten));

    [Theory]
    [InlineData("milch", "200 ml Milch, bei Bedarf laktosefrei")]
    [InlineData("rahm", "200 ml Rahm (evtl. laktosefrei)")]
    [InlineData("laktosefreie milch", "200 ml evtl. laktosefreie Milch")]
    [InlineData("ggf. laktosefreie milch", "200 ml ggf. laktosefreie Milch")]
    [InlineData("milch", "200 ml Milch (bei Laktoseintoleranz laktosefrei)")]
    public void OfferedLactoseFree_KeepsTheLactoseAndNamesTheSwap(string name, string line)
    {
        Assert.Equal(LactoseLoad.High, Knowledge.LookupProfile(name, line)!.Lactose.Load);
        var swaps = Knowledge.FindAll(name, line, CookingContext.Any);
        Assert.Contains(swaps, s => s.ToDisplay.StartsWith("Laktosefrei", StringComparison.Ordinal));
        Assert.All(swaps, s => Assert.Equal(name, s.FromCanonical));
    }

    [Fact]
    public void OfferedWord_IsNotPartOfTheShownName()
    {
        Assert.Equal("Mehl", Knowledge.DisplayName("glutenfreies mehl", "200 g evtl. glutenfreies Mehl"));
        Assert.Equal("Mehl", Knowledge.DisplayName("laktose- und glutenfreies mehl", "200 g evtl. laktose- und glutenfreies Mehl"));
        Assert.Equal("Vegane kekse", Knowledge.DisplayName("vegane und evtl. glutenfreie kekse", "200 g vegane und evtl. glutenfreie Kekse"));
        Assert.Equal(Knowledge.DisplayName("glutenfreies mehl"), Knowledge.DisplayName("glutenfreies mehl", "200 g glutenfreies Mehl"));
    }

    [Theory]
    [InlineData("butter", "Butter, bei Bedarf vegan", FoodTraits.Milk)]
    [InlineData("butter", "Butter (für Veganer: vegane Margarine)", FoodTraits.Milk)]
    [InlineData("hackfleisch", "Hackfleisch, wahlweise vegetarisch", FoodTraits.Meat)]
    [InlineData("honig", "Honig, wahlweise vegan", FoodTraits.Honey)]
    [InlineData("bier", "Bier, optional alkoholfrei", FoodTraits.Alcohol)]
    public void OtherFreeWords_FreeNothingEither(string name, string line, FoodTraits kept) =>
        Assert.True(Matcher.Match(name, line).Contains.HasFlag(kept));

    [Fact]
    public void OfferedExclusion_LeavesNothingOut()
    {
        Assert.True(Matcher.Match("müsli", "Müsli, bei Bedarf ohne Nüsse").MayContain.HasFlag(FoodTraits.TreeNuts));
        Assert.False(Matcher.Match("müsli", "Müsli ohne Nüsse").MayContain.HasFlag(FoodTraits.TreeNuts));
        Assert.True(Matcher.Match("müsli", "Müsli, bei Bedarf ohne Zucker mit Mandeln").Contains.HasFlag(FoodTraits.Almond));
    }

    /// <summary>An offer behind "oder" is an alternative of its own: whoever picks it gets the free-from food.</summary>
    [Theory]
    [InlineData("evtl.")]
    [InlineData("ggf.")]
    [InlineData("wahlweise")]
    [InlineData("bei bedarf")]
    [InlineData("bei bedarf auch")]
    [InlineData("bei zöliakie")]
    [InlineData("auch")]
    [InlineData("gerne")]
    public void OfferedAlternative_StaysAPickWithItsOwnLoad(string offer)
    {
        var flour = PickOf($"mehl oder {offer} glutenfreies mehl", "Glutenfreies mehl");
        Assert.False(flour.Contains.HasFlag(FoodTraits.Gluten));

        var butter = PickOf($"butter oder {offer} vegane butter", "Vegane butter");
        Assert.False(butter.Contains.HasFlag(FoodTraits.Milk));
        Assert.True(butter.MayContain.HasFlag(FoodTraits.Soy));

        var both = PickOf($"mehl oder {offer} laktose- und glutenfreies mehl", "Laktose- und glutenfreies mehl");
        Assert.False(both.Contains.HasFlag(FoodTraits.Gluten));
    }

    private static IntoleranceProfile PickOf(string name, string shown)
    {
        Assert.NotEqual(FoodTraits.None, Knowledge.LookupProfile(name, name)!.Contains & (FoodTraits.Gluten | FoodTraits.Milk));
        var pick = Assert.Single(
            Knowledge.FindAll(name, name, CookingContext.Any),
            s => s.Note == KnowledgeBase.EitherOrNote && s.ToDisplay == shown);
        return Knowledge.LookupProfile(pick.Fixes!.SubstituteKey!, pick.ToDisplay)!;
    }
}
