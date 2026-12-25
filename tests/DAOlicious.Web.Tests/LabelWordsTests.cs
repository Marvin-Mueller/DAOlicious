using DAOlicious.Domain;
using DAOlicious.Web.EatingOut;

namespace DAOlicious.Web.Tests;

/// <summary>Label words under the kitchen card (docs/features/travel-packs.md): data and the page block.</summary>
public sealed class LabelWordsTests : ProfileHostTestBase
{
    private static readonly LabelWords Words = LabelWords.Shared;

    [Fact]
    public void EveryCardLanguage_HasLabelWords()
    {
        Assert.Equal(
            AllergyCardTemplates.Shared.Languages.Select(l => l.Code),
            Words.Languages.Select(l => l.Code));
    }

    [Fact]
    public void Topics_AreKeysTheCardCanReturn_WithWordsAndOneSetPerLanguage()
    {
        var topicSets = Words.Languages.Select(l => string.Join(",", l.Topics.Keys.Order(StringComparer.Ordinal))).Distinct();
        _ = Assert.Single(topicSets);
        foreach (var lang in Words.Languages)
        {
            Assert.False(string.IsNullOrWhiteSpace(lang.MayContain), $"'may-contain' is missing in '{lang.Code}'.");
            foreach (var topic in lang.Topics.Values)
            {
                Assert.Contains(topic.Key, AllergyCard.AllKeys);
                Assert.NotEmpty(topic.WatchFor);
                Assert.All(topic.LookFor.Concat(topic.WatchFor.Select(w => w.Word)), w => Assert.False(string.IsNullOrWhiteSpace(w)));
            }
        }
    }

    [Fact]
    public void Glosses_AreKnownCategories()
    {
        var used = Words.Languages.SelectMany(l => l.Topics.Values).SelectMany(t => t.WatchFor)
            .Select(w => w.Gloss).OfType<string>().Distinct();
        Assert.All(used, g => Assert.Contains(g, LabelWords.Glosses));
    }

    [Fact]
    public void For_FollowsTheCard_StrictLactoseShowsButter_NormalDoesNot()
    {
        var normal = Words.For([new IntoleranceSettings(false, true, true)], "it")!;
        var strict = Words.For([new IntoleranceSettings(false, true, true, AvoidLowLactose: true)], "it")!;

        Assert.Equal(["avoid.lactose"], normal.Topics.Select(t => t.Key));
        Assert.DoesNotContain(normal.Topics[0].WatchFor, w => w.Word == "burro");
        Assert.Contains(strict.Topics[0].WatchFor, w => w.Word == "burro");
        Assert.Contains("senza lattosio", normal.Topics[0].LookFor);
        Assert.False(normal.ShowMayContain);
    }

    [Fact]
    public void For_Party_TakesEveryonesTopicsInCardOrder_AndMayContainForAllergens()
    {
        var histamine = new IntoleranceSettings(true, false, true);
        var gluten = new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Gluten);

        var words = Words.For([gluten, histamine], "fr")!;

        Assert.Equal(["avoid.histamine", "avoid.trait.Gluten"], words.Topics.Select(t => t.Key));
        Assert.Contains(words.Topics[0].WatchFor, w => w is { Word: "fumé", Gloss: "smoked" });
        Assert.True(words.ShowMayContain);
    }

    [Fact]
    public void EverySingleNut_PineNutsAndFodmapGroup_HasWordsInEveryLanguage()
    {
        const FoodTraits Wanted = TreeNutKinds.All | FoodTraits.PineNuts | Fodmap.Traits;
        foreach (var lang in Words.Languages)
        {
            Assert.All(
                AllergyCard.Traits.Where(t => Wanted.HasFlag(t)),
                t => Assert.Contains(AllergyCard.TraitKey(t), lang.Topics.Keys));
        }
    }

    [Fact]
    public void For_SingleNut_ShowsOnlyThatNut_AllNutsShowTheirOneTopic()
    {
        var walnut = Words.For([new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Walnut)], "de")!;
        var all = Words.For([new IntoleranceSettings(false, false, true, Avoid: FoodTraits.TreeNuts | FoodTraits.Walnut)], "de")!;

        var topic = Assert.Single(walnut.Topics);
        Assert.Equal(["Walnüsse", "Baumnüsse"], topic.WatchFor.Select(w => w.Word));
        Assert.True(walnut.ShowMayContain);
        Assert.Equal(["avoid.trait.TreeNuts"], all.Topics.Select(t => t.Key));
    }

    [Fact]
    public void For_FodmapGroups_ShowNoTracesNote_UnlessAnAllergenIsThereToo()
    {
        var fructans = new IntoleranceSettings(false, false, true, Avoid: FoodTraits.Fructans);
        var pineNuts = new IntoleranceSettings(false, false, true, Avoid: FoodTraits.PineNuts);

        var alone = Words.For([fructans], "it")!;

        Assert.Contains(Assert.Single(alone.Topics).WatchFor, w => w.Word == "inulina");
        Assert.False(alone.ShowMayContain);
        Assert.True(Words.For([fructans, pineNuts], "it")!.ShowMayContain);
    }

    [Fact]
    public void For_NothingToAvoidOrUnknownLanguage_ShowsNothing()
    {
        Assert.True(Words.For([new IntoleranceSettings(false, false, true)], "it")!.IsEmpty);
        Assert.Null(Words.For([IntoleranceSettings.Default], "nl"));
    }

    [Fact]
    public void For_DietOnly_HasNoWords()
    {
        Assert.True(Words.For([new IntoleranceSettings(false, false, true, Diet: Diet.Vegan)], "es")!.IsEmpty);
    }

    [Fact]
    public async Task Page_ShowsTheBlockInTheCardLanguage()
    {
        var html = await Client.GetStringAsync(new Uri("/eating-out?language=it", UriKind.Relative));

        Assert.Contains("data-tour=\"label-words\"", html, StringComparison.Ordinal);
        Assert.Contains("Auf Etiketten im Laden (Italiano)", html, StringComparison.Ordinal);
        Assert.Contains("<span lang=\"it\">stagionato</span>", html, StringComparison.Ordinal);
        Assert.Contains("gereift", html, StringComparison.Ordinal);
        Assert.Contains("Diese Wörter sind noch nicht geprüft.", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_InTheReadersOwnLanguage_DoesNotRepeatAWordAsItsTranslation()
    {
        var html = await Client.GetStringAsync(new Uri("/eating-out?language=de", UriKind.Relative));

        Assert.Contains("<span lang=\"de\">gereift</span>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<span class=\"word-tag__gloss\">gereift</span>", html, StringComparison.Ordinal);
    }
}
