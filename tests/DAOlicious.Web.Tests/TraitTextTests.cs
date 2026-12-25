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

        Assert.Equal("egg", en.TraitWord(FoodTraits.Egg));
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

    [Fact]
    public void EverySingleTrait_HasAWord_InEveryLanguage()
    {
        // A new trait must be wired up once in TraitText.TraitWord; the enum name never reaches the reader.
        var single = Enum.GetValues<FoodTraits>().Where(f => long.IsPow2((long)f)).ToList();
        Assert.NotEmpty(single);
        foreach (var lang in UiLanguage.All)
        {
            var t = Texts.For(lang);
            foreach (var trait in single)
            {
                var word = t.TraitWord(trait);
                Assert.False(string.IsNullOrWhiteSpace(word), $"{lang.Code}: {trait}");
                Assert.Equal(t[$"Trait.{trait}"], word);
            }
        }
    }

    [Fact]
    public void Catalogue_OffersEveryTraitOnce_ExceptDietOnly()
    {
        // ADR 0029: one catalogue; a new trait without an entry would be unreachable on the person page.
        FoodTraits[] dietOnly = [FoodTraits.Meat, FoodTraits.Insects, FoodTraits.Honey, FoodTraits.AnimalRennet];
        var single = Enum.GetValues<FoodTraits>().Where(f => long.IsPow2((long)f)).Except(dietOnly).Order();

        Assert.Equal(TraitText.Choices.Length, TraitText.Choices.Distinct().Count());
        Assert.Equal(single, TraitText.Choices.Order());
        Assert.All(TraitText.Common, t => Assert.Contains(t, TraitText.Choices));
    }

    [Fact]
    public void Catalogue_ListsFamilyMembers_OnlyUnderTheirParent()
    {
        var listed = TraitText.Groups.SelectMany(g => g.Traits).ToList();

        Assert.Contains(FoodTraits.TreeNuts, listed);
        Assert.DoesNotContain(FoodTraits.Hazelnut, listed);
        Assert.Equal(TraitText.SingleNuts, TraitText.Members(FoodTraits.TreeNuts));
        Assert.Empty(TraitText.Members(FoodTraits.Gluten));
        var nuts = Array.IndexOf(TraitText.Choices, FoodTraits.TreeNuts);
        Assert.Equal(FoodTraits.Almond, TraitText.Choices[nuts + 1]);
    }

    [Fact]
    public void SinglePulses_FollowLegumes_WithTheirOwnLine()
    {
        Assert.Equal(TraitText.SingleLegumes, TraitText.Members(FoodTraits.Legumes));
        Assert.Equal(LegumeKinds.All, TraitText.SingleLegumes.Aggregate(FoodTraits.None, (all, t) => all | t));
        Assert.Equal("People.Allergies.SingleLegumes", TraitText.MembersHint(FoodTraits.Legumes)?.Key);
    }

    [Fact]
    public void PineNuts_AreNoNutMember_AndCarryTheirHint()
    {
        // Seeds, not tree nuts: never indented under "nuts", and the hint says "nuts" does not cover them.
        Assert.DoesNotContain(FoodTraits.PineNuts, TraitText.Members(FoodTraits.TreeNuts));
        Assert.Contains(FoodTraits.PineNuts, TraitText.Choices);
        Assert.Equal("People.Allergies.PineNuts.Hint", TraitText.Hint(FoodTraits.PineNuts)?.Key);
        Assert.Equal("People.Allergies.TreeNuts.Hint", TraitText.Hint(FoodTraits.TreeNuts)?.Key);
    }

    [Fact]
    public void Wheat_IsItsOwnChoice_WithTheCoeliacHint()
    {
        // A wheat allergy is not coeliac disease: its own chip, not under gluten, and a hint that says so.
        Assert.Contains(FoodTraits.Wheat, TraitText.Choices);
        Assert.Empty(TraitText.Members(FoodTraits.Gluten));
        Assert.Equal("People.Allergies.Wheat.Hint", TraitText.Hint(FoodTraits.Wheat)?.Key);
    }

    [Fact]
    public void Rye_IsItsOwnChoice_WithTheCoeliacHint()
    {
        Assert.Contains(FoodTraits.Rye, TraitText.Choices);
        Assert.Contains(FoodTraits.Rye, TraitText.Groups[^1].Traits);
        Assert.Contains(FoodTraits.Rye, TraitText.Traceable);
        Assert.Equal("People.Allergies.Rye.Hint", TraitText.Hint(FoodTraits.Rye)?.Key);
    }

    [Fact]
    public void Buckwheat_IsAChoiceUnderOther_AndCarriesItsHint()
    {
        // Gluten-free and no EU label allergen: offered on its own, never under gluten.
        Assert.Contains(FoodTraits.Buckwheat, TraitText.Choices);
        Assert.Contains(FoodTraits.Buckwheat, TraitText.Groups[^1].Traits);
        Assert.Equal("People.Allergies.Buckwheat.Hint", TraitText.Hint(FoodTraits.Buckwheat)?.Key);
    }

    [Fact]
    public void LatexFruits_IsAChoiceUnderOther_WithoutACookedOrTracesSwitch()
    {
        // Heat does not help for all four foods, and no label warns about a banana.
        Assert.Contains(FoodTraits.LatexFruits, TraitText.Groups[^1].Traits);
        Assert.Equal("People.Allergies.LatexFruits.Hint", TraitText.Hint(FoodTraits.LatexFruits)?.Key);
        Assert.DoesNotContain(FoodTraits.LatexFruits, TraitText.HeatLabile);
        Assert.DoesNotContain(FoodTraits.LatexFruits, TraitText.Traceable);
    }

    [Fact]
    public void LtpFoods_IsAChoiceUnderOther_WithoutACookedOrTracesSwitch()
    {
        // Heat does not break these proteins down, and no label warns about a peach.
        Assert.Contains(FoodTraits.LtpFoods, TraitText.Groups[^1].Traits);
        Assert.Equal("People.Allergies.LtpFoods.Hint", TraitText.Hint(FoodTraits.LtpFoods)?.Key);
        Assert.DoesNotContain(FoodTraits.LtpFoods, TraitText.HeatLabile);
        Assert.DoesNotContain(FoodTraits.LtpFoods, TraitText.Traceable);
    }

    [Fact]
    public void Salicylates_CarryTheirCertaintyHint()
    {
        // Less certain data than the histamine list: one quiet line under the chip (idea from #198).
        Assert.Contains(FoodTraits.Salicylates, TraitText.Choices);
        Assert.Equal("People.Allergies.Salicylates.Hint", TraitText.Hint(FoodTraits.Salicylates)?.Key);
    }

    [Fact]
    public void FodmapGroups_ShareOneCertaintyHint_ShownOncePerBlock()
    {
        // Fructans, GOS and the polyols carry one shared note; fructose keeps none (idea from #393).
        FoodTraits[] sugars = [FoodTraits.Fructose, FoodTraits.Sorbitol, FoodTraits.Fructans, FoodTraits.Gos, FoodTraits.Mannitol];
        Assert.Null(TraitText.Hint(FoodTraits.Fructose));

        var hints = TraitText.HintsFor(sugars);

        var (hint, traits) = Assert.Single(hints);
        Assert.Equal("People.Allergies.Fodmap.Hint", hint.Key);
        Assert.Equal([FoodTraits.Sorbitol, FoodTraits.Fructans, FoodTraits.Gos, FoodTraits.Mannitol], traits);
    }

    [Fact]
    public void HintsFor_KeepsOwnHintsApart_InBlockOrder()
    {
        var hints = TraitText.HintsFor([FoodTraits.PineNuts, FoodTraits.Pork, FoodTraits.Salicylates, FoodTraits.Gos, FoodTraits.Nickel]);

        Assert.Equal(
            ["People.Allergies.PineNuts.Hint", "People.Allergies.Salicylates.Hint", "People.Allergies.Fodmap.Hint", "People.Allergies.Nickel.Hint"],
            hints.Select(h => h.Hint.Key));
        Assert.Empty(TraitText.HintsFor([FoodTraits.Pork, FoodTraits.Fructose]));
    }

    [Fact]
    public void Catalogue_GroupTitles_ExistInEveryLanguage()
    {
        foreach (var lang in UiLanguage.All)
        {
            var t = Texts.For(lang);
            Assert.All(TraitText.Groups, g => Assert.NotEqual(g.Title.Key, t.Text(g.Title)));
        }
    }

    [Fact]
    public void EveryGroup_CanShow_ForAPersonWithNothingChosen()
    {
        // Common chips are left out of the groups; a group made only of them would never show.
        Assert.All(TraitText.Groups, g => Assert.True(
            g.Traits.Any(t => !TraitText.Common.Contains(t) || TraitText.Members(t).Count > 0),
            g.Title.Key));
    }

    /// <summary>
    /// "How we rate" in the settings names every kind of trait a person can choose, so the text
    /// does not fall behind the person page again.
    /// </summary>
    [Theory]
    [InlineData("de")]
    [InlineData("en")]
    [InlineData("es")]
    [InlineData("gsw-zh")]
    [InlineData("gsw-be")]
    public void AboutText_NamesEveryKindOfTrait(string code)
    {
        var t = Texts.For(UiLanguage.Find(code)!);
        var about = t["About.Text"];

        foreach (var key in (string[])["Trait.Salicylates", "Trait.Nickel", "Trait.Nightshades", "Trait.Legumes"])
        {
            Assert.Contains(t[key], about, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("FODMAP", about, StringComparison.Ordinal);
    }
}
