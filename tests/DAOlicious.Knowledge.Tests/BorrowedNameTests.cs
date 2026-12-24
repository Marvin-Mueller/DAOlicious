using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Names that borrow the word of a food they do not hold (backlog borrowed-names-rest).</summary>
public class BorrowedNameTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    [Theory]
    [InlineData("Erdnuss-Butter", "Erdnussbutter")]
    [InlineData("Erdnuss Butter", "Erdnussbutter")]
    [InlineData("Bio-Erdnuss-Butter", "Erdnussbutter")]
    [InlineData("Bio Erdnussbutter", "Erdnussbutter")]
    [InlineData("cremige Erdnussbutter", "Erdnussbutter")]
    [InlineData("Kakao-Butter", "Kakaobutter")]
    [InlineData("Bier-Hefe", "Bierhefe")]
    [InlineData("Kirsch-Essig", "Kirschessig")]
    [InlineData("Kirsch Essig", "Kirschessig")]
    [InlineData("Kirsch-Saft", "Kirschsaft")]
    [InlineData("Kirsch-Tomaten", "Kirschtomaten")]
    [InlineData("Kirsch-Konfitüre", "Kirschkonfitüre")]
    [InlineData("Karotten-Gravlax", "Karottenlachs")]
    [InlineData("Möhren-Graved-Lachs", "Karottenlachs")]
    [InlineData("Rüeblilachs", "Karottenlachs")]
    [InlineData("Karottenräucherlachs", "Karottenlachs")]
    [InlineData("Ochsenherz-Tomaten", "Tomaten")]
    [InlineData("Ochsenherz-Kohl", "Ochsenherzkohl")]
    [InlineData("Ochsenherz Kohl", "Ochsenherzkohl")]
    [InlineData("Bier-Hefe-Flocken", "Bierhefe")]
    [InlineData("Bierhefe-Tabletten", "Bierhefe")]
    [InlineData("Bierhefe Kapseln", "Bierhefe")]
    [InlineData("Bierhefe-Kapseln", "Bierhefe")]
    [InlineData("Bierhefegranulat", "Bierhefe")]
    [InlineData("Bier-Hefe-Würfel", "Bierhefe")]
    [InlineData("Bierhefe Dragees", "Bierhefe")]
    [InlineData("Kirsch-Tomätchen", "Kirschtomaten")]
    [InlineData("Schoko-Linsen-Plätzchen", "Schokolinsenplätzchen")]
    public void EverySpelling_IsTheSameFood(string name, string expected) => Assert.Equal(Rating(expected), Rating(name));

    [Theory]
    [InlineData("Erdnuss-Butter", FoodTraits.Milk)]
    [InlineData("Kakao-Butter", FoodTraits.Milk)]
    [InlineData("Bierhefe", FoodTraits.Alcohol)]
    [InlineData("Bierhefeflocken", FoodTraits.Alcohol)]
    [InlineData("Bierhefe, getrocknet", FoodTraits.Alcohol)]
    [InlineData("Bierhefe frisch", FoodTraits.Alcohol)]
    [InlineData("Bierhefe (Reformhaus)", FoodTraits.Alcohol)]
    [InlineData("Bierhefeflocken zum Bestreuen", FoodTraits.Alcohol)]
    [InlineData("Bierhefe und Salz", FoodTraits.Alcohol)]
    [InlineData("Kirsch-Tomätchen", FoodTraits.Alcohol)]
    [InlineData("Kirsch-Essig", FoodTraits.Alcohol)]
    [InlineData("Karottenlachs", FoodTraits.Fish)]
    [InlineData("Karotten-Gravlax mit Dill", FoodTraits.Fish)]
    [InlineData("Ochsenherzkohl", FoodTraits.Nightshades)]
    [InlineData("Ochsenherzkohl", FoodTraits.Meat)]
    [InlineData("Ochsenherztomaten", FoodTraits.Meat)]
    [InlineData("Tomaten (z. B. Ochsenherz)", FoodTraits.Meat)]
    [InlineData("Schoko-Linsen-Plätzchen", FoodTraits.Lentil)]
    public void BorrowedWord_BringsNothing(string name, FoodTraits trait)
    {
        var match = Matcher.Match(name, "100 g " + name);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & trait);
    }

    [Theory]
    [InlineData("Erdnuss, Butter", FoodTraits.Peanut | FoodTraits.Milk)]
    [InlineData("Erdnuss - Butter", FoodTraits.Peanut | FoodTraits.Milk)]
    [InlineData("Erdnuss-Butterkekse", FoodTraits.Peanut | FoodTraits.Milk)]
    [InlineData("Kakao, Butter", FoodTraits.Milk)]
    [InlineData("Walnuss-Butter", FoodTraits.Walnut | FoodTraits.Milk)]
    [InlineData("Bierhefe", FoodTraits.Gluten)]
    [InlineData("Bier, Hefe", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bier Hefe", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bierhefeweizen", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bier-Hefeweizen", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bierhefe Weizen", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bier-Hefezopf", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bier-Hefe-Brot", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bierhefeteig", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bierhefe-Teig", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bierhefe Teig", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bier-Hefe-Teig", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bierhefe Weisse", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bier-Hefe Brand", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bierhefe Getränk", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bierhefe Baguette", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bier-Hefe Waffeln", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bierhefe Sauce", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bierhefeflocken Brot", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bierhefe Flocken Brot", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bierhefepulver Teig", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Bierhefe frisch Dunkel", FoodTraits.Gluten | FoodTraits.Alcohol)]
    [InlineData("Kakao Butter", FoodTraits.Milk)]
    [InlineData("Kirsch, Essig", FoodTraits.Alcohol)]
    [InlineData("Zuger Kirsch-Torte", FoodTraits.Alcohol)]
    [InlineData("Kirsch-Likör", FoodTraits.Alcohol)]
    [InlineData("Karotten, Lachs", FoodTraits.Fish)]
    [InlineData("Karotten-Lachs", FoodTraits.Fish)]
    [InlineData("Randen-Gravlax", FoodTraits.Fish)]
    [InlineData("Karotten-Gravlax-Quiche", FoodTraits.Fish)]
    [InlineData("Linsen-Plätzchen", FoodTraits.Lentil)]
    [InlineData("Ochsenherz", FoodTraits.Nightshades)]
    [InlineData("Ochsen-Herz", FoodTraits.Meat)]
    public void RealFood_KeepsItsLoad(string line, FoodTraits expected) =>
        Assert.True(Matcher.Match(line, line).Contains.HasFlag(expected));

    [Fact]
    public void Ochsenherz_MayBeMeat() =>
        Assert.True(Matcher.Match("Ochsenherz", "1 Ochsenherz").MayContain.HasFlag(FoodTraits.Meat | FoodTraits.MammalMeat));

    [Theory]
    [InlineData("Ochsenherztomatensauce")]
    [InlineData("Ochsenherztomatensalat")]
    [InlineData("Ochsenherztomatenscheiben")]
    [InlineData("Ochsenherztomätchen")]
    [InlineData("Ochsenherz Cocktailtomaten")]
    [InlineData("Ochsenherz-Cocktailtomaten")]
    [InlineData("Ochsenherz Strauchtomaten")]
    [InlineData("Fleischtomaten Ochsenherz")]
    [InlineData("Fleischtomaten, z.B. Ochsenherz")]
    [InlineData("Fleischtomaten (z. B. Ochsenherz)")]
    [InlineData("Cocktailtomaten (z.B. Ochsenherz)")]
    [InlineData("Strauchtomaten oder Ochsenherz")]
    [InlineData("Tomaten (Sorte: Ochsenherz)")]
    [InlineData("Tomaten der Sorte Ochsenherz")]
    [InlineData("Tomaten \"Ochsenherz\"")]
    [InlineData("Tomaten (z.B. Roma oder Ochsenherz)")]
    public void OchsenherzNamedWithTheTomato_IsTheTomato(string line)
    {
        var match = Matcher.Match(line, "2 " + line);

        Assert.True(match.Contains.HasFlag(FoodTraits.Nightshades));
        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & (FoodTraits.Meat | FoodTraits.MammalMeat));
    }

    [Theory]
    [InlineData("strauchtomaten oder ochsenherz")]
    [InlineData("tomaten oder ochsenherz")]
    [InlineData("reife tomaten oder ochsenherz")]
    [InlineData("kirsch-tomätchen oder ochsenherz")]
    public void OchsenherzAsTheOtherVariety_IsTheTomatoToo(string name)
    {
        var profile = Kb.LookupProfile(name, "2 " + name);

        Assert.NotNull(profile);
        Assert.True(profile.Contains.HasFlag(FoodTraits.Nightshades));
        Assert.Equal(FoodTraits.None, (profile.Contains | profile.MayContain) & (FoodTraits.Meat | FoodTraits.MammalMeat));
        Assert.Equal(Kb.LookupProfile("tomaten", "2 tomaten")?.Histamine.Class, profile.Histamine.Class);
        Assert.Equal(Kb.GapOf("tomaten", "2 tomaten"), Kb.GapOf(name, "2 " + name));
    }

    [Fact]
    public void OchsenherzOrAnotherFood_StaysAChoice() =>
        Assert.True(Kb.LookupProfile("gurken oder ochsenherz", "gurken oder ochsenherz")!.MayContain.HasFlag(FoodTraits.Meat));

    [Theory]
    [InlineData("Tomaten und Ochsenherz")]
    [InlineData("Tomatensauce mit Ochsenherz")]
    [InlineData("Ochsenherz in Tomatensauce")]
    public void OchsenherzNextToATomato_MayBeMeat(string line) =>
        Assert.True(Matcher.Match(line, line).MayContain.HasFlag(FoodTraits.Meat));

    [Theory]
    [InlineData("Karottenlachs")]
    [InlineData("Karotten-Gravlax")]
    public void CuredCarrot_MayHoldSoySauce(string name)
    {
        var match = Matcher.Match(name, "200 g " + name);

        Assert.True(match.Contains.HasFlag(FoodTraits.BirchPollenFoods));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Soy | FoodTraits.Gluten | FoodTraits.Wheat));
    }

    [Theory]
    [InlineData("Karottenlachs")]
    [InlineData("Karotten-Gravlax")]
    public void CuredCarrot_LeavesItsHistamineOpen(string name) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(name, "200 g " + name));

    [Theory]
    [InlineData("Broth", FoodTraits.None)]
    [InlineData("Chicken broth", FoodTraits.Meat)]
    [InlineData("Bone broth", FoodTraits.Meat)]
    [InlineData("Beef broth", FoodTraits.Meat | FoodTraits.MammalMeat)]
    [InlineData("Vegetable broth", FoodTraits.None)]
    [InlineData("Fish broth", FoodTraits.Fish)]
    public void Broth_IsStock_NoBread(string name, FoodTraits certain)
    {
        var match = Matcher.Match(name, "500 ml " + name);

        Assert.Equal(certain, match.Contains);
        Assert.True(match.MayContain.HasFlag(FoodTraits.Celery | FoodTraits.Gluten));
        Assert.False(match.MayContain.HasFlag(FoodTraits.Sesame));
        Assert.Equal(Histamine("Brühe"), Histamine(name));
    }

    [Theory]
    [InlineData("Cashewbutter", "Cashewmus")]
    [InlineData("Mandelbutter", "Mandelmus")]
    [InlineData("Walnussbutter", "Walnuss")]
    [InlineData("Bierhefetabletten", "Bierhefe")]
    [InlineData("Bierhefe-Extrakt", "Hefeextrakt")]
    [InlineData("Tomätchen", "Tomate")]
    [InlineData("Ochsenherztomätchen", "Tomate")]
    [InlineData("Datteltomätchen", "Tomate")]
    public void ProductOfAFood_HasItsHistamine(string name, string food) => Assert.Equal(Histamine(food), Histamine(name));

    /// <summary>A food the demo list does not have reads as well tolerated, like in a profile that only knows its allergens.</summary>
    private static ToleranceClass Histamine(string name) => Kb.LookupProfile(name, name)?.Histamine.Class ?? ToleranceClass.WellTolerated;

    private static (FoodTraits, FoodTraits, LactoseLoad?, ToleranceClass?, KnowledgeGap) Rating(string name)
    {
        var profile = Kb.LookupProfile(name, name);
        var match = Matcher.Match(name, name);
        return (match.Contains, match.MayContain, profile?.Lactose.Load, profile?.Histamine.Class, Kb.GapOf(name, name));
    }
}
