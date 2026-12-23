namespace DAOlicious.Domain.Tests;

/// <summary>Kitchen card for eating out (ADR 0033): what to leave out and what to ask.</summary>
public class AllergyCardTests
{
    private static readonly IntoleranceSettings Nothing = new(false, false, true);

    private static List<string> Avoid(params IntoleranceSettings[] party) =>
        [.. AllergyCard.Compose(party).Where(i => i.Kind == CardItemKind.Avoid).Select(i => i.Key)];

    private static List<string> Ask(params IntoleranceSettings[] party) =>
        [.. AllergyCard.Compose(party).Where(i => i.Kind == CardItemKind.Ask).Select(i => i.Key)];

    [Fact]
    public void Compose_NoRestriction_IsEmpty() =>
        Assert.Empty(AllergyCard.Compose([Nothing]));

    [Fact]
    public void Compose_EmptyParty_IsEmpty() =>
        Assert.Empty(AllergyCard.Compose([]));

    [Fact]
    public void Compose_HistamineAndLactose_NamesBothAndTheirQuestions()
    {
        var items = AllergyCard.Compose([IntoleranceSettings.Default]);

        Assert.Equal([AllergyCard.Histamine, AllergyCard.Lactose], Avoid(IntoleranceSettings.Default));
        Assert.Equal(
            [AllergyCard.AskFishFresh, AllergyCard.AskFreshlyCooked, AllergyCard.AskWineVinegar,
             AllergyCard.AskCreamButter, AllergyCard.AskStock, AllergyCard.AskSauce],
            Ask(IntoleranceSettings.Default));
        Assert.Equal(CardItemKind.Avoid, items[0].Kind);
        Assert.Equal(CardItemKind.Ask, items[^1].Kind);
    }

    [Fact]
    public void Compose_StrictLactoseInTheParty_Wins()
    {
        var strict = Nothing with { LactoseActive = true, AvoidLowLactose = true };
        var normal = Nothing with { LactoseActive = true };

        Assert.Equal([AllergyCard.LactoseStrict], Avoid(normal, strict));
        Assert.Equal([AllergyCard.Lactose], Avoid(normal));
    }

    [Fact]
    public void Compose_Party_MergesWithoutDuplicates()
    {
        var gluten = Nothing with { Avoid = FoodTraits.Gluten };
        var glutenAndEgg = Nothing with { Avoid = FoodTraits.Gluten | FoodTraits.Egg };

        var items = AllergyCard.Compose([gluten, glutenAndEgg]);

        Assert.Equal(
            [AllergyCard.TraitKey(FoodTraits.Gluten), AllergyCard.TraitKey(FoodTraits.Egg)],
            Avoid(gluten, glutenAndEgg));
        Assert.Equal(items.Count, items.Distinct().Count());
        Assert.Contains(AllergyCard.AskFryer, Ask(gluten));
        Assert.Contains(AllergyCard.AskSeparate, Ask(gluten));
    }

    [Fact]
    public void Compose_Diet_IsOneLine_StrictestWins_AndCoversItsTraits()
    {
        var vegetarian = Nothing with { Diet = Diet.Vegetarian };
        var vegan = Nothing with { Diet = Diet.Vegan, Avoid = FoodTraits.Pork | FoodTraits.Sesame };

        Assert.Equal(
            [AllergyCard.DietKey(Diet.Vegan), AllergyCard.TraitKey(FoodTraits.Sesame), AllergyCard.TraitKey(FoodTraits.Pork),
             AllergyCard.TraitKey(FoodTraits.AnimalRennet)],
            Avoid(vegetarian, vegan));
    }

    [Theory]
    [InlineData(Diet.Vegetarian, FoodTraits.Fish)]
    [InlineData(Diet.Vegan, FoodTraits.Milk)]
    [InlineData(Diet.Vegan, FoodTraits.Egg)]
    public void Compose_DietNeverHidesAnAllergyOfAnotherPerson(Diet diet, FoodTraits allergy)
    {
        var dieter = Nothing with { Diet = diet };
        var allergic = Nothing with { Avoid = allergy };

        Assert.Contains(AllergyCard.TraitKey(allergy), Avoid(dieter, allergic));
        Assert.Contains(AllergyCard.DietKey(diet), Avoid(dieter, allergic));
    }

