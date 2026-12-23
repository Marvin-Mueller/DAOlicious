using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>What a bought marinade may hold, and when the recipe makes the marinade itself.</summary>
public sealed class BoughtMarinadeTests
{
    private const FoodTraits Marinade = FoodTraits.Mustard | FoodTraits.Celery | FoodTraits.Soy | FoodTraits.Gluten
        | FoodTraits.Wheat | FoodTraits.Nightshades | FoodTraits.Sulphites;

    private static readonly TraitMatcher Matcher = TraitMatcher.LoadEmbedded();

    private static readonly KnowledgeBase Knowledge = KnowledgeBase.Create(TestSighi.Load());

    /// <summary>The lines the marinades of these tests are made of.</summary>
    private static readonly string[] Seasonings =
        ["olivenöl", "senf", "joghurt", "ingwer", "garam masala", "paprikapulver", "teriyakisauce", "sojasauce", "fischsauce"];

    [Theory]
    [InlineData("mariniertes Pouletbrust")]
    [InlineData("marinierte Pouletbrust")]
    [InlineData("mariniertes Schweinssteak")]
    [InlineData("Schweinenackensteaks, mariniert")]
    [InlineData("Rindfleisch (mariniert)")]
    [InlineData("RINDFLEISCH MARINIERT")]
    [InlineData("vormariniertes Rindfleisch")]
    [InlineData("Kräuter-marinierte Pouletbrust")]
    [InlineData("Reis mit marinierter Pouletbrust")]
    [InlineData("Pouletbrust in Kräutermarinade")]
    [InlineData("Schweinssteak in der Marinade")]
    [InlineData("Rindfleisch in Öl mariniert")]
    [InlineData("marinierter Lachs")]
    [InlineData("marinierte Crevetten")]
    [InlineData("marinierte und gewürzte Pouletbrust")]
    [InlineData("marinierte, zarte Pouletbrust")]
    [InlineData("Pouletbrust, marinierte")]
    [InlineData("Pouletbrust mit Oliven, mariniert")]
    [InlineData("fertig mariniert: Pouletbrust")]
    [InlineData("in Marinade eingelegte Pouletbrust")]
    [InlineData("marinierte zarte und saftige Pouletbrust")]
    [InlineData("4 marinierte Filets")]
    [InlineData("4 marinierte Nuggets")]
    public void MarinatedMeatAndFish_MayHoldWhatMarinadesHold(string line)
    {
        var match = Matcher.Match(line, line);

        Assert.Equal(Marinade, (match.Contains | match.MayContain) & Marinade);
        Assert.True((match.Contains | match.MayContain).HasFlag(FoodTraits.Fish));
        Assert.False(match.Contains.HasFlag(FoodTraits.Mustard));
    }

    [Theory]
    [InlineData("marinierter Tofu")]
    [InlineData("Tempeh, mariniert")]
    [InlineData("veganes Pouletschnitzel, mariniert")]
    public void MarinatedPlantProtein_MayHoldTheSameButNoFish(string line)
    {
        var match = Matcher.Match(line, line);

        Assert.Equal(Marinade, (match.Contains | match.MayContain) & Marinade);
        Assert.False((match.Contains | match.MayContain).HasFlag(FoodTraits.Fish));
    }

    [Theory]
    [InlineData("Pouletbrust")]
    [InlineData("unmarinierte Pouletbrust")]
    [InlineData("Pouletbrust, nicht mariniert")]
    [InlineData("Pouletbrust zum Marinieren")]
    [InlineData("Pouletbrust, selbst mariniert")]
    [InlineData("Pouletbrust in selbstgemachter Marinade")]
    [InlineData("Pouletbrust ohne Marinade")]
    [InlineData("Pouletbrust ohne marinierte Oliven")]
    [InlineData("Rosmarin und Pouletbrust")]
    [InlineData("marinierte Peperoni")]
    [InlineData("Pouletbrust mit marinierten Oliven")]
    [InlineData("Pouletbrust und marinierte Peperoni")]
    [InlineData("Pouletbrust, marinierte Artischocken")]
    [InlineData("Salat mit Thunfisch und marinierten Tomaten")]
    [InlineData("marinierte Oliven mit Pouletbrust")]
    [InlineData("marinierte zarte Oliven und Pouletbrust")]
    [InlineData("Gurken in Fischsauce mariniert")]
    [InlineData("Zwiebeln, in Rinderbouillon mariniert")]
    public void OtherLines_GetNoneOfIt(string line) =>
        Assert.False(Matcher.Match(line, line).MayContain.HasFlag(FoodTraits.Mustard));

