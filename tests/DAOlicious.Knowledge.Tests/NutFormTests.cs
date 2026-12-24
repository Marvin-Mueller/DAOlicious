using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Kernels, pieces, slivers, flakes and flour of a nut are the nut (NutForms.cs): same swaps, same
/// histamine rating, and never the wheat of "mehl" or "griess".
/// </summary>
public class NutFormTests
{
    private const FoodTraits Wheat = FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Fructans;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("haselnusskerne", "haselnuss")]
    [InlineData("gehackte haselnusskerne", "haselnuss")]
    [InlineData("haselnussblättchen", "haselnuss")]
    [InlineData("haselnuss-stücke", "haselnuss")]
    [InlineData("mandelblättchen", "mandel")]
    [InlineData("mandelstifte", "mandel")]
    [InlineData("mandelsplitter", "mandel")]
    [InlineData("cashewkerne", "cashew")]
    [InlineData("cashewnusskerne", "cashew")]
    [InlineData("pistazienkerne", "pistazie")]
    [InlineData("pekannusshälften", "pekannuss")]
    [InlineData("paranusskerne", "paranuss")]
    [InlineData("macadamianusskerne", "macadamianuss")]
    [InlineData("walnussstückchen", "walnuss")]
    [InlineData("baumnussmehl", "walnuss")]
    [InlineData("erdnusskerne", "erdnuss")]
    [InlineData("walnuss kerne", "walnuss")]
    [InlineData("haselnuss kerne", "haselnuss")]
    [InlineData("cashew kerne", "cashew")]
    [InlineData("mandel kerne", "mandel")]
    [InlineData("mandel blättchen", "mandel")]
    [InlineData("mandel stifte", "mandel")]
    [InlineData("mandelflocken", "mandel")]
    [InlineData("haselnussflocken", "haselnuss")]
    [InlineData("walnusskern-stücke", "walnuss")]
    [InlineData("cashewkern-bruch", "cashew")]
    [InlineData("walnusskerne natur", "walnuss")]
    [InlineData("cashewkerne natur", "cashew")]
    [InlineData("mandelblättchen natur", "mandel")]
    [InlineData("mandel - blättchen", "mandel")]
    [InlineData("mandel- blättchen", "mandel")]
    [InlineData("haselnuss - kerne", "haselnuss")]
    [InlineData("cashew – kerne", "cashew")]
    public void Shape_HasTheSwapsTraitsAndRatingOfItsNut(string shape, string nut)
    {
        foreach (var context in new[] { CookingContext.Baking, CookingContext.RawTopping, CookingContext.Any })
        {
            Assert.Equal(Swaps(nut, context), Swaps(shape, context));
        }

        Assert.NotEmpty(Swaps(shape, CookingContext.RawTopping));
        var expected = Kb.LookupProfile(nut, nut)!;
        var actual = Kb.LookupProfile(shape, shape)!;
        Assert.Equal(expected.Contains, actual.Contains);
        Assert.Equal(expected.Histamine, actual.Histamine);
        Assert.Equal(Kb.GapOf(nut, nut), Kb.GapOf(shape, shape));
    }

    [Theory]
    [InlineData("pistazienmehl", FoodTraits.Pistachio)]
    [InlineData("cashewmehl", FoodTraits.Cashew)]
    [InlineData("pekannussmehl", FoodTraits.Pecan)]
    [InlineData("nussmehl", FoodTraits.TreeNuts)]
    [InlineData("mandelgriess", FoodTraits.Almond)]
    [InlineData("haselnussgrieß", FoodTraits.Hazelnut)]
    [InlineData("erdnussmehl", FoodTraits.Peanut)]
    [InlineData("mandel mehl", FoodTraits.Almond)]
    [InlineData("walnussmehl-mischung", FoodTraits.Walnut)]
    [InlineData("walnussmehlmischung", FoodTraits.Walnut)]
    [InlineData("haselnussmehl und walnussmehl", FoodTraits.Hazelnut | FoodTraits.Walnut)]
    [InlineData("haselnussmehl oder walnussmehl", FoodTraits.Hazelnut | FoodTraits.Walnut)]
    public void GroundNuts_CarryTheNut_AndNoWheat(string name, FoodTraits nut)
    {
        var profile = Kb.LookupProfile(name, name)!;

        Assert.True(profile.Contains.HasFlag(nut));
        Assert.Equal(FoodTraits.None, (profile.Contains | profile.MayContain) & WheatBeyondTheNut(profile.Contains));
        Assert.DoesNotContain(Swaps(name, CookingContext.Baking), s => s.StartsWith("Glutenfreie", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("mandelgriess", "mandelmehl")]
    [InlineData("haselnussschrot", "haselnussmehl")]
    public void GroundNuts_GetTheSwapsOfNutFlour(string name, string flour) =>
        Assert.Equal(Swaps(flour, CookingContext.Baking), Swaps(name, CookingContext.Baking));

    [Theory]
    [InlineData("erdmandelmehl")]
    [InlineData("kokosnussmehl")]
    [InlineData("kokosnussstücke")]
    [InlineData("butternusskerne")]
    [InlineData("tigernussmehl")]
    [InlineData("tigernüsse")]
    [InlineData("tigernuss")]
    public void WhatOnlySoundsLikeANut_CarriesNone(string name) =>
        Assert.Equal(FoodTraits.None, TraitMatcher.LoadEmbedded().Match(name).Contains);

    [Theory]
    [InlineData("tigernüsse")]
    [InlineData("tigernussmehl")]
    [InlineData("erdmandelmehl")]
    public void TigerNuts_HaveCheckedAllergens(string name) =>
        Assert.False(Kb.GapOf(name, name) is KnowledgeGap.Allergens or KnowledgeGap.Unknown, Kb.GapOf(name, name).ToString());

    [Theory]
    [InlineData("walnusskern-butter", "walnuss-butter")]
    [InlineData("baumnusskern-joghurt", "walnuss-joghurt")]
    [InlineData("cashewkern-sahne", "cashew-sahne")]
    public void AFoodNamedAfterTheKernel_KeepsTheSwapsOfTheFood(string name, string withoutKernel) =>
        Assert.Superset(Swaps(withoutKernel, CookingContext.Any).ToHashSet(), Swaps(name, CookingContext.Any).ToHashSet());

    [Theory]
    [InlineData("50 g Mehl und Mandelstifte", "mehl und mandelstifte")]
    [InlineData("Mandeln Mehl", "mandeln mehl")]
    [InlineData("Pistazien Mehl", "pistazien mehl")]
    [InlineData("2 halbe Walnussecken", "halbe walnussecken")]
    [InlineData("halbe Baumnussstange", "halbe baumnussstange")]
    [InlineData("halbe Walnuss-Ecke", "halbe walnuss-ecke")]
    [InlineData("halbe Walnuss Ecke", "halbe walnuss ecke")]
    [InlineData("halbe Walnuss Ecken", "halbe walnuss ecken")]
    [InlineData("halbe Baumnuss Ecke", "halbe baumnuss ecke")]
    [InlineData("halbe Baumnuss Ecken", "halbe baumnuss ecken")]
    [InlineData("Mandelblättchen-Kekse", "mandelblättchen-kekse")]
    [InlineData("Mandelgriess Pudding", "mandelgriess pudding")]
    [InlineData("Mandel-Griess Pudding", "mandel-griess pudding")]
    [InlineData("Mandel Griess Pudding", "mandel griess pudding")]
    [InlineData("Haselnuss Griess Pudding", "haselnuss griess pudding")]
    [InlineData("Nuss-Griess Auflauf", "nuss-griess auflauf")]
    [InlineData("Pistazienmehl Kuchen", "pistazienmehl kuchen")]
    [InlineData("1 halbe Walnuss Eckli", "1 halbe walnuss eckli")]
    [InlineData("halbe Walnuss Eckchen", "halbe walnuss eckchen")]
    [InlineData("halbe Baumnuss Stängeli", "halbe baumnuss stängeli")]
    [InlineData("halbe Baumnuss Stangerl", "halbe baumnuss stangerl")]
    public void WheatNextToANut_Stays(string raw, string name) =>
        Assert.True(TraitMatcher.LoadEmbedded().Match(name, raw).Contains.HasFlag(Wheat | FoodTraits.TreeNuts));

    [Theory]
    [InlineData("walnusskern-mischung", "walnuss")]
    [InlineData("baumnusskern-mix", "walnuss")]
    [InlineData("walnussstücke-mix", "walnuss")]
    [InlineData("cashewkern-mischung", "cashew")]
    public void MixOfPieces_KeepsTheSwapsOfTheNut(string name, string nut) =>
        Assert.Equal(Swaps(nut, CookingContext.RawTopping), Swaps(name, CookingContext.RawTopping));

    [Theory]
    [InlineData("in rum eingelegte haselnusskerne", "alkohol")]
    [InlineData("rum-haselnusskerne", "alkohol")]
    public void Alcohol_RatesBeforeTheNut(string name, string food)
    {
        if (!TestSighi.HasFullList)
        {
            return;
        }

        Assert.Equal(Kb.LookupProfile(food, food)!.Histamine, Kb.LookupProfile(name, name)!.Histamine);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(name, name));
    }

    [Theory]
    [InlineData("mortadella mit pistazienkernen", "mortadella")]
    [InlineData("mortadella-pistazienkerne", "mortadella")]
    [InlineData("salami mit pistazienkernen", "salami")]
    [InlineData("parmesan mit pistazienkernen", "parmesan")]
    [InlineData("parmesan mit gehackten haselnusskernen", "parmesan")]
    [InlineData("mortadella pistazienkerne", "mortadella")]
    [InlineData("parmesan + pistazienkerne", "parmesan")]
    [InlineData("cashew-pistazienkerne", "cashew")]
    [InlineData("cashew pistazienkerne", "cashew")]
    [InlineData("mandel-paranusskerne", "mandel")]
    [InlineData("brot mit salami-pistazienkernen", "salami")]
    [InlineData("brot mit mortadella pistazienkernen", "mortadella")]
    [InlineData("salami mit mandelkernen", "salami")]
    [InlineData("salami mit nusskernen", "salami")]
    [InlineData("parmesan mit mandelblättchen", "parmesan")]
    [InlineData("schokolade mit mandelsplittern", "mandel")]
    public void AFoodWithNutsInIt_IsNeverMilderThanTheFood(string name, string food)
    {
        if (!TestSighi.HasFullList)
        {
            return;
        }

        var expected = Kb.LookupProfile(food, food)!.Histamine;
        var actual = Kb.LookupProfile(name, name)!.Histamine;
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(food, food));
        Assert.True(actual.Class <= expected.Class, $"{name}: {actual.Class}, {food}: {expected.Class}");
        Assert.True(actual.Mechanisms.HasFlag(expected.Mechanisms));
        Assert.True(actual.FreshnessDependent || !expected.FreshnessDependent);
    }

    [Theory]
    [InlineData("blubber mit pistazienkernen")]
    [InlineData("blubber-pistazienkerne")]
    public void AnUnratedFoodWithMildNutsInIt_StaysAGap(string name) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(name, name));

    [Theory]
    [InlineData("bio-haselnusskerne", "haselnuss")]
    [InlineData("gehackte bio-pistazienkerne", "pistazie")]
    [InlineData("para-nusskerne", "paranuss")]
    [InlineData("cashew-nusskerne", "cashew")]
    [InlineData("tk-haselnusskerne", "haselnuss")]
    [InlineData("tk-cashewkerne", "cashew")]
    [InlineData("rauch-mandelkerne", "mandel")]
    [InlineData("salz-mandelkerne", "mandel")]
    [InlineData("piemont-haselnusskerne", "haselnuss")]
    [InlineData("geröstete gesalzene pistazienkerne", "pistazie")]
    [InlineData("ganze geschälte haselnusskerne", "haselnuss")]
    public void AWordThatDescribesTheNut_IsNoFoodInFront(string name, string nut)
    {
        Assert.Equal(Kb.LookupProfile(nut, nut)!.Histamine, Kb.LookupProfile(name, name)!.Histamine);
        Assert.Equal(Kb.GapOf(nut, nut), Kb.GapOf(name, name));
    }

    [Theory]
    [InlineData("muskatnuss mehl")]
    [InlineData("muskatnuss mehl und butter")]
    [InlineData("kalbsnuss mehl")]
    [InlineData("butternuss griess")]
    [InlineData("muskatnuss - mehl")]
    [InlineData("muskat nuss mehl")]
    [InlineData("kalbs nuss mehl")]
    [InlineData("butter nuss mehl")]
    [InlineData("vollkorn-nussmehl")]
    [InlineData("vollkorn nuss mehl")]
    [InlineData("vollkorn haselnuss mehl")]
    [InlineData("ruch-nussmehl")]
    [InlineData("mandeln - mehl")]
    [InlineData("muskatnuss-mehl")]
    [InlineData("kalbsnuss-mehl")]
    [InlineData("graham-nussmehl")]
    [InlineData("weissnussmehl")]
    [InlineData("weiss nussmehl")]
    [InlineData("vollwert-nussmehl")]
    [InlineData("vollkorn geröstetes nussmehl")]
    [InlineData("nussmehl 405")]
    [InlineData("pistazienmehl 550")]
    [InlineData("dinkel-nussmehl")]
    [InlineData("weizen nussmehl")]
    [InlineData("vollkorn- und nussmehl")]
    [InlineData("weiss- und pistazienmehl")]
    [InlineData("ruch- u. nussmehl")]
    [InlineData("hart- und mandelgriess")]
    [InlineData("vollkorn- und geröstetes cashewmehl")]
    [InlineData("ruch-, hasel- und pistazienmehl")]
    [InlineData("hart- und/oder mandelgriess")]
    [InlineData("vollkorn- und / oder pistazienmehl")]
    [InlineData("ruch- resp. nussmehl")]
    [InlineData("ruch- plus nussmehl")]
    [InlineData("ruch- wie auch nussmehl")]
    [InlineData("hart- wie auch mandelgriess")]
    [InlineData("vollkorn- oder auch fein gemahlenes pistazienmehl")]
    [InlineData("ruch-oder nussmehl")]
    [InlineData("nussmehl (type 405)")]
    [InlineData("nussmehl, type 405")]
    [InlineData("nussmehl (t55)")]
    [InlineData("pistazienmehl (550)")]
    [InlineData("mandelgriess fein pudding")]
    [InlineData("mandelgriess fein gemahlen pudding")]
    [InlineData("mandel griess für pudding")]
    public void WheatAfterWhatOnlyEndsInNuss_Stays(string name) =>
        Assert.True(TraitMatcher.LoadEmbedded().Match(name).Contains.HasFlag(Wheat), name);

    [Theory]
    [InlineData("walnuss mehl")]
    [InlineData("kokosnuss mehl")]
    [InlineData("nuss mehl")]
    [InlineData("mandelgriess geschält")]
    [InlineData("pistaziengriess ungesalzen")]
    [InlineData("butter mandel mehl")]
    [InlineData("vollkorn mandelmehl")]
    [InlineData("bio-nussmehl")]
    [InlineData("tk-haselnussmehl")]
    [InlineData("para-nussmehl")]
    [InlineData("gemahlenes nussmehl")]
    [InlineData("nussmehl 200 g")]
    [InlineData("nussmehl, 200 g")]
    [InlineData("nussmehl (100 g)")]
    [InlineData("erdnussmehl (100% erdnüsse)")]
    [InlineData("pistazienmehl, 100 % natur")]
    [InlineData("nussmehl (100,0 % nüsse)")]
    [InlineData("hasel- wie auch walnussmehl")]
    [InlineData("mandelgriess fein für pudding")]
    [InlineData("bio-pistazienmehl für eis")]
    [InlineData("hasel- und/oder walnussmehl")]
    [InlineData("mandel- und pistazienmehl")]
    [InlineData("kokos- und nussmehl")]
    [InlineData("hasel- und walnussmehl")]
    [InlineData("mandel-, hasel- und walnussmehl")]
    public void GroundNutWithASpaceOrADescription_HasNoWheat(string name)
    {
        var contains = TraitMatcher.LoadEmbedded().Match(name).Contains;

        Assert.Equal(FoodTraits.None, contains & WheatBeyondTheNut(contains));
    }

    /// <summary>Cashew and pistachio, or nuts that may be either, bring fructans of their own, so theirs say nothing about wheat.</summary>
    private static FoodTraits WheatBeyondTheNut(FoodTraits contains) =>
        (contains & (FoodTraits.Cashew | FoodTraits.Pistachio)) != FoodTraits.None
        || (contains.HasFlag(FoodTraits.TreeNuts) && (contains & TreeNutKinds.All) == FoodTraits.None)
            ? Wheat & ~FoodTraits.Fructans
            : Wheat;

    [Theory]
    [InlineData("halbe walnuss", 2)]
    [InlineData("halbe walnusskerne", 2)]
    [InlineData("halbe baumnusskerne", 2)]
    [InlineData("walnusskernhälften", 2)]
    [InlineData("walnusskern-hälften", 2)]
    [InlineData("baumnusskern-hälften", 2)]
    [InlineData("halbierte walnüsse", 4)]
    [InlineData("walnusskerne", 4)]
    public void CountedWalnuts_WeighAsWholeOrHalf(string name, int gramsPerPiece)
    {
        var swap = Assert.Single(Kb.FindAll(name, name, CookingContext.Baking), s => s.ToDisplay == "Gemahlene Kürbiskerne");

        Assert.Equal(gramsPerPiece, Assert.Single(swap.Units).Amount);
    }

    [Theory]
    [InlineData("mandel")]
    [InlineData("mandelmus")]
    [InlineData("mandelmehl")]
    [InlineData("ganze mandeln")]
    public void Almonds_TakeTheAlmondRowOfTheList_NotNutsInGeneral(string name)
    {
        if (!TestSighi.HasFullList)
        {
            return;
        }

        Assert.Equal(Kb.LookupProfile("mandeln", "")!.Histamine, Kb.LookupProfile(name, name)!.Histamine);
    }

    [Theory]
    [InlineData("para nuss", "paranuss")]
    [InlineData("pekan nuss", "pekannuss")]
    [InlineData("nuss öl", "öl")]
    [InlineData("gehackte nuss", "nüsse")]
    [InlineData("nüsse ohne mandelkerne", "nüsse")]
    [InlineData("nüsse ohne mandel", "nüsse")]
    [InlineData("soja-joghurt ohne mandeln", "soja-joghurt")]
    [InlineData("vollkorn-brot ohne nüsse", "vollkorn-brot")]
    [InlineData("mandel mehl", "mandeln")]
    [InlineData("mandel - mehl", "mandeln")]
    [InlineData("brot ohne zucker mit walnuss", "walnuss")]
    [InlineData("eis ohne milch walnuss", "walnuss")]
    [InlineData("brot ohne mehl aus walnüssen", "nüsse")]
    [InlineData("eis ohne milch-walnuss", "walnuss")]
    [InlineData("eis ohne milch walnüsse", "walnuss")]
    [InlineData("tomatensauce ohne zucker", "tomatensauce")]
    [InlineData("brot ohne zusatz von walnüssen", "brot")]
    [InlineData("brot ohne die walnüsse", "brot")]
    [InlineData("brot ohne gehackte mandeln", "brot")]
    [InlineData("brot ohne bio-cashew-nüsse", "brot")]
    [InlineData("brot ohne zugesetzte nüsse", "brot")]
    [InlineData("brot ohne andere nüsse", "brot")]
    [InlineData("brot ohne enthaltene nüsse", "brot")]
    [InlineData("brot ohne extra nüsse", "brot")]
    [InlineData("brot ohne halbe walnüsse", "brot")]
    [InlineData("brot ohne feine nüsse", "brot")]
    [InlineData("brot ohne diese nüsse", "brot")]
    [InlineData("brot ohne jede nuss", "brot")]
    [InlineData("brot ohne irgendwelche nüsse", "brot")]
    [InlineData("walnussstücke für guetzli", "walnuss")]
    [InlineData("kalbfleisch ohne knochen nuss", "kalbfleisch")]
    [InlineData("rindfleisch ohne knochen z.b. nuss", "rindfleisch")]
    [InlineData("schweinefleisch ohne knochen nuss", "schweinefleisch")]
    [InlineData("walnuss für guetzli", "walnuss")]
    [InlineData("mandelmehl für mürbeteig", "mandeln")]
    [InlineData("walnusskerne -", "walnuss")]
    public void Histamine_GoesByTheFoodTheNameMeans(string name, string food)
    {
        Assert.Equal(Kb.LookupProfile(food, food)?.Histamine, Kb.LookupProfile(name, name)?.Histamine);
        Assert.Equal(Kb.GapOf(food, food), Kb.GapOf(name, name));
    }

    [Theory]
    [InlineData("dinkel-nussmehl", "dinkelmehl")]
    [InlineData("dinkelnussmehl", "dinkelmehl")]
    public void GrainWithNuts_KeepsTheSwapsOfTheFlour(string name, string flour) =>
        Assert.Superset(Swaps(flour, CookingContext.Baking).ToHashSet(), Swaps(name, CookingContext.Baking).ToHashSet());

    [Theory]
    [InlineData("pistazie nuss")]
    [InlineData("schokolade nuss")]
    public void AnotherFoodBeforeNuss_IsNotNutsInGeneral(string name) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(name, name));

    [Theory]
    [InlineData("walnusskern-nudeln")]
    [InlineData("walnusskern ciabatta")]
    [InlineData("baumnusskern-brötchen")]
    [InlineData("walnussstücke-kekse")]
    [InlineData("walnussmehl kekse")]
    public void AFoodWithAStricterNutInFront_TakesTheRatingOfTheNut(string name)
    {
        if (!TestSighi.HasFullList)
        {
            return;
        }

        Assert.Equal(Kb.LookupProfile("walnuss", "")!.Histamine.Class, Kb.LookupProfile(name, name)!.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(name, name));
    }

    [Theory]
    [InlineData("pistazienkern-pesto", "pesto")]
    [InlineData("paranusskern-ciabatta", "ciabatta")]
    public void ANutShapeNoStricterThanTheFood_LeavesTheFoodsRating(string name, string food)
    {
        if (!TestSighi.HasFullList)
        {
            return;
        }

        Assert.Equal(Kb.LookupProfile(food, food)!.Histamine, Kb.LookupProfile(name, name)!.Histamine);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(name, name));
    }

    [Theory]
    [InlineData("müsli ohne haselnusskerne")]
    [InlineData("müsliriegel ohne mandelkerne")]
    [InlineData("müsliriegel ohne nüsse")]
    public void AnUnratedFoodWithoutNuts_IsNotRatedByTheNut(string name) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(name, name));

    /// <summary>Recipe lines come from imported pages, so no line may keep the rating busy.</summary>
    [Theory]
    [InlineData("brot ohne ", "gesalzenen ", "butter")]
    [InlineData("brot ohne ", "gehackten ", "walnuss butter")]
    [InlineData("ruch- und ", "gemahlenen ", "nussmehl")]
    [InlineData("", "ruch- und ", "nussmehl")]
    [InlineData("", "hasel- und ", "nussmehl")]
    [InlineData("", "hasel- oder ", "nussmehl")]
    [InlineData("", "mandel- und/oder ", "nussmehl")]
    [InlineData("", "hasel- wie auch ", "nussmehl")]
    [InlineData("nussmehl ", "fein ", "pudding")]
    public async Task ALongRowOfDescribingWords_IsRatedQuickly(string start, string word, string end)
    {
        var name = start + string.Concat(Enumerable.Repeat(word, 30)) + end;

        var gap = await Task.Run(() => Kb.GapOf(name, name)).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.True(Enum.IsDefined(gap));
    }

    private static List<string> Swaps(string name, CookingContext context) =>
        [.. Kb.FindAll(name, name, context).Where(s => !s.LabelCheck).Select(s => s.ToDisplay)];
}
