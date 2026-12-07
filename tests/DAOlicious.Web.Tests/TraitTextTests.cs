using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Tests;

public sealed class TraitTextTests
{
    [Fact]
    public void TraitName_CapitalisesSentenceForm_ForChips()
    {
        var en = Texts.For(UiLanguage.English);

        Assert.Equal("egg", en.Trait(FoodTraits.Egg));
        Assert.Equal("Egg", en.TraitName(FoodTraits.Egg));
        Assert.Equal("Milk protein", en.TraitName(FoodTraits.Milk));
    }

    [Fact]
    public void TraitName_KeepsGermanNouns_AndCapitalisesAdjectives()
    {
        var de = Texts.For(UiLanguage.German);

        Assert.Equal("Erdnüsse", de.TraitName(FoodTraits.Peanut));
        Assert.Equal("Tierisches Lab", de.TraitName(FoodTraits.AnimalRennet));
    }

    [Fact]
    public void TraitName_None_IsEmpty() =>
        Assert.Equal(string.Empty, Texts.For(UiLanguage.German).TraitName(FoodTraits.None));

    [Fact]
    public void TraitNames_ListsInDisplayOrder()
    {
        var es = Texts.For(UiLanguage.Spanish);

        Assert.Equal("Gluten, Huevo", es.TraitNames(FoodTraits.Egg | FoodTraits.Gluten));
    }
}