    [Fact]
    public void WhatTheLineExcludes_IsNotInTheMarinade()
    {
        var withoutMustard = Matcher.Match("marinierte pouletbrust ohne senf", "marinierte Pouletbrust ohne Senf");
        var glutenFree = Matcher.Match("glutenfreie marinierte pouletbrust", "glutenfreie marinierte Pouletbrust");

        Assert.False(withoutMustard.MayContain.HasFlag(FoodTraits.Mustard));
        Assert.True(withoutMustard.MayContain.HasFlag(FoodTraits.Celery));
        Assert.False(glutenFree.MayContain.HasFlag(FoodTraits.Gluten));
        Assert.True(glutenFree.MayContain.HasFlag(FoodTraits.Mustard));
    }

    [Theory]
    [InlineData("wildfilet", "Wildfilet vom Hirsch, mariniert")]
    [InlineData("hackfleisch", "mariniertes Hackfleisch vom Rind")]
    public void NamedAnimal_StaysNoPorkInAMarinade(string name, string line) =>
        Assert.False(Matcher.Match(name, line).MayContain.HasFlag(FoodTraits.Pork));

    [Fact]
    public void FreeFromWordOfAnotherFood_LeavesTheMarinadeOpen()
    {
        const string line = "glutenfreie Nudeln und marinierte Pouletbrust";

        Assert.True(Matcher.Match(line, line).MayContain.HasFlag(FoodTraits.Gluten));
    }

    [Theory]
    [InlineData("pouletbrust mariniert", "Poulet mit Joghurt, Ingwer und der Hälfte des Garam Masala marinieren.")]
    [InlineData("pouletbrust mariniert", "Pouletbrust in Streifen schneiden und mit Joghurt und Paprikapulver marinieren.")]
    [InlineData("pouletbrust mariniert", "Pouletbrust waschen, trocken tupfen, 30 Minuten marinieren.")]
    [InlineData("pouletbrust mariniert", "Ofen vorheizen. Mariniere die Pouletbrust mit Öl und Senf.")]
    [InlineData("pouletbrust mariniert", "Pouletbrust mit den Gewürzen und Öl marinieren.")]
    [InlineData("pouletbrust mariniert", "Pouletbrust mit den restlichen Zutaten marinieren.")]
    [InlineData("pouletbrust mariniert", "Pouletbrust ca. 30 Minuten marinieren.")]
    [InlineData("pouletbrust mariniert", "Pouletbrust mind. 2 Std. marinieren.")]
    [InlineData("pouletbrust mariniert", "Pouletbrust mit 2 EL Öl (Rapsöl) für mindestens 2-3 Stunden im Kühlschrank marinieren.")]
    [InlineData("pouletbrust mariniert", "In einer Schüssel die Pouletbrust mit Öl marinieren.")]
    [InlineData("pouletbrust mariniert", "Öl und Senf verrühren und das Poulet darin über Nacht marinieren.")]
    [InlineData("pouletbrust mariniert", "Gemüse waschen, Pouletbruststreifen mit Öl marinieren.")]
    [InlineData("marinierter lachs", "Lachs in Würfel schneiden und 20 Minuten in der Teriyaki-Sauce marinieren.")]
    [InlineData("mariniertes rindfleisch", "Das Fleisch über Nacht marinieren.")]
    [InlineData("tofu mariniert", "Tofu mit Sojasauce marinieren.")]
    [InlineData("pouletbrust mariniert", "Zubereitung: Pouletbrust mit Öl marinieren.")]
    [InlineData("pouletbrust mariniert", "Mariniere die Pouletbrust 2 Stunden im Kühlschrank und heize den Ofen vor.")]
    public void StepThatMarinatesTheFood_MakesTheMarinade(string name, string step)
    {
        var note = OwnMarinade.Note(name, name, [step], Seasonings, IsMeatOrFish);

        Assert.EndsWith("(selbst mariniert)", note, StringComparison.Ordinal);
        Assert.False(Matcher.Match(name, note).MayContain.HasFlag(FoodTraits.Mustard));
    }

