using System.Globalization;
using DAOlicious.Domain;
using Xunit;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Lines that offer a free-from kind ("bei Bedarf glutenfrei") and also leave something out or add
/// something ("mit oder ohne", "ohne ... inkl."): each of the two readings must survive the other.
/// </summary>
public sealed class OfferedNextToAddedTests
{
    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(TestSighi.Load());

    private static readonly IntoleranceProfile Nothing =
        new(new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false), new LactoseProfile(LactoseLoad.None));

    [Theory]
    [InlineData("nudeln mit oder ohne käse", "200 g Nudeln mit oder ohne Käse, bei Bedarf glutenfrei", FoodTraits.Gluten, FoodTraits.Milk)]
    [InlineData("nudeln mit oder ohne käse", "200 g Nudeln (evtl. vegan) mit oder ohne Käse", FoodTraits.Gluten, FoodTraits.Milk)]
    [InlineData("kekse mit oder ohne mandeln", "Kekse, wahlweise glutenfrei, mit oder ohne Mandeln", FoodTraits.Gluten, FoodTraits.Almond)]
    [InlineData("nudeln ohne ei inkl. käse", "Nudeln ohne Ei inkl. Käse, bei Bedarf glutenfrei", FoodTraits.Gluten | FoodTraits.Milk, FoodTraits.None)]
    [InlineData("nudeln ohne ei inkl. käse", "Nudeln ohne Ei inkl. Käse (auf Wunsch vegan)", FoodTraits.Gluten | FoodTraits.Milk, FoodTraits.None)]
    public void OfferFreesNothing_AndTheAddedFoodStays(string name, string line, FoodTraits contains, FoodTraits may)
    {
        var profile = Knowledge.LookupProfile(name, line)!;

        Assert.Equal(contains, profile.Contains & contains);
        Assert.Equal(may, profile.MayContain & may);
    }

    [Theory]
    [InlineData("reis ohne salz", "Reis ohne Salz, mit Tomaten, bei Bedarf vegan")]
    [InlineData("reis ohne salz", "Reis (ggf. glutenfrei) ohne Salz, mit Tomaten")]
    [InlineData("butter oder margarine ohne salz", "Butter oder evtl. laktosefreie Margarine ohne Salz, mit Tomaten")]
    [InlineData("butter oder evtl. vegane butter ohne salz", "Butter oder evtl. vegane Butter ohne Salz, mit Tomaten")]
    public void HistamineOutsideTheName_StaysNextToAnOffer(string name, string line)
    {
        Assert.NotEqual(ToleranceClass.WellTolerated, Knowledge.LookupProfile(name, line)!.Histamine.Class);
        Assert.DoesNotContain(Knowledge.FindAll(name, line, CookingContext.Any), s => s.Fixes?.Histamine is true);
    }

    /// <summary>Every word that adds a food ends an offered exclusion, in the line and where the parser made it an "und".</summary>
    [Theory]
    [InlineData("nudeln", "Nudeln, bei Bedarf ohne Ei inkl. Speck", FoodTraits.Meat)]
    [InlineData("nudeln", "Nudeln, auf Wunsch ohne Ei plus 100 g Speck", FoodTraits.Meat)]
    [InlineData("brot", "Brot, bei Bedarf ohne Nüsse plus Käse", FoodTraits.Milk)]
    [InlineData("reis", "Reis, evtl. ohne Salz zzgl. 2 EL Butter", FoodTraits.Milk)]
    [InlineData("salat ohne zucker", "Salat ohne Zucker, auf Wunsch ohne Zwiebeln plus Garnelen", FoodTraits.Crustaceans)]
    [InlineData("salat", "Salat, evtl. ohne Zwiebeln auf Toast", FoodTraits.Gluten)]
    [InlineData("nudeln ohne salz", "Nudeln ohne Salz, auf Bedarf glutenfrei", FoodTraits.Gluten)]
    public void FoodAddedBehindAnOfferedExclusion_Counts(string name, string line, FoodTraits load) =>
        Assert.Equal(load, Knowledge.LookupProfile(name, line)!.Contains & load);

    [Theory]
    [InlineData("reis", "Reis, bei Bedarf ohne Salz, mit Tomaten")]
    [InlineData("reis", "Reis, bei Bedarf ohne Salz mit Tomaten")]
    [InlineData("reis", "Reis, evtl. ohne Salz, inkl. Tomaten")]
    [InlineData("reis auf wunsch ohne zwiebeln", "Reis auf Wunsch ohne Zwiebeln, mit Tomaten")]
    [InlineData("salat und wahlweise ohne zwiebeln", "Salat, wahlweise ohne Zwiebeln, dazu Tomaten")]
    [InlineData("tomaten evtl. ohne haut mit reis", "Tomaten evtl. ohne Haut mit Reis")]
    [InlineData("reis und ggf. ohne zwiebeln und tomate", "Reis, ggf. ohne Zwiebeln plus Tomaten")]
    public void HistamineBehindAnOfferedExclusion_Counts(string name, string line) =>
        Assert.NotEqual(ToleranceClass.WellTolerated, Knowledge.LookupProfile(name, line)!.Histamine.Class);

    /// <summary>The gap an added food leaves is the same whether the exclusion in front of it is offered or certain.</summary>
    [Theory]
    [InlineData("brot", "Brot, bei Bedarf ohne Nüsse, mit Käse", "Brot, ohne Nüsse, mit Käse")]
    [InlineData("brot", "Brot, bei Bedarf ohne Nüsse und mit Käse", "Brot, ohne Nüsse und mit Käse")]
    public void GapBehindAnOfferedExclusion_Stays(string name, string offered, string certain)
    {
        Assert.NotEqual(KnowledgeGap.None, Knowledge.GapOf(name, certain));
        Assert.Equal(Knowledge.GapOf(name, certain), Knowledge.GapOf(name, offered));
    }

    /// <summary>A " / " the parser left in the name is no choice: what only the line adds must not be lost.</summary>
    [Theory]
    [InlineData("nudeln / ggf. glutenfreie nudeln ohne ei", "200 g Nudeln / ggf. glutenfreie Nudeln ohne Ei, mit Speck", FoodTraits.Gluten | FoodTraits.Meat)]
    [InlineData("nudeln / bei bedarf glutenfreie nudeln ohne ei", "200 g Nudeln / bei Bedarf glutenfreie Nudeln ohne Ei, mit Käse", FoodTraits.Gluten | FoodTraits.Milk)]
    [InlineData("joghurt / bei bedarf laktosefreier joghurt", "Joghurt / bei Bedarf laktosefreier Joghurt, mit Nüssen", FoodTraits.Milk | FoodTraits.TreeNuts)]
    [InlineData("mehl / wahlweise glutenfreies mehl ohne zusätze", "Mehl / wahlweise glutenfreies Mehl ohne Zusätze, inkl. Ei", FoodTraits.Gluten | FoodTraits.Egg)]
    [InlineData("nudeln / ggf. vegane nudeln ohne salz", "Nudeln / ggf. vegane Nudeln ohne Salz, mit Tomaten", FoodTraits.Nightshades)]
    [InlineData("mehl oder stärke / ggf. glutenfreies mehl", "Mehl oder Stärke / ggf. glutenfreies Mehl", FoodTraits.Gluten)]
    public void OfferBehindASlash_KeepsBothFoods(string name, string line, FoodTraits loads) =>
        Assert.Equal(loads, Knowledge.LookupProfile(name, line)!.Contains & loads);

    /// <summary>As part of the pick the offered word would free the added food as well.</summary>
    [Theory]
    [InlineData("reis oder wahlweise veganer reis mit speck", FoodTraits.Meat)]
    [InlineData("nudeln oder evtl. vegane nudeln ohne salz auf käse", FoodTraits.Milk)]
    public void OfferedPickThatAddsAFood_KeepsItsLoad(string line, FoodTraits load) =>
        Assert.Equal(load, Knowledge.LookupProfile(line, line)!.Contains & load);

    /// <summary>
    /// Whatever joins the next food to an offered "ohne", the line is at least as strict as with a certain one, under every
    /// name the parser may give it: the line itself, commas as "und", only what stands in front of the comma, or cut behind
    /// the "je" of "oder je nach Wunsch".
    /// </summary>
    [Theory]
    [InlineData("in")]
    [InlineData("und")]
    [InlineData("&")]
    [InlineData("+")]
    [InlineData("/")]
    [InlineData("-")]
    [InlineData(";")]
    [InlineData(",")]
    [InlineData(", mit")]
    [InlineData("mit")]
    [InlineData("und mit")]
    [InlineData("sowie")]
    [InlineData("u.")]
    [InlineData("bzw.")]
    [InlineData("oder")]
    [InlineData("an")]
    [InlineData("auf")]
    [InlineData("aus")]
    [InlineData("zu")]
    [InlineData("unter")]
    [InlineData("plus")]
    [InlineData("inkl.")]
    [InlineData(", dazu")]
    [InlineData("samt")]
    [InlineData("nebst")]
    public void OfferedExclusion_IsNeverMilderThanACertainOne(string joiner)
    {
        string[] offers = ["bei Bedarf", "auch", "nicht"];
        string[] foods = ["Sahne", "100 g Thunfisch", "Blubber"];
        string[] fronts = ["Butter, ", "Reis ("];
        (string, string)[] starts = [.. offers.SelectMany(o => fronts.Select(f => (o, f))), ("je nach Wunsch", "Butter oder ")];
        foreach (var ((offer, front), food) in starts.SelectMany(s => foods.Select(f => (s, f))))
        {
            var (offered, certain) = (Line($"{offer} "), Line(string.Empty));
            foreach (var (name, plain) in Names(offered).Zip(Names(certain)))
            {
                var expected = Knowledge.LookupProfile(plain, certain) ?? Nothing;
                var actual = Knowledge.LookupProfile(name, offered) ?? Nothing;

                Assert.True((expected.Contains & ~actual.Contains) == FoodTraits.None, $"{offered} [{name}]: {expected.Contains & ~actual.Contains}");
                Assert.True((expected.MayContain & ~(actual.Contains | actual.MayContain)) == FoodTraits.None, $"{offered} [{name}]: may {expected.MayContain}");
                Assert.True(actual.Histamine.Class <= expected.Histamine.Class, $"{offered} [{name}]: histamine");
                Assert.True(Knowledge.GapOf(name, offered) != KnowledgeGap.None || Knowledge.GapOf(plain, certain) == KnowledgeGap.None, $"{offered} [{name}]: gap");
                Assert.True(actual.Lactose.Load >= expected.Lactose.Load, $"{offered} [{name}]: lactose");
            }

            string Line(string offerWord)
            {
                return $"{front}{offerWord}ohne Salz {joiner} {food}".Replace(" ,", ",", StringComparison.Ordinal) + (front[^1] == '(' ? ")" : string.Empty);
            }
        }

        static string[] Names(string line)
        {
            var lower = CultureInfo.InvariantCulture.TextInfo.ToLower(line);
            string[] names = [lower, lower.Replace(", ", " und ", StringComparison.Ordinal), lower.Split([',', '('])[0].Trim()];
            return lower.StartsWith("butter oder ", StringComparison.Ordinal) ? [.. names, lower.Split([" nach wunsch", " ohne"], StringSplitOptions.None)[0]] : names;
        }
    }

    [Theory]
    [InlineData("lachs auf wunsch ohne haut in sahnesauce", "Lachs auf Wunsch ohne Haut in Sahnesauce", FoodTraits.Milk)]
    [InlineData("garnelen ggf. ohne schale in sojasauce", "Garnelen ggf. ohne Schale in Sojasauce", FoodTraits.Soy | FoodTraits.Gluten)]
    [InlineData("brot auf wunsch ohne zwiebeln in speck", "Brot auf Wunsch ohne Zwiebeln in Speck", FoodTraits.Pork)]
    [InlineData("salat und wahlweise ohne zwiebeln und speck", "Salat, wahlweise ohne Zwiebeln + Speck", FoodTraits.Meat)]
    [InlineData("brot und bei bedarf ohne nüsse und käse", "Brot, bei Bedarf ohne Nüsse und Käse", FoodTraits.Milk)]
    [InlineData("nudeln falls nötig ohne nüsse/speck", "Nudeln falls nötig ohne Nüsse/Speck", FoodTraits.Meat)]
    public void FoodJoinedToAnOfferedExclusion_Counts(string name, string line, FoodTraits load) =>
        Assert.Equal(load, Knowledge.LookupProfile(name, line)!.Contains & load);

    /// <summary>What a recipe offers to leave out may be in the dish, and only the "ohne" of the line names it.</summary>
    [Theory]
    [InlineData("Reis (auch ohne {0})")]
    [InlineData("Reis (evtl. ohne {0})")]
    [InlineData("Reis, bei Bedarf ohne {0}")]
    [InlineData("Reis (nicht ohne {0})")]
    [InlineData("Reis (nicht ganz ohne {0})")]
    [InlineData("Reis (am besten ohne {0})")]
    [InlineData("Reis (möglichst ohne {0})")]
    [InlineData("Reis (nach Möglichkeit ohne {0})")]
    [InlineData("Reis (besser ohne {0})")]
    [InlineData("Reis (am allerbesten ohne {0})")]
    [InlineData("Reis, im Idealfall ohne {0}")]
    [InlineData("Reis, optimalerweise ohne {0}")]
    [InlineData("Reis (am besten ganz ohne {0})")]
    [InlineData("Reis (evtl. völlig ohne {0})")]
    [InlineData("Reis (auch mal ohne {0})")]
    [InlineData("Reis (auch gut ohne {0})")]
    [InlineData("Reis (nie ohne {0})")]
    [InlineData("Reis (auf keinen Fall ohne {0})")]
    [InlineData("Reis (ohne Salz, auch ohne {0})")]
    [InlineData("Reis (je nach Wunsch ohne {0}), gekocht")]
    [InlineData("Reis (evtl. ohne {0}) und Mais")]
    [InlineData("Reis (evtl. ohne Salz und ohne {0})")]
    [InlineData("Reis (evtl. ohne Salz, ohne {0})")]
    [InlineData("Reis (evtl. ohne Gluten und ohne {0})")]
    [InlineData("Reis ((möglichst) ohne {0})")]
    public void FoodThatMayBeLeftOut_MayBeInIt(string wording)
    {
        ArgumentNullException.ThrowIfNull(wording);
        var name = wording.Contains("Mais", StringComparison.Ordinal) ? "reis und mais" : "reis";
        var (butter, tomato, certain) = (Read("Butter"), Read("Tomaten"), Knowledge.LookupProfile("reis", "Reis (ohne Butter)") ?? Nothing);

        Assert.True(butter.MayContain.HasFlag(FoodTraits.Milk));
        Assert.False(butter.Contains.HasFlag(FoodTraits.Milk));
        Assert.NotEqual(LactoseLoad.None, butter.Lactose.Load);
        Assert.NotEqual(ToleranceClass.WellTolerated, tomato.Histamine.Class);
        Assert.False(certain.MayContain.HasFlag(FoodTraits.Milk));

        IntoleranceProfile Read(string food)
        {
            return Knowledge.LookupProfile(name, string.Format(CultureInfo.InvariantCulture, wording, food)) ?? Nothing;
        }
    }

    /// <summary>The butter the rice may come with has its own swap, although the name holds no butter.</summary>
    [Fact]
    public void FoodThatMayBeLeftOut_HasItsSwap() =>
        Assert.Contains(
            Knowledge.FindAll("reis", "Reis (evtl. ohne Butter)", CookingContext.Any),
            s => !s.LabelCheck && s.Fixes is { Lactose: true } fixes && fixes.Traits.HasFlag(FoodTraits.Milk));

    /// <summary>"Am besten ohne" is a wish, so it takes nothing away from what the food itself holds.</summary>
    [Fact]
    public void PreferredExclusion_LeavesNothingOut()
    {
        Assert.True(Knowledge.LookupProfile("gemüsebrühe", "Gemüsebrühe (am besten ohne Sellerie)")!.MayContain.HasFlag(FoodTraits.Celery));
        Assert.False(Knowledge.LookupProfile("gemüsebrühe", "Gemüsebrühe (ohne Sellerie)")!.MayContain.HasFlag(FoodTraits.Celery));
        Assert.Equal(LactoseLoad.High, Knowledge.LookupProfile("milch", "Milch (möglichst ohne Laktose)")!.Lactose.Load);
    }

    /// <summary>The wish speaks of how the food is made, so the "ohne" behind it is certain.</summary>
    [Theory]
    [InlineData("gemüsebrühe", "Gemüsebrühe, selbst gemacht schmeckt besser, ohne Sellerie", FoodTraits.Celery)]
    [InlineData("gemüsebrühe ohne sellerie", "Gemüsebrühe (selbst gemacht am besten) ohne Sellerie", FoodTraits.Celery)]
    [InlineData("reis", "Reis, weich am besten, ohne Butter", FoodTraits.Milk)]
    public void WishInFrontOfAComma_LeavesTheOhneCertain(string name, string line, FoodTraits gone)
    {
        var profile = Knowledge.LookupProfile(name, line) ?? Nothing;

        Assert.Equal(FoodTraits.None, (profile.Contains | profile.MayContain) & gone);
    }

    /// <summary>The milk is free of lactose already, so what is left is that of the cream, and no swap for the milk takes it away.</summary>
    [Theory]
    [InlineData("Milch, laktosefrei, evtl. ohne Sahne")]
    [InlineData("Milch, laktosefrei, mit oder ohne Sahne")]
    public void SwapOfAFreedFood_LeavesTheLactoseOfTheOptionalOne(string line)
    {
        var swaps = Knowledge.FindAll("milch", line, CookingContext.Any);

        Assert.NotEmpty(swaps);
        Assert.DoesNotContain(swaps, s => s.Fixes?.Lactose is true);
        Assert.DoesNotContain(swaps, s => s.ToDisplay == "Laktosefreie Milch");
    }

    /// <summary>Gluten or lactose is no food that could be in the dish next to the oats, and the fat of the mince is none either.</summary>
    [Theory]
    [InlineData("haferflocken", "Haferflocken", "Gluten")]
    [InlineData("reis", "Reis", "Laktose")]
    [InlineData("reis", "Reis", "Milchzucker")]
    [InlineData("reis", "Reis", "Sorbitol")]
    [InlineData("reis", "Reis", "Fruchtzucker")]
    [InlineData("reis", "Reis", "Fruktose")]
    [InlineData("reis", "Reis", "Allergene")]
    [InlineData("reis", "Reis", "Milcheiweiß")]
    [InlineData("hackfleisch", "Hackfleisch", "Fett")]
    [InlineData("ente", "Ente", "Innereien")]
    [InlineData("hähnchenbrust", "Hähnchenbrust", "Haut und Knochen")]
    [InlineData("hähnchenbrust", "Hähnchenbrust", "Knochen und ohne Haut")]
    [InlineData("lachs", "Lachs", "Knochen")]
    public void LoadThatMayBeLeftOut_IsNoFurtherFood(string name, string food, string load)
    {
        var plain = Knowledge.LookupProfile(name, food) ?? Nothing;
        var offered = Knowledge.LookupProfile(name, $"{food} (evtl. ohne {load})") ?? Nothing;

        Assert.Equal((plain.Contains, plain.MayContain), (offered.Contains, offered.MayContain));
        Assert.Equal((plain.Histamine.Class, plain.Lactose.Load), (offered.Histamine.Class, offered.Lactose.Load));
    }

    /// <summary>What the line says for certain stays, whatever else its bracket offers to leave out.</summary>
    [Theory]
    [InlineData("Nudeln", "glutenfrei", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("Brot", "frisch, glutenfrei", FoodTraits.Gluten)]
    [InlineData("Joghurt", "laktosefrei", FoodTraits.None)]
    [InlineData("Sahne", "laktosefrei", FoodTraits.None)]
    [InlineData("Käse", "vegan", FoodTraits.Milk)]
    [InlineData("Käse", "glutenfrei und vegan", FoodTraits.Milk)]
    [InlineData("Hackfleisch", "vegan", FoodTraits.Meat)]
    public void CertainFreeWord_StaysNextToAnOffer(string food, string free, FoodTraits gone)
    {
        string[] offers = ["evtl.", "am besten", "möglichst"];
        string[] leftOut = ["Salz", "Tomaten"];
        string[] wordings = ["{0} ({1}, {2} ohne {3})", "{0} ({1} und {2} ohne {3})", "{0} ({2} ohne {3}, {1})", "{0}, {1}, {2} ohne {3}",
            "{0}, {2} ohne {3}, {1}", "{0}, {2} ohne {3} ({1})", "{0} ({2} ohne {3}) {1}", "{0} ({2} ohne {3}), {1}", "{0}, {2} ohne {3}, aber {1}"];
#pragma warning disable CA1308 // names are lower case by design
        var name = food?.ToLowerInvariant() ?? string.Empty;
#pragma warning restore CA1308
        foreach (var line in wordings.SelectMany(w => offers.SelectMany(o => leftOut.Select(x => string.Format(CultureInfo.InvariantCulture, w, food, free, o, x)))))
        {
            var profile = Knowledge.LookupProfile(name, line) ?? Nothing;

            Assert.True(((profile.Contains | profile.MayContain) & gone) == FoodTraits.None, line);
            Assert.True(profile.Lactose.Load == LactoseLoad.None, line);
            Assert.True(
                profile.Histamine.Class != ToleranceClass.WellTolerated || !line.Contains("Tomaten", StringComparison.Ordinal), line);
        }
    }

    /// <summary>The food left out for certain ("glutenfrei, auch ohne") does not come back through another offer of the line.</summary>
    [Fact]
    public void CertainExclusion_StaysNextToAnOffer()
    {
        var profile = Knowledge.LookupProfile("kekse und glutenfrei und auch ohne nüsse", "Kekse, glutenfrei, auch ohne Nüsse, evtl. ohne Ei")!;

        Assert.Equal(FoodTraits.None, (profile.Contains | profile.MayContain) & FoodTraits.TreeNuts);
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Egg));
    }

    /// <summary>Only the yoghurt is free of lactose; what may come with it keeps its own, a milder or a stricter one.</summary>
    [Theory]
    [InlineData("joghurt", "Joghurt, laktosefrei, mit oder ohne Butter", LactoseLoad.Low)]
    [InlineData("joghurt", "Joghurt, laktosefrei, evtl. ohne Butter", LactoseLoad.Low)]
    [InlineData("joghurt", "Joghurt, laktosefrei, mit oder ohne Sahne", LactoseLoad.High)]
    [InlineData("butter", "Butter, laktosefrei, mit oder ohne Joghurt", LactoseLoad.High)]
    [InlineData("joghurt", "Joghurt (laktosefrei, evtl. ohne Butter)", LactoseLoad.Low)]
    [InlineData("joghurt", "Joghurt (laktosefrei, evtl. ohne Sahne)", LactoseLoad.High)]
    [InlineData("joghurt", "Joghurt (evtl. ohne Sahne, laktosefrei)", LactoseLoad.None)]
    [InlineData("joghurt", "Joghurt, mit oder ohne Butter", LactoseLoad.High)]
    public void LactoseOfAnOptionalFood_IsItsOwn(string name, string line, LactoseLoad load) =>
        Assert.Equal(load, Knowledge.LookupProfile(name, line)!.Lactose.Load);

    [Theory]
    [InlineData("reis evtl. ohne zucker und blubber", "Reis evtl. ohne Zucker, Blubber")]
    [InlineData("reis und nicht ohne salz", "Reis, nicht ohne Salz, mit Käse")]
    public void UnratedFoodBehindAnOfferedExclusion_LeavesTheLineOpen(string name, string line) =>
        Assert.NotEqual(KnowledgeGap.None, Knowledge.GapOf(name, line));

    /// <summary>The butter's own swaps must not take the lactose off the cream, which stays in the dish.</summary>
    [Fact]
    public void SwapOfTheFood_KeepsTheLoadOfTheAddedOne()
    {
        var swaps = Knowledge.FindAll("butter", "Butter, ggf. ohne Salz, mit Sahne", CookingContext.Any);

        Assert.NotEmpty(swaps);
        Assert.Equal(swaps.Count, swaps.DistinctBy(s => s.ToDisplay).Count());
        Assert.Equal(
            Knowledge.FindAll("butter", "Butter, ohne Salz, mit Sahne", CookingContext.Any).Where(s => s.Fixes!.Lactose).Select(s => s.ToDisplay).Order(),
            swaps.Where(s => s.Fixes!.Lactose).Select(s => s.ToDisplay).Order());
    }

    /// <summary>The offered word stays only with a pick that is one food; anything next to it may be another one.</summary>
    [Theory]
    [InlineData("und")]
    [InlineData("sowie")]
    [InlineData("u.")]
    [InlineData("&")]
    [InlineData("+")]
    [InlineData("/")]
    [InlineData("-")]
    [InlineData(",")]
    [InlineData(";")]
    [InlineData("mit")]
    [InlineData("in")]
    [InlineData("an")]
    [InlineData("auf")]
    [InlineData("plus")]
    [InlineData("samt")]
    [InlineData("dazu")]
    public void OfferedPickJoinedToAFood_KeepsItsLoad(string joiner)
    {
        (string Food, FoodTraits Load)[] foods = [("speck", FoodTraits.Meat), ("thunfisch", FoodTraits.Fish), ("eier", FoodTraits.Egg), ("käse", FoodTraits.Milk)];
        foreach (var (food, load) in foods)
        {
            foreach (var line in new[] { $"reis oder wahlweise veganer reis {joiner} {food}", $"reis oder evtl. veganer reis{joiner}{food}" }.Take(joiner is "-" or "/" or "," ? 2 : 1))
            {
                Assert.True(Knowledge.LookupProfile(line, line)!.Contains.HasFlag(load), line);
            }

            var cut = $"Reis oder je nach Wunsch veganer Reis {joiner} {food}";
            Assert.True(Knowledge.LookupProfile("reis oder je", cut)!.Contains.HasFlag(load), cut);
        }
    }

    /// <summary>The parser cuts these names inside the offer; what stands behind it is only in the line.</summary>
    [Theory]
    [InlineData("nudeln oder je", "Nudeln oder je nach Wunsch glutenfreie Nudeln mit Speck", FoodTraits.Gluten | FoodTraits.Meat | FoodTraits.Pork)]
    [InlineData("nudeln oder je", "Nudeln oder je nach Bedarf glutenfreie Nudeln mit Garnelen", FoodTraits.Gluten | FoodTraits.Crustaceans)]
    [InlineData("mehl oder je", "Mehl oder je nach Wunsch glutenfreie Haferflocken und Eier", FoodTraits.Gluten | FoodTraits.Egg)]
    [InlineData("sahne oder je", "200 g Sahne oder je nach Verträglichkeit laktosefreie Sahne mit Eiern", FoodTraits.Milk | FoodTraits.Egg)]
    [InlineData("butter oder je", "Butter oder je nach Wunsch vegane Margarine und Thunfisch", FoodTraits.Milk | FoodTraits.Fish)]
    [InlineData("reis oder je", "Reis oder je nach Wunsch ohne Zwiebeln inkl. Thunfisch", FoodTraits.Fish)]
    [InlineData("butter oder je", "Butter oder je nach Bedarf vegane Butter & Sellerie", FoodTraits.Milk | FoodTraits.Celery)]
    [InlineData("nudeln oder je", "Nudeln oder je nach Wunsch glutenfreie Nudeln in Walnüsse", FoodTraits.Gluten | FoodTraits.Walnut)]
    [InlineData("mehl oder je", "Mehl oder je nach Unverträglichkeit ohne Salz mit Käse", FoodTraits.Gluten | FoodTraits.Milk)]
    [InlineData("nudeln oder je", "Nudeln oder je nach Wunsch glutenfreie Nudeln und Eier", FoodTraits.Gluten | FoodTraits.Egg)]
    [InlineData("je", "200 g je nach Wunsch glutenfreie Nudeln mit Garnelen", FoodTraits.Gluten | FoodTraits.Crustaceans)]
    [InlineData("nudeln je", "Nudeln, glutenfrei je nach Wunsch, mit Käse", FoodTraits.Gluten | FoodTraits.Milk)]
    public void NameCutInsideTheOffer_KeepsWhatOnlyTheLineSays(string name, string line, FoodTraits loads)
    {
        Assert.Equal(loads, Knowledge.LookupProfile(name, line)!.Contains & loads);
        Assert.NotEqual(KnowledgeGap.None, Knowledge.GapOf(name, line));
    }

    [Fact]
    public void OfferedPickThatAddsAFood_IsShownWithoutTheOffer() =>
        Assert.Equal("Mehl oder Mehl mit backpulver", Knowledge.DisplayName("mehl oder evtl. glutenfreies mehl mit backpulver", "Mehl oder evtl. glutenfreies Mehl mit Backpulver"));

    [Theory]
    [InlineData("müsli mit oder ohne nüsse", "Müsli mit oder ohne Nüsse, bei Bedarf glutenfrei")]
    [InlineData("suppe ohne zucker inkl. nüsse", "Suppe ohne Zucker inkl. Nüsse, evtl. vegan")]
    public void ShownName_KeepsTheWordsOfTheRecipe(string name, string line) =>
        Assert.Equal(Knowledge.DisplayName(name), Knowledge.DisplayName(name, line));

    /// <summary>In small letters and without a joiner two foods look like one with a describing word.</summary>
    [Theory]
    [InlineData("käse hack (vegetarisch oder evtl. vegan)", FoodTraits.Meat)]
    [InlineData("butter milch (vegan oder evtl. pflanzlich)", FoodTraits.Milk)]
    public void TwoFoodsInSmallLetters_KeepTheirLoad(string line, FoodTraits load) =>
        Assert.Equal(load, Knowledge.LookupProfile(line, line)!.Contains & load);
}
