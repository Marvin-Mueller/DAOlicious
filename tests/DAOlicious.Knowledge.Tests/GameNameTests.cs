using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Game by its cuts and dishes: "Wild" may be wild boar, a named animal settles it, and each
/// takes the histamine entry of its own meat (docs/knowledge-base/sources.md, GAM).
/// </summary>
public sealed class GameNameTests
{
    /// <summary>
    /// Rows shaped like the list's own entries (the full list stays private, ADR 0016). "Filet", "Pfeffer"
    /// and "Wein" are the wrong heads these names fell for.
    /// </summary>
    private const string SighiJson = """
        [
          { "name": "Wildfleisch", "canonical_name": "wildfleisch", "category": "MeatEggs", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Hirsch", "canonical_name": "hirschfleisch", "category": "MeatEggs", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Reh", "canonical_name": "rehfleisch", "category": "MeatEggs", "class": "Uncertain", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false },
          { "name": "Wildschwein", "canonical_name": "wildschwein frisch", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Filet", "canonical_name": "filet", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Pfeffer", "canonical_name": "pfeffer", "category": "Spices", "class": "Avoid", "mechanisms": [], "freshness_dependent": false },
          { "name": "Ente", "canonical_name": "ente", "category": "MeatEggs", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": true },
          { "name": "Wein", "canonical_name": "wein", "category": "Beverages", "class": "Avoid", "mechanisms": ["HighHistamineContent"], "freshness_dependent": false }
        ]
        """;

    private const FoodTraits Game = FoodTraits.Meat | FoodTraits.MammalMeat;

    private static readonly SighiProfileRepository Sighi = SighiProfileRepository.LoadFromJsonStrings(SighiJson, "[]");

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(Sighi);

    [Theory]
    [InlineData("wildfleisch")]
    [InlineData("wildgulasch")]
    [InlineData("wild-gulasch")]
    [InlineData("wildragout")]
    [InlineData("wild-ragout")]
    [InlineData("wildfilet")]
    [InlineData("wild-filet")]
    [InlineData("wildrücken")]
    [InlineData("wildsteaks")]
    [InlineData("wildmedaillons")]
    [InlineData("wildkotelett")]
    [InlineData("wildschnitzel")]
    [InlineData("wildplätzli")]
    [InlineData("wildgeschnetzeltes")]
    [InlineData("wildkeule")]
    [InlineData("wildbraten")]
    [InlineData("wildschulter")]
    [InlineData("wildhack")]
    [InlineData("wildhackfleisch")]
    [InlineData("wildfond")]
    public void GameWithoutItsAnimal_MayBePork(string canonical)
    {
        var profile = Kb.LookupProfile(canonical, canonical)!;
        Assert.Equal(Game, profile.Contains);
        Assert.Equal(FoodTraits.Pork, profile.MayContain);
    }

    [Theory]
    [InlineData("rehgulasch", "Rehgulasch")]
    [InlineData("hirschgulasch", "Hirschgulasch")]
    [InlineData("rehrücken", "Rehrücken")]
    [InlineData("wildgulasch", "Wildgulasch vom Reh")]
    [InlineData("wildgulasch", "Wildgulasch (Hirsch)")]
    [InlineData("wildfilet", "Wildfilet vom Hirsch")]
    [InlineData("wildragout", "Wildragout (Reh oder Hirsch)")]
    public void NamedAnimal_IsNoPork(string canonical, string raw)
    {
        var profile = Kb.LookupProfile(canonical, raw)!;
        Assert.Equal(Game, profile.Contains);
        Assert.Equal(FoodTraits.None, profile.MayContain);
    }

    [Fact]
    public void WildBoar_IsPork() =>
        Assert.True(Kb.LookupProfile("wildschweinragout", "Wildschweinragout")!.Contains.HasFlag(FoodTraits.Pork));