    [Theory]
    [InlineData("Gemüse mit Öl marinieren und mit dem Poulet braten.")]
    [InlineData("Poulet anbraten und das Gemüse marinieren.")]
    [InlineData("Poulet anbraten, Gemüse mit Öl marinieren.")]
    [InlineData("Poulet anbraten. Gemüse marinieren.")]
    [InlineData("Für das Poulet das Gemüse marinieren.")]
    [InlineData("Die marinierte Pouletbrust auspacken und die Zwiebeln marinieren.")]
    [InlineData("Das marinierte Poulet anbraten.")]
    [InlineData("Poulet nicht mehr marinieren.")]
    [InlineData("Wer kein fertiges Poulet bekommt, kann das Poulet selbst marinieren.")]
    [InlineData("Rindfleisch mit Senf marinieren.")]
    [InlineData("Tofu marinieren.")]
    [InlineData("Poulet aus der Marinade nehmen.")]
    [InlineData("Poulet anbraten und in der Zwischenzeit das Gemüse marinieren.")]
    [InlineData("Poulet anbraten, danach im Kühlschrank die Zucchini marinieren.")]
    [InlineData("Poulet salzen, 20 Minuten die Zucchini marinieren.")]
    [InlineData("Die Pouletbrust beiseite stellen, für 30 Minuten die Zucchini marinieren.")]
    [InlineData("Während die Pouletbrust brät, das Gemüse mit Öl marinieren.")]
    [InlineData("Sobald das Poulet gar ist, Zucchini marinieren.")]
    [InlineData("Das Poulet ruht, die Zucchini mit Öl marinieren.")]
    [InlineData("Poulet in die Pfanne, Zucchini mit Öl marinieren.")]
    [InlineData("Zucchini wie das Poulet marinieren.")]
    [InlineData("Zucchini nach dem Poulet marinieren.")]
    [InlineData("Gemüse mit Pouletbouillon marinieren.")]
    [InlineData("Zucchini mit Pouletgewürz marinieren.")]
    [InlineData("Pouletgewürz und Öl mischen, Zucchini damit marinieren.")]
    [InlineData("Pouletgewürz mit Öl marinieren.")]
    [InlineData("Poulet mit Öl einreiben, die Zucchini marinieren.")]
    [InlineData("Poulet mit Öl einreiben und Zucchini marinieren.")]
    [InlineData("Poulet salzen, Zucchini 30 Minuten marinieren.")]
    [InlineData("Poulet mit Öl, Zucchini 30 Minuten marinieren.")]
    [InlineData("Poulet mit Öl, Gemüse mit Essig marinieren.")]
    [InlineData("Poulet mit Öl und später die Zucchini marinieren.")]
    [InlineData("Poulet mit Öl und später Zucchini marinieren.")]
    [InlineData("Poulet im Kühlschrank lagern und Zucchini marinieren.")]
    [InlineData("Poulet in einer Schüssel und Zucchini in Öl marinieren.")]
    [InlineData("Zucchini schneiden und neben dem Poulet marinieren.")]
    [InlineData("Poulet vom Metzger marinieren lassen.")]
    [InlineData("Poulet marinieren lassen, am besten vom Metzger.")]
    [InlineData("Optional: Pouletbrust mit Öl marinieren.")]
    [InlineData("Optional:\nPouletbrust mit Öl marinieren.")]
    [InlineData("Nach Belieben: Pouletbrust mit Öl marinieren.")]
    [InlineData("Wer keine marinierte Pouletbrust bekommt: Pouletbrust mit Öl marinieren.")]
    [InlineData("Tipp: Pouletbrust mit Öl marinieren.")]
    [InlineData("Variante: Pouletbrust mit Öl marinieren.")]
    [InlineData("Das Poulet in seiner Marinade marinieren.")]
    [InlineData("Das Poulet in der Marinade marinieren.")]
    [InlineData("Pouletbrust in der Verpackung marinieren.")]
    [InlineData("Pouletbrust in der Folie marinieren.")]
    [InlineData("Pouletbrust mit der Marinade aus dem Beutel marinieren.")]
    [InlineData("Pouletbrust mit der Sojasauce aus dem Beutel marinieren.")]
    [InlineData("Pouletbrust mit Grillmarinade marinieren.")]
    [InlineData("Pouletbrust in der Barbecue-Sauce marinieren.")]
    [InlineData("Pouletbrust mit Öl und Worcestersauce marinieren.")]
    [InlineData("Pouletbrust mit Sellerie marinieren.")]
    [InlineData("Öl und Grillmarinade verrühren und die Pouletbrust darin marinieren.")]
    [InlineData("Die Grillmarinade öffnen. Die Pouletbrust damit marinieren.")]
    [InlineData("Mariniere die Pouletbrust in der Verpackung.")]
    public void AnyOtherStep_LeavesTheLineAsBought(string step) =>
        Assert.Equal("Pouletbrust, mariniert", OwnMarinade.Note("pouletbrust mariniert", "Pouletbrust, mariniert", [step], Seasonings, IsMeatOrFish));

