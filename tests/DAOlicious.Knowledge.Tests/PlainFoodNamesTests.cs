using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Plain foods that read as unchecked although a list entry covers the same plant, and spice mixes
/// that did not name what is in them (docs/knowledge-base/sources.md, PLN).
/// </summary>
public sealed class PlainFoodNamesTests
{
    /// <summary>Rows shaped like the list's own entries (the full list stays private, ADR 0016).</summary>
    private const string SighiJson = """
        [
          { "name": "Blumenkohl", "canonical_name": "blumenkohl", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Chicorée", "canonical_name": "chicorée", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Okra", "canonical_name": "okra", "category": "VegetablesMushrooms", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false },
          { "name": "Gemüse", "canonical_name": "gemüse allgemein", "category": "VegetablesMushrooms", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Kokosnuss", "canonical_name": "kokosnuss", "category": "FruitsNutsSeeds", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Limette", "canonical_name": "limette", "category": "FruitsNutsSeeds", "class": "Avoid", "mechanisms": ["HistamineLiberator"], "freshness_dependent": false },
          { "name": "Hefe", "canonical_name": "hefe", "category": "General", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Hefeextrakt", "canonical_name": "hefeextrakt", "category": "Spices", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Würze", "canonical_name": "würze", "category": "Spices", "class": "Avoid", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly SighiProfileRepository Sighi = SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]");

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(Sighi);

    [Theory]
    [InlineData("romanesco", "blumenkohl", FoodTraits.Mannitol)]
    [InlineData("romanesco-röschen", "blumenkohl", FoodTraits.Mannitol)]
    [InlineData("radicchio", "chicorée", FoodTraits.None)]
    [InlineData("radicchio di treviso", "chicorée", FoodTraits.None)]
    [InlineData("okraschoten", "okra", FoodTraits.None)]
    [InlineData("schwarzwurzel", "gemüse allgemein", FoodTraits.Fructans)]
    [InlineData("schwarzwurzeln", "gemüse allgemein", FoodTraits.Fructans)]
    [InlineData("kokosmehl", "kokosnuss", FoodTraits.None)]
    [InlineData("kokosnussmehl", "kokosnuss", FoodTraits.None)]
    public void Name_TakesTheEntryOfTheSamePlant(string canonical, string key, FoodTraits traits)
    {
        Assert.Equal(key, Sighi.CommonNameKey(canonical));
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
        Assert.Equal(traits, Kb.LookupProfile(canonical, canonical)?.Contains ?? FoodTraits.None);
    }

    [Fact]
    public void RiceSyrup_CarriesNothingToRate() => Assert.Equal(KnowledgeGap.None, Kb.GapOf("reissirup", "2 EL Reissirup"));

    /// <summary>No source covers them, so the app keeps saying that it does not know.</summary>
    [Theory]
    [InlineData("jackfruit")]
    [InlineData("galgant")]
    [InlineData("tamarindenpaste")]
    [InlineData("melasse")]
    public void FoodWithoutASource_StaysUnknown(string canonical) =>
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf(canonical, canonical));

    /// <summary>allergen-free.json answers the allergens of these; the histamine question stays open.</summary>
    [Theory]
    [InlineData("bambussprossen")]
    [InlineData("kaffirlimettenblätter")]
    [InlineData("zuckerrübensirup")]
    public void PlainFoodWithoutAHistamineSource_StaysOpenForHistamine(string canonical) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, canonical));

    [Theory]
    [InlineData("zatar")]
    [InlineData("zahtar")]
    [InlineData("za'atar")]
    [InlineData("za’atar")]
    public void EverySpellingOfZaatar_MayHoldSesame(string canonical)
    {
        Assert.Equal(FoodTraits.Sesame, Kb.LookupProfile(canonical, canonical)!.MayContain);
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, canonical));
    }

    /// <summary>"Gewürze" ends in the listed "Würze", a glutamate seasoning, but is none.</summary>
    [Theory]
    [InlineData("fünfgewürzpulver")]
    [InlineData("fünf-gewürze-pulver")]
    [InlineData("five spice")]
    public void FiveSpice_NamesItsSpices_AndIsNoSeasoningSauce(string canonical)
    {
        Assert.Null(Sighi.CompoundHeadKey(canonical));
        Assert.Equal(FoodTraits.Salicylates | FoodTraits.MugwortPollenFoods, Kb.LookupProfile(canonical, canonical)!.Contains);
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, canonical));
    }

    /// <summary>Dried yeast under all its names; some brands are grown on grain and hold wheat flour (NYE).</summary>
    [Theory]
    [InlineData("hefeflocken")]
    [InlineData("hefeflocke")]
    [InlineData("bio-hefeflocken")]
    [InlineData("edelhefeflocken")]
    [InlineData("würzhefeflocken")]
    [InlineData("würz-hefeflocken")]
    [InlineData("nährhefe")]
    [InlineData("nährhefeflocken")]
    [InlineData("nährhefepulver")]
    [InlineData("edelhefe")]
    [InlineData("hefe-flocken")]
    [InlineData("hefe flocken")]
    [InlineData("nähr-hefe")]
    [InlineData("würzhefe")]
    [InlineData("edelhefe-würzflocken")]
    [InlineData("biohefeflocken")]
    [InlineData("nutritional yeast")]
    [InlineData("nutritional yeast flakes")]
    public void NutritionalYeast_HasOneReading(string canonical)
    {
        var profile = Kb.LookupProfile(canonical, canonical)!;
        Assert.Equal(ToleranceClass.WellTolerated, profile.Histamine.Class);
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
        Assert.Equal(FoodTraits.None, profile.Contains);
        Assert.Equal(FoodTraits.Gluten | FoodTraits.Wheat, profile.MayContain);
        Assert.Contains(Kb.FindAll(canonical, canonical, CookingContext.Any),
            s => s.ToDisplay == "Hefeflocken auf Melassebasis" && s.Fixes!.Traits.HasFlag(FoodTraits.Gluten | FoodTraits.Wheat));
    }

    /// <summary>
    /// The histamine lookup drops every gap and hyphen of a name, so a spelling the other lookups
    /// miss would be rated without its gluten ever showing up.
    /// </summary>
    [Theory]
    [InlineData("hefe|flocken")]
    [InlineData("nähr|hefe")]
    [InlineData("edel|hefe")]
    [InlineData("nährhefe|flocken")]
    [InlineData("edel|hefe|flocken")]
    [InlineData("nutritional|yeast")]
    [InlineData("yeast|flakes")]
    public void NutritionalYeast_WrittenApart_KeepsItsReading(string parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        foreach (var gap in new[] { " ", "  ", "-", " - ", " -", "- ", "–", " – " })
        {
            NutritionalYeast_HasOneReading(parts.Replace("|", gap, StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData("melasse-hefeflocken")]
    [InlineData("melasse hefeflocken")]
    [InlineData("hefeflocken auf melassebasis")]
    [InlineData("edelhefeflocken auf melassebasis")]
    [InlineData("melasse-edelhefeflocken")]
    public void YeastGrownOnMolasses_HoldsNoGrain(string canonical)
    {
        var profile = Kb.LookupProfile(canonical, canonical)!;
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
        Assert.Equal(FoodTraits.None, profile.Contains | profile.MayContain);
    }

    [Theory]
    [InlineData("hefeextrakt")]
    [InlineData("nährhefeextrakt")]
    public void YeastExtract_KeepsItsStricterEntry(string canonical) =>
        Assert.Equal(ToleranceClass.Avoid, Kb.LookupProfile(canonical, canonical)!.Histamine.Class);

    /// <summary>Written apart, the extract is no flakes either; its rating stays open.</summary>
    [Fact]
    public void YeastExtractWithAHyphen_TakesNothingFromTheFlakes() =>
        Assert.Equal(KnowledgeGap.Unknown, Kb.GapOf("nährhefe-extrakt", "nährhefe-extrakt"));

    [Fact]
    public void MolassesInFrontOfADash_IsAFoodOfItsOwn() =>
        Assert.Equal(FoodTraits.Gluten | FoodTraits.Wheat, Kb.LookupProfile("melasse - hefeflocken", "melasse - hefeflocken")!.MayContain);

    /// <summary>
    /// Yeast flakes replace the milk of the Parmesan but may bring gluten, so a person who avoids
    /// both needs the flakes grown on molasses next to them.
    /// </summary>
    [Fact]
    public void Parmesan_OverADish_HasAMilkFreeSwapWithoutGrain()
    {
        var milkFree = Kb.FindAll("parmesan", "30 g Parmesan", CookingContext.RawTopping)
            .Where(s => s.Fixes!.Traits.HasFlag(FoodTraits.Milk))
            .ToDictionary(s => s.ToDisplay, s => Kb.LookupProfile(s.Fixes!.SubstituteKey!, s.Fixes.SubstituteKey!)!.MayContain);
        Assert.Equal(FoodTraits.Gluten | FoodTraits.Wheat, milkFree["Hefeflocken"]);
        Assert.Equal(FoodTraits.None, milkFree["Hefeflocken auf Melassebasis"]);
    }

    [Fact]
    public void BakingYeast_StaysFreeOfGluten() =>
        Assert.Equal(FoodTraits.None, Kb.LookupProfile("trockenhefe", "1 Pck. Trockenhefe")?.MayContain ?? FoodTraits.None);

    [Fact]
    public void SeasoningSauce_KeepsItsEntry() => Assert.Equal("würze", Sighi.CompoundHeadKey("suppenwürze"));
}
