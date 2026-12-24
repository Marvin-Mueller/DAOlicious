using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Never Green when nobody checked the allergens (ADR 0070): the histamine list says nothing about
/// them, so a food only it knows needs a trait entry or a place in allergen-free.json.
/// </summary>
public class AllergenFreeFoodsTests
{
    private const string Listed = """
        [
          { "name": "Zitrone", "canonical_name": "zitrone", "category": "FruitsNutsSeeds", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Drachenwurz", "canonical_name": "drachenwurz", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings(Listed, "[]"));

    private static readonly KnowledgeBase Full = KnowledgeBase.Create(TestSighi.Load());

    /// <summary>
    /// Aliases whose allergens depend on the product, so "not checked" is the honest answer:
    /// olive spreads often hold anchovies.
    /// </summary>
    private static readonly string[] DependOnTheProduct = ["olivenaufstrich", "olivenpaste", "tapenade"];

    [Theory]
    [InlineData("zitrone")]
    [InlineData("bio-zitrone")]
    [InlineData("zitronen, frisch gepresst")]
    [InlineData("limettenabrieb")] // food and form
    [InlineData("abgeriebene schale von 1 zitrone")]
    [InlineData("spitzkohl")] // end of a compound
    [InlineData("sushi-reis")]
    [InlineData("weisse kürbisse")]
    [InlineData("rote bete")] // two words, one food
    [InlineData("olivenöl extra vergine")]
    [InlineData("blätter basilikum")]
    [InlineData("naturreismehl")]
    [InlineData("agar-agar")]
    [InlineData("natriumcitrat")]
    [InlineData("neutrales öl")]
    [InlineData("frischen kräutern")] // "in Öl mit frischen Kräutern"
    [InlineData("getrocknetes basilikum")] // a word of the herbs' own
    [InlineData("morcheln, getrocknet")]
    [InlineData("salatgurke")]
    [InlineData("puderzucker")]
    [InlineData("gutes olivenöl")] // praise says nothing about what is in it
    [InlineData("bestes olivenöl")]
    [InlineData("gute bio-zitrone")]
    [InlineData("butternusskürbis")]
    [InlineData("butternuss-kürbis")]
    [InlineData("nusskürbis")]
    [InlineData("butterkohl")]
    [InlineData("butterrüben")]
    [InlineData("austernseitlinge")]
    [InlineData("eierkürbis")]
    [InlineData("bierrettich")]
    [InlineData("milchlattich")]
    [InlineData("hirschhornsalz")]
    [InlineData("buttersalat")]
    [InlineData("ungesüsste kokosmilch")]
    [InlineData("paella-reis")]
    [InlineData("kokosblütenzucker")]
    [InlineData("römersalatherzen")]
    [InlineData("hefewürfel")]
    [InlineData("nachos natur")]
    [InlineData("snackgurken")]
    [InlineData("snack-gurken")]
    [InlineData("salzwasser")]
    [InlineData("siedendes salzwasser")]
    [InlineData("grobkörniger rohzucker")]
    [InlineData("parfümreis")]
    [InlineData("popcorn-mais")]
    [InlineData("holl-rapsöl")]
    [InlineData("kernlose trauben")]
    [InlineData("weisse kernlose trauben")]
    [InlineData("orangenkonfitüre")]
    [InlineData("geschrotete leinsamen")]
    [InlineData("rosa grapefruit")]
    [InlineData("mittelfeiner maisgriess")]
    [InlineData("hydrolisierte maisstärke")]
    [InlineData("hydrolysierte maisstärke")]
    [InlineData("modifizierte maisstärke")]
    [InlineData("modifizierte wachsmaisstärke")]
    [InlineData("modifizierte tapiokastärke")]
    [InlineData("nicht kaltgepresstes olivenöl")]
    public void KnowsAPlainFood_InTheSpellingsOfARecipe(string name) => Assert.True(AllergenFreeFoods.Embedded.Contains(name));

    [Theory]
    [InlineData("")]
    [InlineData("frisch gehackt")] // only describing words
    [InlineData("blätter")] // only a form
    [InlineData("sauce zitrone")] // a word nobody checked
    [InlineData("zitronenkuchen")]
    [InlineData("reissalat")]
    [InlineData("kürbispüree")] // ready purée may hold cream
    [InlineData("pizza romana")]
    [InlineData("eiskaffee")]
    [InlineData("natriumcaseinat")]
    [InlineData("aroma")]
    [InlineData("süssstoff")]
    [InlineData("hefeextrakt")]
    [InlineData("modifizierte weizenstärke")]
    [InlineData("tapenade")]
    [InlineData("kürbis süss-sauer")] // pickled, often with mustard seed
    [InlineData("mais süss-sauer")]
    [InlineData("papaya getrocknet")] // dried fruit is often sulphited
    [InlineData("getrocknete trauben")]
    [InlineData("basilikum und papaya getrocknet")]
    [InlineData("delikatessgurken")]
    [InlineData("einlegegurken")]
    [InlineData("burgergurken")]
    [InlineData("bratreis")] // a dish
    [InlineData("gewürzreis")] // mixtures
    [InlineData("kräuterreis")]
    [InlineData("gewürzzucker")]
    [InlineData("gewürzkohl")]
    [InlineData("zitronensaftkonzentrat")]
    [InlineData("kokosmilchpulver")] // often with milk protein
    [InlineData("tafelmeerrettich")] // some with skimmed milk powder
    [InlineData("tafel-meerrettich")]
    [InlineData("gemüse")] // a mixture nobody named may hold celery
    [InlineData("gemüse allgemein")]
    [InlineData("gemischtes gemüse")]
    [InlineData("tk-gemüse")]
    [InlineData("saisongemüse")]
    [InlineData("wurzelgemüse")]
    [InlineData("pfeffermischung")]
    [InlineData("paniertes gemüse")]
    [InlineData("scharfe nachos")] // flavoured, often with milk powder
    [InlineData("nicht getrocknete papaya")] // "nicht" vouches for no word that is open itself
    [InlineData("rosa pfeffer")] // cashew family
    [InlineData("rosa kokosraspel")] // dyed, maybe with carmine
    [InlineData("rosa kokosflocken")]
    [InlineData("pink kokosraspel")]
    [InlineData("salzgurken")] // pickled, often with mustard seed
    [InlineData("nori-snack")] // roasted with soy sauce or sesame oil
    [InlineData("snackoliven")] // often marinated
    [InlineData("mikrowellen popcorn-mais")] // with butter or flavouring
    [InlineData("hydrolysiertes pflanzenprotein")] // soy or wheat
    [InlineData("oliven in salzwasser")]
    public void DoesNotVouchFor_AnythingElse(string name) => Assert.False(AllergenFreeFoods.Embedded.Contains(name));

    [Theory]
    [InlineData("papaya", "Papaya, getrocknet")]
    [InlineData("trauben", "100 g Trauben, sonnengetrocknete")]
    [InlineData("mais", "Mais, süss-sauer eingelegt")]
    [InlineData("gurken", "Gurken, süß-sauer")]
    [InlineData("gurken", "Gurken (saure)")]
    [InlineData("olive", "Oliven, gefüllt")]
    [InlineData("zucchini", "2 Zucchini, paniert")]
    [InlineData("nachos", "200 g Nachos, scharf")]
    [InlineData("basilikum und papaya", "Basilikum und Papaya, getrocknet")]
    [InlineData("papaya oder guave", "Papaya oder Guave, getrocknet")]
    [InlineData("zitronensaft", "2 EL Zitronensaft (aus Konzentrat)")]
    [InlineData("zitronensaft", "2 EL Zitronensaft, aus Konzentrat")]
    [InlineData("gemüse", "300 g Gemüse, paniert")]
    [InlineData("tk-gemüse", "300 g TK-Gemüse, gewürzt")]
    [InlineData("gemüse", "Gemüse, asiatisch mariniert")]
    [InlineData("wurzelgemüse", "300 g Wurzelgemüse, mariniert")]
    [InlineData("tk-gemüse", "300 g TK-Gemüse, im Teigmantel")]
    [InlineData("gemüse", "300 g Gemüse, in Panade")]
    [InlineData("gemüse", "300 g Gemüse (Tempura)")]
    [InlineData("tk-gemüse", "300 g TK-Gemüse, mit Sauce")]
    [InlineData("tk-gemüse", "300 g TK-Gemüse, in Marinade")]
    [InlineData("gemüse", "300 g Gemüse, gratiniert")]
    [InlineData("gemüse", "300 g Gemüse, überbacken")]
    [InlineData("gemüse", "100 g Gemüse, Pulver")] // a form of listed foods, but not of a mixture
    [InlineData("gemüse", "1 Glas Gemüse")] // jarred, often with mustard seed
    [InlineData("mais", "Mais, in Marinade")]
    [InlineData("zucchini", "2 Zucchini, im Teigmantel")]
    [InlineData("zucchini", "2 Zucchini in Grillsauce")]
    [InlineData("papaya", "Papaya, trocken")]
    [InlineData("filet", "2 Filets, in Panade")]
    [InlineData("paniertes wurzelgemüse", "500 g paniertes Wurzelgemüse")]
    [InlineData("wurzelgemüse-gratin", "1 Wurzelgemüse-Gratin")]
    public void AWordBehindTheComma_ReopensTheAllergens(string canonical, string raw) =>
        Assert.Contains(Full.GapOf(canonical, raw), new[] { KnowledgeGap.Allergens, KnowledgeGap.Unknown });

    [Theory]
    [InlineData("basilikum", "1 TL Basilikum, getrocknet")]
    [InlineData("morcheln", "20 g Morcheln (getrocknet)")]
    [InlineData("reisnudeln", "200 g Reisnudeln, getrocknet")]
    [InlineData("papaya", "1 Papaya, in Würfeln")]
    [InlineData("mais", "1 Dose Mais, ungewürzt")]
    [InlineData("nachos", "200 g Nachos, gesalzen")]
    [InlineData("gemüse", "300 g Gemüse, gewürfelt")]
    [InlineData("wurzelgemüse", "500 g Wurzelgemüse, gewürfelt")]
    [InlineData("kokosmilch", "400 ml Kokosmilch, cremig")]
    [InlineData("gemüse", "300 g Gemüse nach Wahl")]
    [InlineData("gemüse", "2 Handvoll Gemüse (je nach Saison), klein geschnitten")]
    [InlineData("gemüse", "Gemüse zum Grillen")]
    [InlineData("tk-gemüse", "ca. 1 Packung TK-Gemüse")]
    [InlineData("gemüse", "500 g gemischtes Gemüse, in Würfeln")]
    [InlineData("olivenöl", "2 EL Olivenöl für die Marinade")]
    [InlineData("zitronensaft", "1 EL Zitronensaft (für das Dressing)")]
    [InlineData("zucchini", "2 Zucchini, trocken getupft")]
    [InlineData("basilikum", "1 TL Basilikum, trocken")]
    public void AWordThatAddsNothing_KeepsTheAllergensChecked(string canonical, string raw) =>
        Assert.DoesNotContain(Full.GapOf(canonical, raw), new[] { KnowledgeGap.Allergens, KnowledgeGap.Unknown });

    [Theory]
    [InlineData("basmatireis oder parfümreis", false)]
    [InlineData("olivenöl oder holl-rapsöl", false)]
    [InlineData("basmatireis oder gewürzreis", true)]
    public void AnEitherOrLine_IsCheckedWhenBothFoodsAre(string name, bool open) =>
        Assert.Equal(open, Full.GapOf(name, name) is KnowledgeGap.Allergens or KnowledgeGap.Unknown);

    [Theory]
    [InlineData("wurzelgemüse")]
    [InlineData("gemüse")]
    [InlineData("gemüse allgemein")]
    [InlineData("gemischtes gemüse")]
    [InlineData("tk-gemüse")]
    [InlineData("tiefkühlgemüse")]
    [InlineData("saisongemüse")]
    public void VegetablesNobodyNamed_MayContainCelery(string name) =>
        Assert.True(Full.LookupProfile(name, name)!.MayContain.HasFlag(FoodTraits.Celery));

    /// <summary>
    /// Vegetables a bare "Gemüse" may stand for, reviewed by hand: with a trait one of them carries
    /// left out, the closed allergen question would turn an honest "not checked" into Green.
    /// </summary>
    [Theory]
    [InlineData("gemüse",
        "artischocke", "aubergine", "avocado", "blumenkohl", "bohnen", "brokkoli", "champignons", "chicorée", "chinakohl",
        "edamame", "erbsen", "fenchel", "frühlingszwiebel", "grüne bohnen", "grünkohl", "gurke", "karotte", "kartoffel",
        "kichererbsen", "kefen", "knoblauch", "knollensellerie", "kohlrabi", "kürbis", "lauch", "linsen", "mais", "mangold",
        "okra", "paprika", "pastinake", "peperoni", "petersilienwurzel", "pilze", "radieschen", "rosenkohl", "rote bete",
        "rotkohl", "schwarzwurzel", "sojasprossen", "spargel", "spinat", "spitzkohl", "stangensellerie", "steckrübe",
        "süsskartoffel", "tomate", "topinambur", "weisskohl", "wirsing", "zucchini", "zuckerschoten", "zwiebel")]
    [InlineData("wurzelgemüse",
        "karotte", "knollensellerie", "kohlrabi", "pastinake", "petersilienwurzel", "radieschen", "rettich", "rote bete",
        "schwarzwurzel", "steckrübe", "topinambur")]
    public void VegetablesNobodyNamed_MayContain_WhatAnyOfThemCarries(string mixture, params string[] vegetables)
    {
        var stated = Full.LookupProfile(mixture, mixture)!.MayContain;
        var missing = vegetables
            .Select(name => (Name: name, Traits: Full.LookupProfile(name, name) is { } p ? (p.Contains | p.MayContain) & ~stated : FoodTraits.None))
            .Where(v => v.Traits != FoodTraits.None);

        Assert.Empty(missing);
    }

    [Theory]
    [InlineData("gemüse allgemein")]
    [InlineData("tk-gemüse")]
    [InlineData("gemischtes gemüse")]
    [InlineData("buntes gemüse")]
    [InlineData("frisches gemüse")]
    [InlineData("tiefkühlgemüse")]
    [InlineData("saisongemüse")]
    public void EveryNameOfUnnamedVegetables_StatesTheSame(string name) =>
        Assert.Equal(Full.LookupProfile("gemüse", "gemüse")!.MayContain, Full.LookupProfile(name, name)!.MayContain);

    /// <summary>The histamine list files vegetables without an entry of their own under "gemüse allgemein".</summary>
    [Theory]
    [InlineData("1 Zwiebel", "zwiebel")]
    [InlineData("1 Zwiebel, gehackt", "zwiebel")]
    [InlineData("1 Gemüsezwiebel", "zwiebel")]
    [InlineData("2 Zucchini", "zucchini")]
    [InlineData("300 g Zucchini (klein), in Scheiben", "zucchini")]
    [InlineData("2 Karotten", "karotte")]
    public void AVegetableTheLineNames_AnswersInsteadOfTheGroup(string raw, string vegetable)
    {
        const string group = "gemüse allgemein";
        const FoodTraits unnamed = FoodTraits.Soy | FoodTraits.Celery | FoodTraits.Fructose;
        var profile = Full.LookupProfile(group, raw);
        var own = Full.LookupProfile(vegetable, vegetable);

        Assert.Equal(own?.Contains ?? FoodTraits.None, profile?.Contains ?? FoodTraits.None);
        Assert.Equal(own?.MayContain ?? FoodTraits.None, profile?.MayContain ?? FoodTraits.None);
        Assert.Equal(FoodTraits.None, (profile?.MayContain ?? FoodTraits.None) & unnamed);
        Assert.DoesNotContain(Full.GapOf(group, raw), new[] { KnowledgeGap.Allergens, KnowledgeGap.Unknown });
        Assert.DoesNotContain(Full.FindAll(group, raw, CookingContext.Any), s => s.Fixes?.Traits.HasFlag(FoodTraits.Celery) == true);
    }

    [Theory]
    [InlineData("300 g Gemüse")]
    [InlineData("300 g Gemüsemischung")]
    [InlineData("300 g Saisongemüse")]
    [InlineData("1 Zwiebel oder anderes Gemüse")]
    [InlineData("200 g Gemüse (Karotten, Lauch)")]
    [InlineData("1 Bund Blubberkraut")] // named, but nobody knows it
    [InlineData("(bunt)")]
    [InlineData("")]
    public void AGroupNameWithoutAKnownVegetable_KeepsEveryWarning(string raw)
    {
        var expected = Full.LookupProfile("gemüse", "300 g Gemüse")!.MayContain;
        var profile = Full.LookupProfile("gemüse allgemein", raw)!;

        Assert.Equal(expected, (profile.Contains | profile.MayContain) & expected);
    }

    [Theory]
    [InlineData("2 Zucchini, paniert")]
    [InlineData("2 Zucchini, in Marinade")]
    [InlineData("1 Bund Blubberkraut")]
    public void AGroupNameOnAChangedOrUnknownVegetable_LeavesTheAllergensOpen(string raw) =>
        Assert.Contains(Full.GapOf("gemüse allgemein", raw), new[] { KnowledgeGap.Allergens, KnowledgeGap.Unknown });

    [Fact]
    public void ChangedVegetables_StillMayContainCelery() =>
        Assert.True(Full.LookupProfile("gemüse", "300 g Gemüse, paniert")!.MayContain.HasFlag(FoodTraits.Celery));

    [Theory]
    [InlineData("kokosmilchpulver", FoodTraits.Milk)]
    [InlineData("tafelmeerrettich", FoodTraits.Milk | FoodTraits.Sulphites)]
    public void ReadyMadeProducts_AskToCheckTheLabel(string name, FoodTraits expected) =>
        Assert.True(Full.LookupProfile(name, name)!.MayContain.HasFlag(expected));

    [Theory]
    [InlineData("kokosmilchpulver", "50 g Kokosmilchpulver")]
    [InlineData("kokosmilch-pulver", "50 g Kokosmilch-Pulver")]
    [InlineData("kokosmilch", "50 g Kokosmilch, Pulver")]
    [InlineData("kokosmilch", "50 g Kokosmilch (Pulver)")]
    [InlineData("kokosnussmilch", "50 g Kokosnussmilch (Pulver)")]
    [InlineData("meerrettich", "2 EL Meerrettich (Glas)")]
    [InlineData("meerrettich", "1 Glas Meerrettich")]
    [InlineData("meerrettich aus dem glas", "2 EL Meerrettich aus dem Glas")]
    public void AReadyMadeProduct_IsTheSameInEverySpelling(string canonical, string raw)
    {
        var profile = Full.LookupProfile(canonical, raw)!;

        Assert.True(profile.MayContain.HasFlag(FoodTraits.Milk));
        Assert.Equal(LactoseLoad.Low, profile.Lactose.Load);
    }

    /// <summary>One product, one histamine answer: a spelling left open would lose its "not sure" on a scanned label.</summary>
    [Theory]
    [InlineData("kokosmilch-pulver", "kokosmilch")]
    [InlineData("kokosmilch pulver", "kokosmilch")]
    [InlineData("kokosnussmilch-pulver", "kokosmilch")]
    [InlineData("meerrettich glas", "meerrettich")]
    [InlineData("meerrettich aus dem glas", "meerrettich")]
    public void AReadyMadeProduct_TakesTheHistamineAnswerOfItsFood(string canonical, string food)
    {
        var knowledge = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings($$"""
            [{ "name": "{{food}}", "canonical_name": "{{food}}", "category": "Spices", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false }]
            """, "[]"));

        Assert.Equal(KnowledgeGap.None, knowledge.GapOf(canonical, canonical));
        Assert.Equal(ToleranceClass.Uncertain, knowledge.LookupProfile(canonical, canonical)!.Histamine.Class);
    }

    [Fact]
    public void PlainCoconutMilk_StaysFreeOfLactose() =>
        Assert.Equal(LactoseLoad.None, Full.LookupProfile("kokosmilch", "400 ml Kokosmilch")!.Lactose.Load);

    [Fact]
    public void ListedFoods_StateNoTraitOrLactose_InTheOtherLists()
    {
        var traits = TraitMatcher.LoadEmbedded();
        var contradicting = AllergenFreeFoods.Embedded.Names
            .Where(name => traits.Match(name, name) is var m
                // Millet carries nickel and banana a latex cross-allergen, cucumber a ragweed one, jam may be of rose family fruit, no allergens of Annex II: such entries leave the allergens to this list.
                && ((m.Contains & ~OfOpenEntries(m)) != FoodTraits.None || (m.MayContain & ~FoodTraits.LtpFoods) != FoodTraits.None || m.Lactose is not null and not LactoseLoad.None))
            .ToList();

        Assert.Empty(contradicting);

        static FoodTraits OfOpenEntries(TraitMatch match)
        {
            return match.Entries.Where(e => e.AllergensOpen).Aggregate(FoodTraits.None, (all, e) => all | e.Contains)
                & (FoodTraits.Nickel | FoodTraits.LatexFruits | FoodTraits.RagweedPollenFoods | FoodTraits.LtpFoods);
        }
    }

    [Fact]
    public void EveryHistamineAlias_HasItsAllergensChecked()
    {
        // Without any histamine entry a name is unknown exactly when its allergens are unchecked too.
        var allergensOnly = KnowledgeBase.Create(SighiProfileRepository.LoadFromJsonStrings("[]", "[]"));
        var open = SighiProfileRepository.AliasNames
            .Where(alias => allergensOnly.GapOf(alias, alias) == KnowledgeGap.Unknown)
            .Order(StringComparer.Ordinal);

        // A new alias here: give it a trait entry, or list it in allergen-free.json when it carries none.
        Assert.Equal(DependOnTheProduct, open);
    }

    [Theory]
    [InlineData("zitrone", KnowledgeGap.None)]
    [InlineData("drachenwurz", KnowledgeGap.Allergens)]
    [InlineData("limette", KnowledgeGap.Histamine)]
    [InlineData("asant", KnowledgeGap.Unknown)]
    [InlineData("zitrone und drachenwurz", KnowledgeGap.Allergens)]
    [InlineData("limette und drachenwurz", KnowledgeGap.Unknown)] // one open list each
    [InlineData("zitrone oder drachenwurz", KnowledgeGap.Allergens)]
    public void GapOf_AnswersHistamineAndAllergensApart(string canonical, KnowledgeGap expected) =>
        Assert.Equal(expected, Kb.GapOf(canonical, canonical));

    [Fact]
    public void AFoodOnlyTheHistamineListKnows_IsUncheckedForAnAllergy_AndGreenForHistamine()
    {
        var flags = new RecipeScorer(Kb, Kb).CollectFlags(
            [new RecipeIngredient("2 EL Drachenwurz", "drachenwurz", null, StructuralRole.Supporting, CookingContext.Any)]);

        var gluten = KnowledgeGapRule.EvaluateRecipe(flags, [new IntoleranceSettings(false, false, false, Avoid: FoodTraits.Gluten)]);
        var lactose = KnowledgeGapRule.EvaluateRecipe(flags, [new IntoleranceSettings(false, true, false)]);
        var histamine = KnowledgeGapRule.EvaluateRecipe(flags, [new IntoleranceSettings(true, false, false)]);

        Assert.Equal((Verdict.Yellow, true), (gluten.Verdict, gluten.Uncertain));
        Assert.Equal((Verdict.Yellow, true), (lactose.Verdict, lactose.Uncertain));
        Assert.Equal((Verdict.Green, false), (histamine.Verdict, histamine.Uncertain));
    }

    [Fact]
    public void AGroupWithoutAReason_IsRefused() =>
        Assert.Throws<InvalidOperationException>(() =>
            AllergenFreeFoods.LoadFromJson("""{ "groups": [{ "reason": " ", "foods": ["reis"] }] }"""));
}
