using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Dairy with a fruit, spice or honey in front keeps the lactose-free version of the dairy as a swap.</summary>
public class FlavouredDairySwapTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private static IReadOnlyList<Substitution> Swaps(string name) => Kb.FindAll(name, $"200 g {name}", CookingContext.Any);

    [Theory]
    [InlineData("bananenmilch", "Laktosefreie Milch")]
    [InlineData("bananenjoghurt", "Laktosefreier Joghurt")]
    [InlineData("bananenquark", "Laktosefreier Quark")]
    [InlineData("kiwijoghurt", "Laktosefreier Joghurt")]
    [InlineData("erdbeerjoghurt", "Laktosefreier Joghurt")]
    [InlineData("kirschquark", "Laktosefreier Quark")]
    [InlineData("melonenmilch", "Laktosefreie Milch")]
    [InlineData("honigjoghurt", "Laktosefreier Joghurt")]
    [InlineData("knoblauchbutter", "Laktosefreie Butter")]
    [InlineData("himbeersahne", "Laktosefreie Sahne")]
    public void FlavouredDairy_KeepsItsLactoseFreeVersion(string name, string expected) =>
        Assert.Contains(expected, Swaps(name).Select(s => s.ToDisplay));

    [Theory]
    [InlineData("haferjoghurt")]
    [InlineData("mandeljoghurt")]
    [InlineData("sojaquark")]
    [InlineData("erdnussjoghurt")]
    [InlineData("lupinenjoghurt")]
    [InlineData("kartoffelmilch")]
    [InlineData("kokosjoghurt")]
    public void DairyNamedAfterAPlantItMayBeMadeOf_GetsNone(string name) =>
        Assert.DoesNotContain(Swaps(name), s => s.ToDisplay.StartsWith("Laktosefrei", StringComparison.Ordinal));

    /// <summary>Only the lactose goes: a person who avoids banana for latex or ragweed pollen still gets it.</summary>
    [Fact]
    public void LactoseFreeVersion_LeavesWhatTheFruitBrings()
    {
        var fixes = Swaps("bananenmilch").First(s => s.ToDisplay == "Laktosefreie Milch").Fixes!;

        Assert.True(fixes.Lactose);
        Assert.False(fixes.Histamine);
        Assert.Equal(FoodTraits.None, fixes.RemovedTraits & (FoodTraits.LatexFruits | FoodTraits.RagweedPollenFoods | FoodTraits.Milk));
    }

    /// <summary>The bread of "Himbeerbrot" and the vinegar of "Honigessig" are other foods with other swaps.</summary>
    [Theory]
    [InlineData("himbeeressig")]
    [InlineData("bananenbrot")]
    [InlineData("kirschkuchen")]
    public void OtherFlavouredFoods_InheritNothingNew(string name) =>
        Assert.DoesNotContain(Swaps(name), s => s.ToDisplay.StartsWith("Laktosefrei", StringComparison.Ordinal));
}
