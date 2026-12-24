using System.Globalization;
using DAOlicious.Domain;
using Xunit;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// A free-from word the recipe only offers ("Mehl, bei Bedarf glutenfrei") or recommends ("am besten glutenfrei") frees nothing; the
/// lines of the golden set (traits-golden.txt) hold the everyday wordings.
/// </summary>
public sealed class OfferedFreeWordsTests
{
    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();
    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("Mehl, {0} glutenfrei")]
    [InlineData("Mehl ({0} glutenfrei)")]
    [InlineData("Mehl, glutenfrei {0}")]
    [InlineData("Mehl (glutenfrei, {0})")]
    [InlineData("Mehl glutenfrei ({0})")]
    [InlineData("200 g {0} glutenfreies Mehl")]
    [InlineData("200 g ({0}) glutenfreies Mehl")]
    [InlineData("Mehl, {0} auch glutenfrei")]
    [InlineData("Mehl, {0} eine glutenfreie Mischung")]
    [InlineData("Mehl, {0} laktose- und glutenfrei")]
    [InlineData("Mehl, {0} vegan und glutenfrei")]
    public void OfferedGlutenFree_KeepsTheGluten(string line)
    {
        string[] offers =
        [
            "bei Bedarf", "nach Bedarf", "je nach Bedarf", "ggf.", "ggfs.", "gegebenenfalls", "evtl.", "eventuell", "falls nötig", "wenn gewünscht",
            "optional", "wahlweise", "auf Wunsch", "nach Wunsch", "nach Belieben", "bei Zöliakie", "bei Glutenunverträglichkeit",
            "ev.", "event.", "im Bedarfsfall", "notfalls", "falls Zöliakie", "falls Zöliakie vorliegt",
        ];
        foreach (var written in offers.Select(o => line.Replace("{0}", o, StringComparison.Ordinal)))
        {
            Assert.True(Matcher.Match("mehl", written).Contains.HasFlag(FoodTraits.Gluten | FoodTraits.Wheat), written);
        }
    }

    [Theory]
    [InlineData("Mehl, {0} glutenfrei")]
    [InlineData("Mehl ({0} glutenfrei)")]
    [InlineData("Mehl ({0}) glutenfrei")]
    [InlineData("200 g {0} glutenfreies Mehl")]
    [InlineData("Mehl, {0} ein glutenfreies")]
    [InlineData("Mehl, {0} vegan und glutenfrei")]
    [InlineData("Mehl, {0} frisch und glutenfrei")]
    [InlineData("Mehl oder {0} glutenfreies Mehl")]
    [InlineData("veganes, {0} glutenfreies Mehl")]
    public void RecommendedGlutenFree_KeepsTheGluten(string line)
    {
        string[] advice =
        [
            "am besten", "am liebsten", "am allerbesten", "möglichst", "mögl.", "bevorzugt", "bevorzugterweise", "vorzugsweise", "vorzugsw.",
            "idealerweise", "ideal", "ideal wäre", "optimal", "optimalerweise", "im Idealfall", "nach Möglichkeit", "besser", "lieber", "eher",
            "empfohlen", "Empfehlung", "wir empfehlen", "ich nehme", "bei uns", "am besten ist", "am besten eignet sich",
        ];
        foreach (var written in advice.Select(a => line.Replace("{0}", a, StringComparison.Ordinal)))
        {
            Assert.True(Matcher.Match("mehl", written).Contains.HasFlag(FoodTraits.Gluten | FoodTraits.Wheat), written);
        }
    }

    [Fact]
    public void LongLineOfAdvice_IsReadInNoTime()
    {
        foreach (var part in (string[])["am besten ", "am besten frisch und ", "glutenfrei, am besten ", "glutenfrei, am besten glutenfreie ", "fein am besten, auch glutenfrei, ", "glutenfrei bevorzugt, ", "ideal wäre", " ", "wir "])
        {
            var line = "Mehl " + string.Concat(Enumerable.Repeat(part, 20_000 / part.Length));
            var started = TimeProvider.System.GetTimestamp();
            _ = Matcher.Match("mehl", line);
            var took = TimeProvider.System.GetElapsedTime(started);
            Assert.True(took < TimeSpan.FromSeconds(5), $"{part}: {took}");
        }
    }

    [Theory]
    [InlineData("Mehl (glutenfrei bevorzugt)")]
    [InlineData("Mehl, glutenfrei empfohlen")]
    [InlineData("Mehl, glutenfrei, am besten")]
    [InlineData("Mehl (glutenfrei ist besser)")]
    [InlineData("Mehl (glutenfrei wird empfohlen)")]
    [InlineData("Mehl, glutenfrei wäre ideal")]
    [InlineData("Paniermehl, am besten selbst gemacht und glutenfrei")]
    [InlineData("Nudeln, am besten glutenfrei, mit Ei")]
    public void AdviceBehindOrNextToMore_KeepsTheGluten(string line) =>
        Assert.True(Matcher.Match("mehl", line).Contains.HasFlag(FoodTraits.Gluten), line);

    [Theory]
    [InlineData("mehl", "Mehl, am besten Type 550, glutenfrei")]
    [InlineData("mehl", "Mehl, glutenfrei, möglichst fein")]
    [InlineData("mehl", "Mehl, glutenfrei, ideal für Kuchen")]
    [InlineData("mehl", "Mehl, glutenfrei, mögl. fein")]
    [InlineData("glutenfreies mehl", "glutenfreies Mehl, bevorzugt Reismehl")]
    [InlineData("nudeln", "Nudeln (glutenfrei), lieber etwas mehr")]
    [InlineData("mehl", "Mehl, glutenfrei (Empfehlung: Schär)")]
    [InlineData("nudeln", "Nudeln (glutenfrei, am besten: Penne)")]
    [InlineData("nudeln", "Nudeln, glutenfrei – bei uns: Barilla")]
    [InlineData("brot", "Brot, selbst gebacken am besten, glutenfrei")]
    [InlineData("nudeln", "Nudeln, frisch bevorzugt, glutenfrei")]
    [InlineData("nudeln", "Nudeln (frisch bevorzugt) glutenfrei")]
    [InlineData("nudeln", "Nudeln, am besten frisch, glutenfrei")]
    [InlineData("mehl", "Mehl, Type 405 empfohlen, glutenfrei")]
    [InlineData("nudeln", "Nudeln, frisch bevorzugt (glutenfrei)")]
    [InlineData("nudeln", "Nudeln, frisch bevorzugt – glutenfrei")]
    [InlineData("nudeln", "Nudeln, frisch bevorzugt - glutenfrei")]
    [InlineData("mehl", "Mehl, glutenfrei (Empfehlung: „Schär“)")]
    [InlineData("mehl", "Mehl, glutenfrei, laktosefrei bevorzugt")]
    [InlineData("glutenfreie nudeln", "glutenfreie Nudeln, am besten glutenfreie Spaghetti")]
    [InlineData("nudeln", "Nudeln, glutenfrei (wir verwenden glutenfreie Spaghetti)")]
    [InlineData("eier und glutenfreie nudeln", "Eier, am besten bio und glutenfreie Nudeln")]
    [InlineData("glutenfreie nudeln", "250 g glutenfreie Nudeln (gekocht), am besten glutenfreie Spaghetti")]
    [InlineData("glutenfreies mehl", "glutenfreies Mehl, gesiebt, ich nehme glutenfreies Mehl von Schär")]
    public void AdviceAboutSomethingElse_LeavesTheFreeWord(string name, string line) =>
        Assert.False(Matcher.Match(name, line).Contains.HasFlag(FoodTraits.Gluten), line);

    [Theory]
    [InlineData("hackfleisch", "500 g Hackfleisch, vegan (Empfehlung: Rügenwalder)", FoodTraits.Meat)]
    [InlineData("hackfleisch", "500 g Hackfleisch, vegan (wir verwenden: Beyond Meat)", FoodTraits.Meat)]
    [InlineData("hackfleisch", "Hackfleisch, gut gewürzt am besten, vegan", FoodTraits.Meat)]
    [InlineData("butter", "Butter, vegan (bei uns: Alsan)", FoodTraits.Milk)]
    [InlineData("butter", "Butter (vegan, ideal: Alsan)", FoodTraits.Milk)]
    [InlineData("butter", "Butter, vegan, am besten: Alsan", FoodTraits.Milk)]
    [InlineData("sahne", "200 ml Sahne, vegan (bei uns: Hafersahne)", FoodTraits.Milk)]
    [InlineData("hackfleisch", "Hackfleisch, vegan (Empfehlung: „Rügenwalder“)", FoodTraits.Meat)]
    [InlineData("hackfleisch", "Hackfleisch, vegan (Empfehlung, siehe unten)", FoodTraits.Meat)]
    [InlineData("hackfleisch", "Hackfleisch, vegan (wir nehmen, was da ist)", FoodTraits.Meat)]
    [InlineData("hackfleisch", "Hackfleisch, vegan, wir nehmen, was da ist", FoodTraits.Meat)]
    [InlineData("hackfleisch", "Hackfleisch, vegan (Empfehlung; siehe Text)", FoodTraits.Meat)]
    [InlineData("butter", "Butter, vegan (Empfehlung; siehe Text)", FoodTraits.Milk)]
    [InlineData("vegane butter", "vegane Butter, zimmerwarm, am besten vegane Butter von Alsan", FoodTraits.Milk)]
    [InlineData("hackfleisch", "Hackfleisch, gut gewürzt am besten (vegan)", FoodTraits.Meat)]
    [InlineData("hackfleisch", "Hackfleisch, vegan, glutenfrei bevorzugt", FoodTraits.Meat)]
    [InlineData("butter", "Butter, vegan, laktosefrei empfohlen", FoodTraits.Milk)]
    [InlineData("vegane sahne", "vegane Sahne, am besten vegane Kochsahne", FoodTraits.Milk)]
    [InlineData("eier und veganer käse", "Eier, möglichst bio und veganer Käse", FoodTraits.Milk)]
    public void TipWhichVeganOneToBuy_KeepsItsPossibleSoy(string name, string line, FoodTraits replaced)
    {
        var traits = Matcher.Match(name, line);
        Assert.False(traits.Contains.HasFlag(replaced), line);
        Assert.True(traits.MayContain.HasFlag(FoodTraits.Soy), line);
    }

    [Theory]
    [InlineData("milch", "Milch, laktosefrei (wir verwenden: Minus L)")]
    [InlineData("joghurt", "Joghurt, cremig ist ideal, laktosefrei")]
    [InlineData("milch", "Milch, laktosefrei (wir verwenden laktosefreie Vollmilch)")]
    public void AdviceAboutSomethingElse_LeavesTheLactoseOut(string name, string line) =>
        Assert.NotEqual(LactoseLoad.High, Knowledge.LookupProfile(name, line)!.Lactose.Load);

    [Theory]
    [InlineData("Mehl, am besten feines glutenfreies")]
    [InlineData("Mehl, am besten frisches glutenfreies")]
    [InlineData("Mehl, ich nehme immer glutenfreies")]
    [InlineData("Mehl, am besten, glutenfrei")]
    [InlineData("Mehl, Empfehlung: glutenfrei")]
    [InlineData("Mehl, unsere Empfehlung: glutenfrei")]
    [InlineData("Mehl, unsere Empfehlung – glutenfrei")]
    [InlineData("Mehl am besten (glutenfrei)")]
    [InlineData("Mehl – am besten – glutenfrei")]
    [InlineData("200 Gramm Mehl am besten (glutenfrei)")]
    [InlineData("2 Tassen Mehl am besten (glutenfrei)")]
    [InlineData("1 1/2 Tassen Mehl am besten (glutenfrei)")]
    [InlineData("eine Tasse Mehl am besten (glutenfrei)")]
    [InlineData("helles Mehl bevorzugt (glutenfrei)")]
    [InlineData("Mehl (Type 405) am besten (glutenfrei)")]
    [InlineData("Mehl, für mich am besten (glutenfrei)")]
    [InlineData("Mehl, glutenfrei, am besten, gesiebt")]
    [InlineData("Mehl, glutenfrei mögl., gesiebt")]
    [InlineData("Mehl, glutenfrei vorzugsw., Type 405")]
    [InlineData("Mehl, glutenfrei bevorzugt, gesiebt")]
    [InlineData("glutenfreie Kekse, Mehl, am besten glutenfreies")]
    [InlineData("evtl. glutenfreies Dinkelmehl oder Mehl, am besten glutenfreies Mehl")]
    [InlineData("Mehl, am besten feines und glutenfreies Weizenmehl")]
    public void AdviceWithAWordBetween_KeepsTheGluten(string line) =>
        Assert.True(Matcher.Match("mehl", line).Contains.HasFlag(FoodTraits.Gluten), line);

    [Theory]
    [InlineData("mehl", "Mehl, Type 405 am besten, auch glutenfrei", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("mehl", "Mehl, Type 405 empfohlen, gerne vegan und glutenfrei", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("mehl", "Mehl, Type 405 am besten, lieber glutenfrei", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("nudeln", "Nudeln (frisch bevorzugt) auch glutenfrei", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("nudeln", "Nudeln, frisch am besten (gerne auch glutenfrei)", FoodTraits.Gluten | FoodTraits.Wheat)]
    [InlineData("butter", "Butter, weich am besten, auch vegan", FoodTraits.Milk)]
    [InlineData("butter", "Butter, weich ist ideal, gerne vegan", FoodTraits.Milk)]
    [InlineData("butter", "2 Esslöffel Butter am besten (vegan)", FoodTraits.Milk)]
    public void OfferBehindAdviceAboutSomethingElse_FreesNothing(string name, string line, FoodTraits kept) =>
        Assert.True(Matcher.Match(name, line).Contains.HasFlag(kept), line);

    [Fact]
    public void LactoseFreeOfferBehindAdviceAboutSomethingElse_KeepsTheLactose() =>
        Assert.Equal(LactoseLoad.High, Knowledge.LookupProfile("milch", "Milch, frisch am besten, auch laktosefrei")!.Lactose.Load);

    [Theory]
    [InlineData("Mehl (nicht glutenfrei)")]
    [InlineData("Mehl (nicht unbedingt glutenfrei)")]
    [InlineData("Mehl (kein glutenfreies)")]
    [InlineData("Mehl (auch glutenfrei möglich)")]
    [InlineData("Mehl (glutenfrei möglich)")]
    [InlineData("Mehl, glutenfrei nicht nötig")]
    [InlineData("Mehl (nicht vegan und glutenfrei)")]
    [InlineData("Mehl (nicht glutenfrei, auch vegan)")]
    [InlineData("Mehl (gerne glutenfrei)")]
    [InlineData("Mehl (für Allergiker glutenfrei)")]
    [InlineData("Mehl oder nicht glutenfreies Mehl")]
    [InlineData("Mehl (nach Bedarf, glutenfrei)")]
    [InlineData("Mehl, bei Glutenunverträglichkeit bitte glutenfreies Mehl")]
    public void GlutenFreeIsPossibleOrNotMeant_KeepsTheGluten(string line) =>
        Assert.True(Matcher.Match("mehl", line).Contains.HasFlag(FoodTraits.Gluten));

    [Theory]
    [InlineData("mehl", "Mehl (glutenfrei)")]
    [InlineData("glutenfreies mehl", "200 g glutenfreies Mehl nach Bedarf")]
    [InlineData("glutenfreies mehl", "glutenfreies Mehl, bei Bedarf mehr")]
    [InlineData("nudeln", "Nudeln (glutenfrei), bei Bedarf mehr")]
    [InlineData("nudeln", "Nudeln (glutenfrei), evtl. etwas Salz")]
    [InlineData("nudeln", "Nudeln (glutenfrei) nach Bedarf")]
    [InlineData("glutenfreie nudeln", "evtl. glutenfreie Nudeln")]
    [InlineData("glutenfreies mehl", "Optional: glutenfreies Mehl zum Bestäuben")]
    [InlineData("mehl", "Mehl (laktosefrei und auch glutenfrei)")]
    [InlineData("mehl", "Mehl (laktosefrei, auch glutenfrei)")]
    [InlineData("mehl", "Mehl, glutenfrei, nach Bedarf")]
    [InlineData("mehl", "Mehl (Type 405), glutenfrei, nach Belieben")]
    [InlineData("mehl", "100 g Mehl nach Bedarf, glutenfrei")]
    [InlineData("salz und glutenfreie nudeln", "Salz nach Bedarf, glutenfreie Nudeln")]
    [InlineData("nudeln", "Nudeln (glutenfrei, gerne auch vegan)")]
    [InlineData("gluten- und evtl. laktosefreie kekse", "200 g gluten- und evtl. laktosefreie Kekse")]
    [InlineData("brot", "Brot (nicht vegan, glutenfrei)")]
    [InlineData("laktose- und glutenfreie kekse", "evtl. laktose- und glutenfreie Kekse")]
    public void CertainGlutenFree_StaysFree(string name, string line) =>
        Assert.False(Matcher.Match(name, line).Contains.HasFlag(FoodTraits.Gluten));

    [Theory]
    [InlineData("milch", "200 ml Milch, bei Bedarf laktosefrei")]
    [InlineData("rahm", "200 ml Rahm (evtl. laktosefrei)")]
    [InlineData("laktosefreie milch", "200 ml evtl. laktosefreie Milch")]
    [InlineData("ggf. laktosefreie milch", "200 ml ggf. laktosefreie Milch")]
    [InlineData("milch", "200 ml Milch (bei Laktoseintoleranz laktosefrei)")]
    public void OfferedLactoseFree_KeepsTheLactoseAndNamesTheSwap(string name, string line)
    {
        Assert.Equal(LactoseLoad.High, Knowledge.LookupProfile(name, line)!.Lactose.Load);
        var swaps = Knowledge.FindAll(name, line, CookingContext.Any);
        Assert.Contains(swaps, s => s.ToDisplay.StartsWith("Laktosefrei", StringComparison.Ordinal));
        Assert.All(swaps, s => Assert.Equal(name, s.FromCanonical));
    }

    [Fact]
    public void OfferedWord_IsNotPartOfTheShownName()
    {
        Assert.Equal("Mehl", Knowledge.DisplayName("glutenfreies mehl", "200 g evtl. glutenfreies Mehl"));
        Assert.Equal("Mehl", Knowledge.DisplayName("laktose- und glutenfreies mehl", "200 g evtl. laktose- und glutenfreies Mehl"));
        Assert.Equal("Vegane kekse", Knowledge.DisplayName("vegane und evtl. glutenfreie kekse", "200 g vegane und evtl. glutenfreie Kekse"));
        Assert.Equal(Knowledge.DisplayName("glutenfreies mehl"), Knowledge.DisplayName("glutenfreies mehl", "200 g glutenfreies Mehl"));
    }

    /// <summary>"laktose-" in front of the offer gets the end it shares with it, a food in front of it the noun.</summary>
    [Theory]
    [InlineData("laktose- und ggf. glutenfreie kekse", "200 g laktose- und ggf. glutenfreie Kekse", "Laktosefreie kekse")]
    [InlineData("laktose- und evtl. glutenfreie kekse", "200 g laktose- und evtl. glutenfreie Kekse", "Laktosefreie kekse")]
    [InlineData("gluten- und evtl. laktosefreie kekse", "200 g gluten- und evtl. laktosefreie Kekse", "Glutenfreie kekse")]
    [InlineData("gluten- und evtl. laktose- und eifreie kekse", "200 g gluten- und evtl. laktose- und eifreie Kekse", "Glutenfreie kekse")]
    [InlineData("gluten- und bei bedarf laktosefreies brot", "gluten- und bei Bedarf laktosefreies Brot", "Glutenfreies brot")]
    [InlineData("gluten-, aber nicht laktosefreies brot", "gluten-, aber nicht laktosefreies Brot", "Glutenfreies brot")]
    [InlineData("vollkorn- und evtl. glutenfreie nudeln", "200 g Vollkorn- und evtl. glutenfreie Nudeln", "Vollkorn-nudeln")]
    [InlineData("weizen- und evtl. glutenfreie nudeln", "200 g Weizen- und evtl. glutenfreie Nudeln", "Weizen-nudeln")]
    [InlineData("müsli und nicht ohne nüsse", "Müsli und nicht ohne Nüsse", "Müsli")]
    public void OfferBetweenSharedParts_LeavesAWholeName(string name, string line, string shown)
    {
        Assert.Equal(shown, Knowledge.DisplayName(name, line));
        Assert.All(Knowledge.FindAll(name, line, CookingContext.Any), s => Assert.DoesNotContain("- und", s.ToDisplay, StringComparison.Ordinal));
    }

    [Fact]
    public void FoodInFrontOfTheOffer_IsNotReadAsFree() =>
        Assert.True(Knowledge.LookupProfile("weizen- und evtl. glutenfreie nudeln", "Weizen- und evtl. glutenfreie Nudeln")!
            .Contains.HasFlag(FoodTraits.Gluten | FoodTraits.Wheat));

    [Theory]
    [InlineData("butter", "Butter, bei Bedarf vegan", FoodTraits.Milk)]
    [InlineData("butter", "Butter (für Veganer: vegane Margarine)", FoodTraits.Milk)]
    [InlineData("hackfleisch", "Hackfleisch, wahlweise vegetarisch", FoodTraits.Meat)]
    [InlineData("honig", "Honig, wahlweise vegan", FoodTraits.Honey)]
    [InlineData("bier", "Bier, optional alkoholfrei", FoodTraits.Alcohol)]
    public void OtherFreeWords_FreeNothingEither(string name, string line, FoodTraits kept) =>
        Assert.True(Matcher.Match(name, line).Contains.HasFlag(kept));

    [Fact]
    public void OfferedExclusion_LeavesNothingOut()
    {
        Assert.True(Matcher.Match("müsli", "Müsli, bei Bedarf ohne Nüsse").MayContain.HasFlag(FoodTraits.TreeNuts));
        Assert.False(Matcher.Match("müsli", "Müsli ohne Nüsse").MayContain.HasFlag(FoodTraits.TreeNuts));
        Assert.True(Matcher.Match("müsli", "Müsli, bei Bedarf ohne Zucker mit Mandeln").Contains.HasFlag(FoodTraits.Almond));
    }

    /// <summary>
    /// "vegan oder evtl. laktosefrei" is a choice, so neither word is certain: the line rates like the plain
    /// food, whatever joins the two and wherever they stand. Names as the parser delivers them.
    /// </summary>
    [Theory]
    [InlineData("{0}", "{4} ({1} oder {3} {2})")]
    [InlineData("{0}", "{4} ({1}, oder {3} {2})")]
    [InlineData("{0}", "{4} ({1} bzw. {3} {2})")]
    [InlineData("{0}", "{4} ({1}/{3} {2})")]
    [InlineData("{0}", "{4} ({1} und/oder {3} {2})")]
    [InlineData("{0}", "{4} ({1}, alternativ {3} {2})")]
    [InlineData("{0}", "{4}, {1} oder {3} {2}")]
    [InlineData("{0} oder {3} {2}", "{4} ({1}) oder {3} {2}")]
    [InlineData("{0} oder {3} {2}", "{4}, {1} (oder {3} {2})")]
    [InlineData("{1}e oder {3} {2}e {0}", "{1}e oder {3} {2}e {4}")]
    [InlineData("{1}e bzw. {3} {2}e {0}", "{1}e bzw. {3} {2}e {4}")]
    [InlineData("{1}e {0} oder {3} {2}e", "{1}e {4} oder {3} {2}e")]
    [InlineData("{1}e {0} oder {3} {2}e", "{1}e (oder {3} {2}e) {4}")]
    public void OfferedChoiceOfFreeWords_FreesNothing(string name, string line)
    {
        (string Name, string Food, string First, string Second, FoodTraits Kept)[] foods =
        [
            ("butter", "Butter", "vegan", "laktosefrei", FoodTraits.Milk),
            ("milch", "Milch", "pflanzlich", "laktosefrei", FoodTraits.Milk),
            ("kekse", "Kekse", "glutenfrei", "vegan", FoodTraits.Gluten),
            ("kekse", "Kekse", "vegan", "glutenfrei", FoodTraits.Gluten),
            ("hackfleisch", "Hackfleisch", "vegetarisch", "glutenfrei", FoodTraits.Meat),
        ];
        string[] offers = ["evtl.", "ev.", "ggf.", "bei bedarf", "auf wunsch", "auch", "gerne", "wahlweise", "nicht"];
        foreach (var (plainName, food, first, second, kept) in foods)
        {
            var plain = Knowledge.LookupProfile(plainName, food)!;
            foreach (var offer in offers)
            {
                object[] words = [plainName, first, second, offer, food];
                var written = string.Format(CultureInfo.InvariantCulture, line, words);
                var profile = Knowledge.LookupProfile(string.Format(CultureInfo.InvariantCulture, name, words), written);
                Assert.True(profile?.Contains.HasFlag(kept), written);
                Assert.True(profile?.Lactose.Load == plain.Lactose.Load, written);
            }
        }
    }

    /// <summary>
    /// Where one word includes the other, the weaker one is certain: vegetarian or vegan mince is never meat and
    /// rates like the vegetarian one, with its "may contain" and its name. Names as the parser delivers them.
    /// </summary>
    [Theory]
    [InlineData("{1}{3} {0}", "{1}{3} {0} (wahlweise {2})")]
    [InlineData("{1}{3} {0}", "{1}{3} {0} (oder {4} {2})")]
    [InlineData("{1}{3} {0}", "{1}{3} {0}, wahlweise {2}")]
    [InlineData("{1}{3} {0}", "{1}{3} {0} (wahlweise {2}{3})")]
    [InlineData("{1}{3} {0} oder {4} {2}{3}", "{1}{3} {0} oder {4} {2}{3}")]
    [InlineData("{1}{3} oder {4} {2}{3} {0}", "{1}{3} oder {4} {2}{3} {0}")]
    [InlineData("{1}{3} oder {2}{3} {0}", "{1}{3} / {4} {2}{3} {0}")]
    [InlineData("{0}", "{0} ({1} oder {4} {2})")]
    [InlineData("{0}", "{0} ({1}/{4} {2})")]
    [InlineData("{0}", "{0} ({1}, wahlweise {2})")]
    [InlineData("{0}", "{0}, {1} oder {4} {2}")]
    public void OfferedChoiceOfWordsThatIncludeEachOther_KeepsTheWeakerOne(string name, string line)
    {
        (string Food, string Written, string Weaker, string Stronger, string Ending, FoodTraits Gone)[] foods =
        [
            ("hack", "Hack", "vegetarisch", "vegan", "es", FoodTraits.Meat),
            ("hackfleisch", "Hackfleisch", "vegetarisch", "vegan", "es", FoodTraits.Meat),
            ("würstchen", "Würstchen", "vegetarisch", "vegan", "e", FoodTraits.Meat),
            ("schnitzel", "Schnitzel", "vegetarisch", "pflanzlich", "e", FoodTraits.Meat),
            ("aufschnitt", "Aufschnitt", "vegetarisch", "vegan", "er", FoodTraits.Meat),
            ("milch", "Milch", "pflanzlich", "vegan", "e", FoodTraits.Milk),
        ];
        foreach (var (food, foodWritten, weaker, stronger, ending, gone) in foods)
        {
            foreach (var (first, second) in new[] { (weaker, stronger), (stronger, weaker) })
            {
                foreach (var offer in new[] { "evtl.", "ggf.", "bei bedarf", "auch", "wahlweise" })
                {
                    var written = string.Format(CultureInfo.InvariantCulture, line, foodWritten, first, second, ending, offer);
                    var writtenName = string.Format(CultureInfo.InvariantCulture, name, food, first, second, ending, offer);
                    var plainName = $"{weaker}{ending} {food}";
                    var profile = Knowledge.LookupProfile(writtenName, written)!;
                    var plain = Knowledge.LookupProfile(plainName, plainName)!;
                    Assert.False(profile.Contains.HasFlag(gone), written);
                    Assert.True(profile.Contains == plain.Contains && profile.MayContain == plain.MayContain, written);
                    Assert.True(profile.Lactose == plain.Lactose, written);
                    if (name != "{0}")
                    {
                        Assert.Equal(Knowledge.DisplayName(plainName), Knowledge.DisplayName(writtenName, written));
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData("hack", "Hack (evtl. vegetarisch oder ggf. vegan)", FoodTraits.Meat)]
    [InlineData("vegetarisches hack", "200 g evtl. vegetarisches oder ggf. veganes Hack", FoodTraits.Meat)]
    [InlineData("hack", "Hack (glutenfrei, vegetarisch oder evtl. vegan)", FoodTraits.Meat)]
    [InlineData("milch", "Milch (vegetarisch oder evtl. vegan)", FoodTraits.Milk)]
    public void OfferedChoiceThatPromisesTooLittle_KeepsTheLoad(string name, string line, FoodTraits kept) =>
        Assert.True(Knowledge.LookupProfile(name, line)!.Contains.HasFlag(kept));

    /// <summary>
    /// The kept word would also free the other food of the line, which nobody calls vegetarian or plant-based, so
    /// next to one both words go. Names as the parser delivers them.
    /// </summary>
    [Theory]
    [InlineData("{0} und 100 g {1}", "200 g {0} ({2} oder evtl. {3}) und 100 g {1}")]
    [InlineData("{0} und {1}", "200 g {0} ({2} oder evtl. {3}), 100 g {1}")]
    [InlineData("{0} und {1}", "200 g {0} ({2}, wahlweise {3}) und {1}")]
    [InlineData("{0} und {1}", "200 g {0} ({2}, wahlweise {3}), 100 g {1}")]
    [InlineData("{0} und {1}", "200 g {0}, {2} oder ggf. {3}, {1}")]
    [InlineData("{0} + 100 g {1}", "200 g {0} ({2}/evtl. {3}) + 100 g {1}")]
    [InlineData("{0} mit {1}", "{0} ({2} oder auch {3}) mit {1}")]
    [InlineData("{0} {1}", "{0} ({2} oder evtl. {3}) {1}")]
    [InlineData("{0}", "{0} ({2} oder evtl. {3}) ({1})")]
    [InlineData("{1} und {0}", "200 g {1} und {0} ({2} oder ggf. {3})")]
    [InlineData("{1} und {0}", "100 g {1}, 200 g {0} ({2} oder ggf. {3})")]
    [InlineData("{1} 200 g {0}", "100 g {1} 200 g {0} ({2} oder ggf. {3})")]
    [InlineData("{1}", "{1} ({2}e {0} (wahlweise {3}))")]
    [InlineData("{1}", "{1} ({2}e oder evtl. {3}e {0})")]
    public void OfferedChoiceNextToAnotherFood_FreesNeither(string name, string line)
    {
        (string Food, string Other, string Weaker, string Stronger, FoodTraits Kept)[] pairs =
        [
            ("Hack", "Speck", "vegetarisch", "vegan", FoodTraits.Meat),
            ("Würstchen", "Schinken", "vegetarisch", "vegan", FoodTraits.Meat),
            ("Milch", "Butter", "pflanzlich", "vegan", FoodTraits.Milk),
            ("Milch", "Joghurt", "pflanzlich", "vegan", FoodTraits.Milk),
            ("Mayonnaise", "Eier", "eifrei", "vegan", FoodTraits.Egg),
        ];
        foreach (var (food, other, weaker, stronger, kept) in pairs)
        {
            foreach (var (first, second) in new[] { (weaker, stronger), (stronger, weaker) })
            {
                var written = string.Format(CultureInfo.InvariantCulture, line, food, other, first, second);
                var parsed = InSmallLetters(string.Format(CultureInfo.InvariantCulture, name, food, other, first, second));
                Assert.True(Knowledge.LookupProfile(parsed, written)!.Contains.HasFlag(kept), written);
                Assert.True(Knowledge.LookupProfile(parsed, InSmallLetters(written))!.Contains.HasFlag(kept), written);
            }
        }
    }

    /// <summary>What only describes the food is no other one.</summary>
    [Theory]
    [InlineData("200 g Hack ({0} oder evtl. {1}), fein gehackt")]
    [InlineData("200 g Hack ({0} oder evtl. {1}) zum Anbraten")]
    [InlineData("200 g Hack ({0}, wahlweise {1}), nach Geschmack")]
    [InlineData("2 Pck. frisches Hack ({0}/evtl. {1}) aus dem Kühlregal")]
    [InlineData("Hack (400 g, {0} oder ggf. {1}), ca. 2 Packungen")]
    public void OfferedChoiceWithAnAmountOrAState_KeepsTheWeakerWord(string line)
    {
        foreach (var (first, second) in new[] { ("vegetarisch", "vegan"), ("vegan", "vegetarisch") })
        {
            var profile = Knowledge.LookupProfile("hack", string.Format(CultureInfo.InvariantCulture, line, first, second))!;
            Assert.False(profile.Contains.HasFlag(FoodTraits.Meat), line);
            Assert.True(profile.MayContain.HasFlag(FoodTraits.Soy), line);
        }
    }

    [Theory]
    [InlineData("vegane oder ggf. eifreie mayonnaise", "vegane oder ggf. eifreie Mayonnaise", "Eifreie mayonnaise")]
    [InlineData("eifreie mayonnaise", "eifreie Mayonnaise (wahlweise vegan)", "Eifreie mayonnaise")]
    [InlineData("pflanzliche oder evtl. eifreie mayonnaise", "pflanzliche oder evtl. eifreie Mayonnaise", "Eifreie mayonnaise")]
    public void VeganOrEggFree_IsEggFree(string name, string line, string shown)
    {
        var profile = Knowledge.LookupProfile(name, line)!;
        Assert.False(profile.Contains.HasFlag(FoodTraits.Egg));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Soy));
        Assert.Equal(shown, Knowledge.DisplayName(name, line));
    }

    [Theory]
    [InlineData("kekse", "Kekse (vegan oder evtl. eifrei)", FoodTraits.Milk)]
    [InlineData("vegane oder ggf. milchfreie sahne", "vegane oder ggf. milchfreie Sahne", FoodTraits.Milk)]
    public void WordThatPromisesLess_FreesNoMoreThanItself(string name, string line, FoodTraits kept)
    {
        var profile = Knowledge.LookupProfile(name, line)!;
        Assert.True((profile.Contains | profile.MayContain).HasFlag(kept));
    }

    /// <summary>A bare "wahlweise" behind a food offers another kind of it; the word at the food itself is what the recipe asks for.</summary>
    [Theory]
    [InlineData("glutenfreie nudeln", "glutenfreie Nudeln, wahlweise vegan", FoodTraits.Gluten)]
    [InlineData("glutenfreie nudeln", "glutenfreie Nudeln (wahlweise vegane)", FoodTraits.Gluten)]
    [InlineData("vegane butter", "vegane Butter (wahlweise laktosefrei)", FoodTraits.Milk)]
    [InlineData("glutenfreies mehl", "glutenfreies Mehl oder evtl. glutenfreies", FoodTraits.Gluten)]
    [InlineData("veganes und glutenfreies hack", "veganes und glutenfreies Hack (wahlweise vegetarisch)", FoodTraits.Meat)]
    public void WordAtTheFood_StaysNextToAnotherKind(string name, string line, FoodTraits gone) =>
        Assert.False(Knowledge.LookupProfile(name, line)!.Contains.HasFlag(gone));

    [Theory]
    [InlineData("laktosefreie milch", "laktosefreie Milch (wahlweise pflanzlich)")]
    [InlineData("laktosefreie sahne", "laktosefreie Sahne, wahlweise vegan")]
    public void LactoseFreeWithAPlantKind_StaysLactoseFree(string name, string line) =>
        Assert.Equal(Knowledge.LookupProfile(name, name)!.Lactose.Load, Knowledge.LookupProfile(name, line)!.Lactose.Load);

    [Theory]
    [InlineData("vegetarische gelatine", "vegetarische Gelatine (wahlweise vegan)")]
    [InlineData("vegane gelatine", "vegane oder evtl. vegetarische Gelatine")]
    public void VegetarianOrVeganGelatine_IsNoMeat(string name, string line) =>
        Assert.False(Matcher.Match(name, line).Contains.HasFlag(FoodTraits.Meat));

    [Fact]
    public void WeakerWord_IsWrittenAsTheLineDoes()
    {
        Assert.Equal("Veggie hack", Knowledge.DisplayName("veggie hack", "Veggie Hack (oder evtl. vegan)"));
        Assert.Equal("Vegetarisches hack", Knowledge.DisplayName("veganes hack", "200 g veganes Hack (wahlweise vegetarisch)"));
    }

    [Theory]
    [InlineData("butter", "Butter (vegan, wahlweise laktosefrei)", FoodTraits.Milk)]
    [InlineData("kekse", "Kekse (vegan, glutenfrei oder evtl. laktosefrei)", FoodTraits.Gluten)]
    [InlineData("glutenfreie oder nicht glutenfreie nudeln", "200 g glutenfreie oder nicht glutenfreie Nudeln", FoodTraits.Gluten)]
    [InlineData("glutenfreie oder ggf. vegane nudeln", "evtl. glutenfreie oder ggf. vegane Nudeln", FoodTraits.Gluten)]
    [InlineData("laktose- oder ggf. glutenfreie kekse", "200 g laktose- oder ggf. glutenfreie Kekse", FoodTraits.Gluten)]
    [InlineData("vegan butter und mehl", "Butter (vegan) oder evtl. laktosefrei, 100 g Mehl", FoodTraits.Milk | FoodTraits.Gluten)]
    [InlineData("vegan butter und mehl", "Butter, vegan (oder evtl. laktosefrei) und 100 g Mehl", FoodTraits.Milk | FoodTraits.Gluten)]
    public void OfferedChoiceNextToMore_KeepsEveryLoad(string name, string line, FoodTraits kept) =>
        Assert.True(Knowledge.LookupProfile(name, line)!.Contains.HasFlag(kept));

    /// <summary>
    /// Both words stay here, the second one because it names another food and the first of a pair because the other includes it.
    /// Which food of the line a word that stays frees is no question of the offer (TraitMatcher.OwnFood.cs).
    /// </summary>
    [Theory]
    [InlineData("mehl und glutenfreie haferflocken", "200 g Mehl, glutenfrei oder evtl. glutenfreie Haferflocken", "200 g Mehl, glutenfrei oder glutenfreie Haferflocken")]
    [InlineData("hack", "Hack, angebraten (vegetarisch oder ggf. vegan)", "Hack, angebraten (vegetarisch)")]
    public void WordThatStays_CountsAsInTheLineWithoutTheOffer(string name, string offered, string certain) =>
        Assert.Equal(Knowledge.LookupProfile(name, certain), Knowledge.LookupProfile(name, offered));

    /// <summary>An offer behind "oder" is an alternative of its own: whoever picks it gets the free-from food.</summary>
    [Theory]
    [InlineData("evtl.")]
    [InlineData("ggf.")]
    [InlineData("wahlweise")]
    [InlineData("bei bedarf")]
    [InlineData("bei bedarf auch")]
    [InlineData("bei zöliakie")]
    [InlineData("auch")]
    [InlineData("gerne")]
    public void OfferedAlternative_StaysAPickWithItsOwnLoad(string offer)
    {
        var flour = PickOf($"mehl oder {offer} glutenfreies mehl", "Glutenfreies mehl");
        Assert.False(flour.Contains.HasFlag(FoodTraits.Gluten));

        var butter = PickOf($"butter oder {offer} vegane butter", "Vegane butter");
        Assert.False(butter.Contains.HasFlag(FoodTraits.Milk));
        Assert.True(butter.MayContain.HasFlag(FoodTraits.Soy));

        var both = PickOf($"mehl oder {offer} laktose- und glutenfreies mehl", "Laktose- und glutenfreies mehl");
        Assert.False(both.Contains.HasFlag(FoodTraits.Gluten));
    }

    /// <summary>The names as the parser delivers them: it turns "/" and "bzw." into " oder " and drops notes in brackets.</summary>
    [Theory]
    [InlineData("haferflocken oder ggf. glutenfreie haferflocken", "100 g Haferflocken / ggf. glutenfreie Haferflocken", "Glutenfreie haferflocken")]
    [InlineData("haferflocken oder evtl. glutenfreie haferflocken", "100 g Haferflocken/evtl. glutenfreie Haferflocken", "Glutenfreie haferflocken")]
    [InlineData("haferflocken oder glutenfreie haferflocken", "100 g Haferflocken oder (bei Bedarf) glutenfreie Haferflocken", "Glutenfreie haferflocken")]
    [InlineData("mehl oder ggf. glutenfreies mehl", "Mehl / ggf. glutenfreies Mehl", "Glutenfreies mehl")]
    [InlineData("mehl oder ggf. glutenfreies mehl", "Mehl bzw. ggf. glutenfreies Mehl", "Glutenfreies mehl")]
    [InlineData("mehl oder 200 g ggf. glutenfreies mehl", "Mehl oder 200 g ggf. glutenfreies Mehl", "200 g glutenfreies mehl")]
    [InlineData("mehl oder - bei bedarf - glutenfreies mehl", "Mehl oder - bei Bedarf - glutenfreies Mehl", "Glutenfreies mehl")]
    [InlineData("glutenfreies mehl oder glutenfreie haferflocken", "200 g evtl. glutenfreies Mehl oder glutenfreie Haferflocken", "Glutenfreie haferflocken")]
    [InlineData("butter oder ggf. vegane butter", "100 g Butter / ggf. vegane Butter", "Vegane butter")]
    [InlineData("hackfleisch oder vegetarisches hack", "200 g Hackfleisch oder (wahlweise) vegetarisches Hack", "Vegetarisches hack")]
    public void OfferedAlternative_StaysAPickHoweverTheLineJoinsIt(string name, string line, string shown)
    {
        var pick = PickOf(name, shown, line);
        Assert.Equal(FoodTraits.None, pick.Contains & (FoodTraits.Gluten | FoodTraits.Milk | FoodTraits.Meat));
        Assert.EndsWith(" oder " + shown, Knowledge.DisplayName(name, line), StringComparison.Ordinal);
    }

    /// <summary>Only a food of its own is a pick: elsewhere on an either-or line the offer frees nothing.</summary>
    [Theory]
    [InlineData("glutenfreies mehl oder haferflocken", "200 g evtl. glutenfreies Mehl oder Haferflocken")]
    [InlineData("glutenfreies mehl oder glutenfreie haferflocken", "200 g evtl. glutenfreies Mehl oder glutenfreie Haferflocken")]
    [InlineData("glutenfreie oder vegane kekse", "200 g evtl. glutenfreie oder vegane Kekse")]
    [InlineData("normales oder evtl. glutenfreies mehl", "200 g normales oder evtl. glutenfreies Mehl")]
    [InlineData("normales oder evtl. glutenfreies mehl", "200 g normales / evtl. glutenfreies Mehl")]
    [InlineData("jackfruitdings oder evtl. glutenfreies mehl", "Jackfruitdings oder evtl. glutenfreies Mehl")]
    [InlineData("milch oder mehl und glutenfreie nudeln", "Milch oder Mehl und evtl. glutenfreie Nudeln")]
    public void OfferThatIsNoPick_KeepsTheGluten(string name, string line) =>
        Assert.True(Knowledge.LookupProfile(name, line)!.Contains.HasFlag(FoodTraits.Gluten));

    private static string InSmallLetters(string text) => CultureInfo.InvariantCulture.TextInfo.ToLower(text);

    private static IntoleranceProfile PickOf(string name, string shown, string? line = null)
    {
        line ??= name;
        Assert.NotEqual(FoodTraits.None, Knowledge.LookupProfile(name, line)!.Contains & (FoodTraits.Gluten | FoodTraits.Milk | FoodTraits.Meat));
        var pick = Assert.Single(
            Knowledge.FindAll(name, line, CookingContext.Any),
            s => s.Note == KnowledgeBase.EitherOrNote && s.ToDisplay == shown);
        return Knowledge.LookupProfile(pick.Fixes!.SubstituteKey!, pick.ToDisplay)!;
    }
}
