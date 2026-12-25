using System.Globalization;
using System.Text;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Substitute audit (core track C3): every substitute is checked against the ingredient it
/// replaces. <see cref="SubstitutionInvariantTests"/> covers "does not bring back what it fixes";
/// these tests cover the other directions: it declares everything it removes, its lookup key
/// names the substitute, spelling variants get the same substitutes, and it suits the job.
/// </summary>
public class SubstitutionAuditTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private static IEnumerable<Substitution> AllOf(string from) =>
        Enum.GetValues<CookingContext>()
            .SelectMany(c => Kb.FindAll(from, from, c))
            .DistinctBy(s => (s.ToDisplay, s.Context));

    public static TheoryData<string, string, CookingContext> AllSubstitutes()
    {
        var sources = TraitMatcher.LoadEmbedded().Entries.Where(e => e.Alternatives.Count > 0).Select(e => e.Key)
            .Concat(new SubstitutionRepository().Entries.Select(e => e.FromCanonical))
            .Distinct(StringComparer.Ordinal);

        var data = new TheoryData<string, string, CookingContext>();
        foreach (var from in sources)
        {
            foreach (var s in AllOf(from).Where(s => !s.LabelCheck))
            {
                data.Add(from, s.ToDisplay, s.Context);
            }
        }

        return data;
    }

    /// <summary>
    /// A trait or the lactose that the original has and the substitute itself does not must be
    /// listed under "fixes": otherwise the rest load keeps it and the substitute looks useless
    /// for exactly the person it was made for.
    /// </summary>
    [Theory]
    [MemberData(nameof(AllSubstitutes))]
    public void Substitute_DeclaresWhatItRemoves(string from, string toDisplay, CookingContext context)
    {
        var substitution = AllOf(from).First(s => s.ToDisplay == toDisplay && s.Context == context);
        var fixes = substitution.Fixes!;
        var original = Kb.LookupProfile(from, from);
        var own = string.IsNullOrWhiteSpace(fixes.SubstituteKey) ? null : ProfileOf(fixes.SubstituteKey, toDisplay);
        if (original is null || own is null)
        {
            return;
        }

        // Seeds for nuts make no nickel claim (sources.md, SEED): the rest load keeps the nickel.
        // Gluten-free flour, bread and pasta make none either: they may hold millet, buckwheat or legume flour.
        var unclaimed = fixes.SubstituteKey is { } key
            && (key is "sonnenblumenkerne" or "kürbiskerne" || key.StartsWith("glutenfrei", StringComparison.Ordinal))
                ? FoodTraits.Nickel : FoodTraits.None;

        // Nobody checked sunflower butter for FODMAPs or grass pollen; only its nickel is known.
        if (fixes.SubstituteKey == "sonnenblumenkernmus")
        {
            unclaimed |= FoodTraits.Fructans | FoodTraits.Gos | FoodTraits.GrassPollenFoods;
        }

        var removed = original.Contains & ~(own.Contains | own.MayContain) & ~unclaimed;
        Assert.Equal(removed, removed & fixes.Traits);
        if (original.Lactose.Load != LactoseLoad.None && own.Lactose.Load == LactoseLoad.None)
        {
            Assert.True(fixes.Lactose, $"{from} -> {toDisplay}: removes the lactose but does not say so");
        }
    }

    /// <summary>
    /// A checked food without any trait has no profile unless the histamine list knows it. The public
    /// demo excerpt lacks most foods, so without this such substitutes were checked only with the full list.
    /// </summary>
    private static IntoleranceProfile? ProfileOf(string name, string text) =>
        Kb.LookupProfile(name, text) ?? (Kb.GapOf(name, text) is KnowledgeGap.None or KnowledgeGap.Histamine
            ? new IntoleranceProfile(new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false), new LactoseProfile(LactoseLoad.None))
            : null);

    /// <summary>
    /// The lookup key defaults to the display text before the first parenthesis. When the noun
    /// comes after it ("Laktosefreie (pasteurisierte) Milch"), that leaves only an adjective:
    /// such entries need an explicit "toCanonical".
    /// </summary>
    [Theory]
    [MemberData(nameof(AllSubstitutes))]
    public void SubstituteKey_NamesTheSubstitute(string from, string toDisplay, CookingContext context)
    {
        ArgumentNullException.ThrowIfNull(toDisplay);
        var fixes = AllOf(from).First(s => s.ToDisplay == toDisplay && s.Context == context).Fixes!;
        var close = toDisplay.IndexOf(')', StringComparison.Ordinal);
        if (close < 0 || close == toDisplay.Length - 1 || string.IsNullOrEmpty(fixes.SubstituteKey))
        {
            return;
        }

        var beforeParen = toDisplay[..toDisplay.IndexOf('(', StringComparison.Ordinal)].Trim();
        Assert.NotEqual(beforeParen, fixes.SubstituteKey, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// "crème fraîche" and "creme fraiche" are the same ingredient: the lookup folds the spelling,
    /// so each ingredient is written once and every spelling gets the same help.
    /// </summary>
    [Fact]
    public void SpellingVariants_AreWrittenOnce()
    {
        var twice = new SubstitutionRepository().Entries
            .GroupBy(e => Fold(e.FromCanonical))
            .Where(g => g.Select(e => e.FromCanonical).Distinct(StringComparer.Ordinal).Count() > 1)
            .Select(g => g.Key);

        Assert.Empty(twice);
    }

    [Theory]
    [InlineData("crème fraîche", "creme fraiche")]
    [InlineData("hüttenkäse", "huettenkaese")]
    [InlineData("frischkäse", "frischkaese")]
    [InlineData("gruyère", "gruyere")]
    public void SpellingVariants_OfferTheSameSubstitutes(string spelled, string variant)
    {
        // The "check the label" candidate keeps the ingredient's own spelling, so compare it by kind only.
        static IEnumerable<string> Shown(string from)
        {
            return AllOf(from).Select(s => s.LabelCheck ? $"label-check/{s.Context}" : $"{s.ToDisplay}/{s.Context}");
        }

        Assert.Equal(Shown(spelled), Shown(variant));
    }

    [Fact]
    public void RawMilk_SubstituteIsLookedUpAsMilk()
    {
        var substitute = AllOf("rohmilch").First(s => s.ToDisplay.StartsWith("Laktosefreie", StringComparison.Ordinal));

        Assert.Equal("laktosefreie milch", substitute.Fixes!.SubstituteKey);
    }

    [Theory]
    [InlineData("buttermilch")]
    [InlineData("angesäuerte buttermilch")]
    public void Buttermilk_GetsSouredPlantDrink_NotAPlainOne(string from)
    {
        var displays = AllOf(from).Select(s => s.ToDisplay).ToList();

        Assert.Contains("Sojadrink mit Branntweinessig", displays);
        Assert.DoesNotContain("Sojadrink", displays);
        Assert.DoesNotContain("Mandeldrink", displays);
    }

    [Theory]
    [InlineData("buttermilch")]
    [InlineData("angesäuerte buttermilch")]
    public void Buttermilk_PlantDrinks_AreSouredWithSpiritVinegar_NotLemon(string from)
    {
        // Lemon is a histamine liberator on the list and the acid is not looked up, so a lemon
        // juice in the swap would hide it; spirit vinegar is the list's well-tolerated acid.
        var soured = AllOf(from).Where(s => s.ToDisplay.Contains("drink", StringComparison.Ordinal)).ToList();

        Assert.Equal(2, soured.Count);
        Assert.All(soured, s =>
        {
            Assert.EndsWith("mit Branntweinessig", s.ToDisplay, StringComparison.Ordinal);
            Assert.StartsWith("1 EL Branntweinessig", s.Note, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Buttermilk_SoyVariant_CarriesSoy()
    {
        var soy = AllOf("buttermilch").First(s => s.ToDisplay == "Sojadrink mit Branntweinessig");
        var own = Kb.LookupProfile(soy.Fixes!.SubstituteKey!, soy.ToDisplay)!;

        Assert.True(own.Contains.HasFlag(FoodTraits.Soy));
    }

    [Fact]
    public void CondensedMilk_GetsNoThinPlantDrink()
    {
        var displays = AllOf("kondensmilch").Select(s => s.ToDisplay).ToList();

        Assert.Equal(["Laktosefreie Kondensmilch", "Kokosmilch (vollfett)"], displays);
        var profile = Kb.LookupProfile("kondensmilch")!;
        Assert.True(profile.Contains.HasFlag(FoodTraits.Milk));
        Assert.Equal(LactoseLoad.High, profile.Lactose.Load);
    }

    [Theory]
    [InlineData("sojasoße")]
    [InlineData("sojasosse")]
    [InlineData("shoyu")]
    [InlineData("tamari")]
    public void SoySauceSpellings_ShareTheSoySauceHistamine(string name)
    {
        if (!TestSighi.HasFullList)
        {
            return;
        }

        Assert.Equal(Kb.LookupProfile("sojasauce")!.Histamine.Class, Kb.LookupProfile(name)!.Histamine.Class);
    }

#pragma warning disable CA1308 // lower case comparison key by design
    private static string Fold(string name)
    {
        var decomposed = name.Replace("ä", "ae", StringComparison.Ordinal).Replace("ö", "oe", StringComparison.Ordinal)
            .Replace("ü", "ue", StringComparison.Ordinal).Replace("ß", "ss", StringComparison.Ordinal)
            .Normalize(NormalizationForm.FormD);
        return new string([.. decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)])
            .ToLowerInvariant();
    }
#pragma warning restore CA1308
}