    [Theory]
    [InlineData("rehgulasch", "rehfleisch")]
    [InlineData("reh-gulasch", "rehfleisch")]
    [InlineData("rehfilet", "rehfleisch")]
    [InlineData("rehrückenfilet", "rehfleisch")]
    [InlineData("rehschulter", "rehfleisch")]
    [InlineData("hirschgulasch", "hirschfleisch")]
    [InlineData("hirschmedaillons", "hirschfleisch")]
    [InlineData("hirschkalbsrücken", "hirschfleisch")]
    [InlineData("wildfilet", "wildfleisch")]
    [InlineData("wildgulasch", "wildfleisch")]
    [InlineData("wildragout", "wildfleisch")]
    [InlineData("wildschwein", "wildschwein frisch")]
    [InlineData("wildschweingulasch", "wildschwein frisch")]
    public void GameCut_TakesTheEntryOfItsMeat(string canonical, string key)
    {
        Assert.Equal(key, Sighi.StapleKey(canonical));
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
    }

    /// <summary>Marinated in wine and vinegar, cured or no meat at all: not the fresh meat.</summary>
    [Theory]
    [InlineData("rehpfeffer")]
    [InlineData("hirschschinken")]
    [InlineData("wildfond")]
    [InlineData("hirschhornsalz")]
    [InlineData("vegetarisches hirschgulasch")]
    public void OtherProduct_DoesNotTakeTheFreshMeat(string canonical) => Assert.Null(Sighi.StapleKey(canonical));

    /// <summary>"Wildschwein" ends with the letters of "Wein".</summary>
    [Theory]
    [InlineData("wildschwein")]
    [InlineData("hausschwein")]
    public void Boar_IsNoWine(string canonical) => Assert.Null(Sighi.CompoundHeadKey(canonical));

    /// <summary>The name of a marinated game stew and of wild-grown pepper.</summary>
    [Theory]
    [InlineData("wildpfeffer")]
    [InlineData("wild-pfeffer")]
    public void Wildpfeffer_MayBeMeat(string canonical)
    {
        var profile = Kb.LookupProfile(canonical, canonical)!;
        Assert.Equal(FoodTraits.Salicylates, profile.Contains);
        Assert.Equal(Game | FoodTraits.Pork, profile.MayContain);
    }

    [Fact]
    public void WildDuck_IsPoultry() => Assert.Equal(FoodTraits.Meat, Kb.LookupProfile("wildente", "Wildente")!.Contains);

    [Theory]
    [InlineData("hirschhornsalz")]
    [InlineData("wildreis")]
    [InlineData("wildlachsfilet")]
    [InlineData("wild-lachsfilet")]
    [InlineData("wildkräuter")]
    [InlineData("wilder pfeffer")]
    public void OtherWildNames_AreNoMeat(string canonical)
    {
        var profile = Kb.LookupProfile(canonical, canonical);
        Assert.Equal(FoodTraits.None, ((profile?.Contains ?? FoodTraits.None) | (profile?.MayContain ?? FoodTraits.None)) & (Game | FoodTraits.Pork));
    }

    /// <summary>"Kirsch|wein" has "schwein" in its letters, but no pork.</summary>
    [Theory]
    [InlineData("kirschwein")]
    [InlineData("kirschwein und apfelwein")]
    [InlineData("kirschwein oder apfelwein")]
    public void CherryWine_IsWine_NoPork(string canonical)
    {
        var profile = Kb.LookupProfile(canonical, canonical)!;
        Assert.Equal(FoodTraits.None, (profile.Contains | profile.MayContain) & (FoodTraits.Meat | FoodTraits.Pork));
        Assert.True(profile.Contains.HasFlag(FoodTraits.Alcohol | FoodTraits.Sulphites));
        Assert.Equal(ToleranceClass.Avoid, profile.Histamine.Class);
    }

    [Theory]
    [InlineData("fischsauce oder weissweinsauce")]
    [InlineData("fischsuppe und weissweinsuppe")]
    public void FishNextToWineSauce_StaysFish_NoPork(string canonical)
    {
        var profile = Kb.LookupProfile(canonical, canonical)!;
        Assert.True(profile.Contains.HasFlag(FoodTraits.Fish));
        Assert.Equal(FoodTraits.None, (profile.Contains | profile.MayContain) & FoodTraits.Pork);
    }
}