    [Fact]
    public void Compose_VeganWhoAlsoTickedEgg_NamesEggToo()
    {
        var vegan = Nothing with { Diet = Diet.Vegan, Avoid = FoodTraits.Egg };

        Assert.Equal([AllergyCard.DietKey(Diet.Vegan), AllergyCard.TraitKey(FoodTraits.Egg), AllergyCard.TraitKey(FoodTraits.AnimalRennet)], Avoid(vegan));
    }

    [Fact]
    public void IsMedical_DietAndChoicesAreNot()
    {
        Assert.False(AllergyCard.IsMedical(Nothing with { Diet = Diet.Vegan, Avoid = FoodTraits.Pork | FoodTraits.Alcohol }));
        Assert.True(AllergyCard.IsMedical(Nothing with { Avoid = FoodTraits.Celery }));
        Assert.True(AllergyCard.IsMedical(Nothing with { Avoid = FoodTraits.Legumes }));
        Assert.True(AllergyCard.IsMedical(Nothing with { LactoseActive = true }));
    }

    [Fact]
    public void Compose_NightshadesAndPork_AskWhereTheyHide()
    {
        Assert.Contains(AllergyCard.AskSauce, Ask(Nothing with { Avoid = FoodTraits.Nightshades }));
        Assert.Contains(AllergyCard.AskStock, Ask(Nothing with { Avoid = FoodTraits.Pork }));
    }

    [Fact]
    public void Compose_Fructans_AskAboutStockAndSauce()
    {
        var asked = Ask(Nothing with { Avoid = FoodTraits.Fructans });

        Assert.Contains(AllergyCard.AskStock, asked);
        Assert.Contains(AllergyCard.AskSauce, asked);
    }

    [Fact]
    public void Compose_VegetarianAllowingRennet_LeavesRennetOff()
    {
        var vegetarian = Nothing with { Diet = Diet.Vegetarian, AllowAnimalRennet = true };
        var strictVegetarian = Nothing with { Diet = Diet.Vegetarian };

        Assert.Equal([AllergyCard.DietKey(Diet.Vegetarian)], Avoid(vegetarian));
        Assert.Contains(AllergyCard.TraitKey(FoodTraits.AnimalRennet), Avoid(vegetarian, strictVegetarian));
    }

    [Fact]
    public void Compose_Nuts_CoverTheSingleNuts()
    {
        var nuts = Nothing with { Avoid = FoodTraits.TreeNuts };
        var hazelnut = Nothing with { Avoid = FoodTraits.Hazelnut };

        Assert.Equal([AllergyCard.TraitKey(FoodTraits.TreeNuts)], Avoid(nuts));
        Assert.Equal([AllergyCard.TraitKey(FoodTraits.Hazelnut)], Avoid(hazelnut));
        Assert.Equal([AllergyCard.TraitKey(FoodTraits.TreeNuts)], Avoid(nuts, hazelnut));
    }

    [Fact]
    public void Compose_Legumes_NameTheirAllergensToo()
    {
        var legumes = Nothing with { Avoid = FoodTraits.Legumes };

        var avoid = Avoid(legumes);

        Assert.Contains(AllergyCard.TraitKey(FoodTraits.Legumes), avoid);
        Assert.Contains(AllergyCard.TraitKey(FoodTraits.Peanut), avoid);
        Assert.Contains(AllergyCard.TraitKey(FoodTraits.Soy), avoid);
    }

    [Fact]
    public void Compose_IgnoresOwnNotToleratedWords()
    {
        var own = Nothing with { NotTolerated = ["Spinat"] };

        Assert.Empty(AllergyCard.Compose([own]));
    }

