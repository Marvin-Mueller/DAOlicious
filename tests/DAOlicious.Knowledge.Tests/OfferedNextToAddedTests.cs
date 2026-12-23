using DAOlicious.Domain;
using Xunit;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Lines that offer a free-from kind ("bei Bedarf glutenfrei") and also leave something out or add
/// something ("mit oder ohne", "ohne ... inkl."): each of the two readings must survive the other.
/// </summary>
public sealed class OfferedNextToAddedTests
{
    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("nudeln mit oder ohne käse", "200 g Nudeln mit oder ohne Käse, bei Bedarf glutenfrei", FoodTraits.Gluten, FoodTraits.Milk)]
    [InlineData("nudeln mit oder ohne käse", "200 g Nudeln (evtl. vegan) mit oder ohne Käse", FoodTraits.Gluten, FoodTraits.Milk)]
    [InlineData("kekse mit oder ohne mandeln", "Kekse, wahlweise glutenfrei, mit oder ohne Mandeln", FoodTraits.Gluten, FoodTraits.Almond)]
    [InlineData("nudeln ohne ei inkl. käse", "Nudeln ohne Ei inkl. Käse, bei Bedarf glutenfrei", FoodTraits.Gluten | FoodTraits.Milk, FoodTraits.None)]
    [InlineData("nudeln ohne ei inkl. käse", "Nudeln ohne Ei inkl. Käse (auf Wunsch vegan)", FoodTraits.Gluten | FoodTraits.Milk, FoodTraits.None)]
    public void OfferFreesNothing_AndTheAddedFoodStays(string name, string line, FoodTraits contains, FoodTraits may)
    {
        var profile = Knowledge.LookupProfile(name, line)!;

        Assert.Equal(contains, profile.Contains & contains);
        Assert.Equal(may, profile.MayContain & may);
    }

    [Theory]
    [InlineData("reis ohne salz", "Reis ohne Salz, mit Tomaten, bei Bedarf vegan")]
    [InlineData("reis ohne salz", "Reis (ggf. glutenfrei) ohne Salz, mit Tomaten")]
    [InlineData("butter oder margarine ohne salz", "Butter oder evtl. laktosefreie Margarine ohne Salz, mit Tomaten")]
    [InlineData("butter oder evtl. vegane butter ohne salz", "Butter oder evtl. vegane Butter ohne Salz, mit Tomaten")]
    public void HistamineOutsideTheName_StaysNextToAnOffer(string name, string line)
    {
        Assert.NotEqual(ToleranceClass.WellTolerated, Knowledge.LookupProfile(name, line)!.Histamine.Class);
        Assert.DoesNotContain(Knowledge.FindAll(name, line, CookingContext.Any), s => s.Fixes?.Histamine is true);
    }

    [Theory]
    [InlineData("müsli mit oder ohne nüsse", "Müsli mit oder ohne Nüsse, bei Bedarf glutenfrei")]
    [InlineData("suppe ohne zucker inkl. nüsse", "Suppe ohne Zucker inkl. Nüsse, evtl. vegan")]
    public void ShownName_KeepsTheWordsOfTheRecipe(string name, string line) =>
        Assert.Equal(Knowledge.DisplayName(name), Knowledge.DisplayName(name, line));

    /// <summary>In small letters and without a joiner two foods look like one with a describing word.</summary>
    [Theory]
    [InlineData("käse hack (vegetarisch oder evtl. vegan)", FoodTraits.Meat)]
    [InlineData("butter milch (vegan oder evtl. pflanzlich)", FoodTraits.Milk)]
    public void TwoFoodsInSmallLetters_KeepTheirLoad(string line, FoodTraits load) =>
        Assert.Equal(load, Knowledge.LookupProfile(line, line)!.Contains & load);
}