    [Theory]
    [InlineData("lachs mariniert", "Gurke mit Lachskaviar marinieren.")]
    [InlineData("tofu mariniert", "Tofu anbraten, in einer Schüssel die Gurke marinieren.")]
    [InlineData("tofu mariniert", "Das Fleisch marinieren.")]
    [InlineData("poulet mariniert", "Pouletbouillon mit Öl marinieren.")]
    [InlineData("pouletbrust kräuter mariniert", "Kräuter in Öl marinieren.")]
    public void StepAboutAnotherFood_LeavesTheLineAsBought(string name, string step) =>
        Assert.Equal(name, OwnMarinade.Note(name, name, [step], Seasonings, IsMeatOrFish));

    [Fact]
    public void HeadingThatIsAStepOfItsOwn_BelongsToTheNextStep() =>
        Assert.Equal("Poulet, mariniert", OwnMarinade.Note("poulet mariniert", "Poulet, mariniert", ["Optional:", "Poulet mit Öl marinieren."], Seasonings, IsMeatOrFish));

    /// <summary>Steps come from foreign pages: a pattern with two ways to read a word would hang the import.</summary>
    [Theory]
    [InlineData("Poulet", "en", "x marinieren.")]
    [InlineData("Poulet mit ", "den ", "marinieren.")]
    [InlineData("Poulet mit ", "Senf, ", "marinieren.")]
    [InlineData("Poulet ", "2 - 3 ", "marinieren.")]
    [InlineData("Poulet ", "und , ", "marinieren")]
    [InlineData("Poulet mit Senf", " vom Senf", " marinieren")]
    [InlineData("Poulet ", "~ ", "marinier.")]
    [InlineData("", "in der ", "marinade")]
    [InlineData("", "a-", "marinad")]
    public void LongText_IsReadAtOnce(string start, string repeated, string end)
    {
        var step = start + string.Concat(Enumerable.Repeat(repeated, 300)) + end;
        var watch = System.Diagnostics.Stopwatch.StartNew();

        _ = OwnMarinade.Note("poulet mariniert", "Poulet, mariniert", [step], Seasonings, IsMeatOrFish);

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"took {watch.Elapsed}");
    }

    [Theory]
    [InlineData("pouletbrust mariniert", "pouletschenkel", "Poulet mit Öl und Paprika marinieren.")]
    [InlineData("pouletbrust mariniert", "pouletbrust", "Pouletbrust mit Öl marinieren.")]
    [InlineData("schweinssteak mariniert", "schweinsfilet", "Das Schwein marinieren.")]
    [InlineData("mariniertes fleisch", "rindfleisch", "Das Fleisch marinieren.")]
    [InlineData("mariniertes rindfleisch", "pouletbrust", "Das Fleisch marinieren.")]
    [InlineData("steaks mariniert", "schweinssteaks", "Die Steaks mit Öl marinieren.")]
    [InlineData("steaks mariniert", "rindssteaks", "Die Steaks mit Öl marinieren.")]
    [InlineData("schnitzel mariniert", "kalbsschnitzel", "Die Schnitzel mit Öl marinieren.")]
    [InlineData("poulet mariniert", "maispoulet", "Das Poulet mit Öl marinieren.")]
    [InlineData("poulet mariniert", "pouletschenkel", "Das Pouletfleisch mit Öl marinieren.")]
    [InlineData("poulet mariniert", "veganes poulet", "Das Poulet mit Öl marinieren.")]
    [InlineData("lachs mariniert", "wildlachs", "Den Lachs mit Öl marinieren.")]
    [InlineData("crevetten mariniert", "riesencrevetten", "Die Crevetten mit Öl marinieren.")]
    [InlineData("schwein mariniert", "schweinsfilet", "Das Schweinefleisch mit Öl marinieren.")]
    [InlineData("tofu mariniert", "räuchertofu", "Tofu mit Öl marinieren.")]
    [InlineData("pouletbrust mariniert", "filet", "Das Fleisch über Nacht marinieren.")]
    [InlineData("pouletbrust mariniert", "nuggets", "Das Fleisch über Nacht marinieren.")]
    [InlineData("pouletbrust mariniert", "medaillons", "Das Fleisch über Nacht marinieren.")]
    [InlineData("pouletbrust mariniert", "spiesse", "Das Fleisch über Nacht marinieren.")]
    [InlineData("pouletbrust mariniert", "rindfleisch in sauce", "Das Fleisch über Nacht marinieren.")]
    [InlineData("pouletbrust mariniert", "schweinebauch ohne fett", "Das Fleisch über Nacht marinieren.")]
    [InlineData("pouletbrust mariniert", "medaillons in sauce", "Das Fleisch über Nacht marinieren.")]
    [InlineData("pouletbrust mariniert", "rindfleisch", "Pouletbrust mit Öl marinieren.")]
    public void StepThatMayMeanAnotherLine_LeavesTheLineAsBought(string name, string other, string step)
    {
        Assert.Equal(name, OwnMarinade.Note(name, name, [step], [other, .. Seasonings], IsMeatOrFish));
        Assert.NotEqual(name, OwnMarinade.Note(name, name, [step], ["reis", .. Seasonings], IsMeatOrFish));
    }

    [Theory]
    [InlineData("schweinefilet mariniert", "fischsauce", "Das Fleisch mit Fischsauce über Nacht marinieren.")]
    [InlineData("poulet mariniert", "pouletbouillon", "Poulet mit Öl marinieren.")]
    [InlineData("pouletbrust mariniert", "helle sojasauce", "Pouletbrust mit Öl marinieren.")]
    [InlineData("pouletbrust mariniert", "zucchini", "Pouletbrust mit Öl marinieren.")]
    public void OtherLineTheStepCannotMean_DoesNotMatter(string name, string other, string step) =>
        Assert.NotEqual(name, OwnMarinade.Note(name, name, [step], [other, .. Seasonings], IsMeatOrFish));

    [Fact]
    public void LineWithoutMarinade_StaysAsWritten()
    {
        Assert.Equal("Pouletbrust", OwnMarinade.Note("pouletbrust", "Pouletbrust", ["Pouletbrust mit Öl marinieren."], [], IsMeatOrFish));
        Assert.Equal("Pouletbrust", OwnMarinade.WithNote("pouletbrust", "Pouletbrust"));
    }

    [Theory]
    [InlineData("marinierte Pouletbrust mit Fischsauce", FoodTraits.Fish)]
    [InlineData("marinierte Pouletbrust und marinierter Lachs", FoodTraits.Fish)]
    public void SwapForTheOtherFood_LeavesTheFishOfTheMarinadeOpen(string line, FoodTraits kept) =>
        Assert.DoesNotContain(Knowledge.FindAll(line, line, CookingContext.Any), s => !s.LabelCheck && s.Fixes!.Traits.HasFlag(kept));

    private static bool? IsMeatOrFish(string food) =>
        Knowledge.LookupProfile(food, food) is { } profile
            ? ((profile.Contains | profile.MayContain) & TraitMatcher.SoldMarinated) != FoodTraits.None
            : null;

    [Theory]
    [InlineData("paniertes mariniertes schweinsschnitzel", "paniertes schweinsschnitzel")]
    [InlineData("marinierte pouletbrust mit brot", "pouletbrust mit brot")]
    public void GlutenFreeSwapNextToTheMarinade_LeavesItsGlutenOpen(string line, string plain)
    {
        Assert.DoesNotContain(Knowledge.FindAll(line, line, CookingContext.Any),
            s => !s.LabelCheck && s.Fixes!.Traits.HasFlag(FoodTraits.Gluten));
        Assert.Contains(Knowledge.FindAll(plain, plain, CookingContext.Any),
            s => !s.LabelCheck && s.Fixes!.Traits.HasFlag(FoodTraits.Gluten));
    }
}