    [Fact]
    public void Compose_IsDeterministic()
    {
        var a = Nothing with { HistamineActive = true, Avoid = FoodTraits.Celery | FoodTraits.Mustard };
        var b = Nothing with { LactoseActive = true, Diet = Diet.Pescetarian };

        Assert.Equal(AllergyCard.Compose([a, b]), AllergyCard.Compose([b, a]));
    }

    [Fact]
    public void AllKeys_CoverEveryTraitAndAreUnique()
    {
        foreach (var trait in Enum.GetValues<FoodTraits>().Where(t => t != FoodTraits.None))
        {
            Assert.Contains(AllergyCard.TraitKey(trait), AllergyCard.AllKeys);
        }

        Assert.Equal(AllergyCard.AllKeys.Count, AllergyCard.AllKeys.Distinct().Count());
    }

    [Fact]
    public void Compose_EverySingleTrait_ReturnsOnlyKnownKeys()
    {
        foreach (var trait in AllergyCard.Traits)
        {
            var items = AllergyCard.Compose([Nothing with { Avoid = trait }]);

            Assert.All(items, i => Assert.Contains(i.Key, AllergyCard.AllKeys));
        }
    }

    [Fact]
    public void Compose_TracesToo_MarksOnlyThatAllergensLine()
    {
        var person = Nothing with { Avoid = FoodTraits.Gluten | FoodTraits.Hazelnut, TracesToo = FoodTraits.Hazelnut };

        Assert.Equal([AllergyCard.TraitKey(FoodTraits.Hazelnut)], Strict(person));
        Assert.Empty(Strict(person with { TracesToo = FoodTraits.None }));
    }

    [Fact]
    public void Compose_TracesToo_CountsOnlyForWhatItsPersonAvoids()
    {
        var stale = Nothing with { Avoid = FoodTraits.Egg, TracesToo = FoodTraits.Sesame };
        var sesame = Nothing with { Avoid = FoodTraits.Sesame };

        Assert.Empty(Strict(stale, sesame));
        Assert.Equal([AllergyCard.TraitKey(FoodTraits.Sesame)], Strict(stale, sesame with { TracesToo = FoodTraits.Sesame }));
    }

    [Fact]
    public void Compose_TracesToo_NutsLineTakesOverASingleNut()
    {
        var nuts = Nothing with { Avoid = FoodTraits.TreeNuts };
        var hazelnut = Nothing with { Avoid = FoodTraits.Hazelnut, TracesToo = FoodTraits.Hazelnut };

        Assert.Equal([AllergyCard.TraitKey(FoodTraits.TreeNuts)], Strict(nuts, hazelnut));
    }

    [Fact]
    public void Compose_TracesToo_FamilyCoversItsMembers_NotTheOtherWayRound()
    {
        var legumes = Nothing with { Avoid = FoodTraits.Legumes };

        Assert.Equal(
            [AllergyCard.TraitKey(FoodTraits.Peanut), AllergyCard.TraitKey(FoodTraits.Soy),
             AllergyCard.TraitKey(FoodTraits.Lupin), AllergyCard.TraitKey(FoodTraits.Legumes)],
            Strict(legumes with { TracesToo = FoodTraits.Legumes }));
        Assert.Equal(
            [AllergyCard.TraitKey(FoodTraits.Soy)],
            Strict(legumes with { Avoid = FoodTraits.Legumes | FoodTraits.Soy, TracesToo = FoodTraits.Soy }));
    }

    [Fact]
    public void Compose_TracesToo_AsksForSeparatePreparation()
    {
        var sulphites = Nothing with { Avoid = FoodTraits.Sulphites };

        Assert.DoesNotContain(AllergyCard.AskSeparate, Ask(sulphites));
        Assert.Contains(AllergyCard.AskSeparate, Ask(sulphites with { TracesToo = FoodTraits.Sulphites }));
    }

    private static List<string> Strict(params IntoleranceSettings[] party) =>
        [.. AllergyCard.Compose(party).Where(i => i.TracesToo).Select(i => i.Key)];
}
