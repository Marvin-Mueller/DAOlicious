using DAOlicious.Data;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Which amounts the cooking mode puts into a step's sentence, and which it leaves to the list.</summary>
public sealed class StepAmountsTests
{
    private static RecipeIngredientDto Line(string raw, string item, double? amount = 1, string? unit = "g") =>
        new(raw, item, amount, unit, "Supporting", item);

    private static readonly RecipeIngredientDto Potatoes = Line("200 g Kartoffeln", "Kartoffeln", 200);
    private static readonly RecipeIngredientDto Butter = Line("20 g Butter", "Butter", 20);

    private static StepAmount? Only(string step, params RecipeIngredientDto[] lines) =>
        StepAmounts.ForAll([step], lines)[0].SingleOrDefault();

    [Theory]
    [InlineData("Kartoffeln schälen.", true)]
    [InlineData("Wasser aufkochen. Kartoffeln zugeben.", true)]
    [InlineData("Die Kartoffeln schälen.", false)]
    [InlineData("Mit den gewaschenen Kartoffeln belegen.", false)]
    public void Amount_GoesInFront_OnlyWhereTheGrammarAllowsIt(string step, bool before) =>
        Assert.Equal(new StepAmount(0, "Kartoffeln", before), Only(step, Potatoes));

    [Theory]
    [InlineData("Die Form mit der Hälfte der Butter einfetten.")]
    [InlineData("Etwas Butter erhitzen.")]
    [InlineData("Restliche Butter zugeben.")]
    [InlineData("10 g Butter schmelzen.")]
    [InlineData("Einen Löffel Butter schmelzen.")]
    [InlineData("Butter schmelzen, dann mehr Butter zugeben.")]
    [InlineData("Butterflocken darauf verteilen.")]
    [InlineData("Melt some butter.")]
    [InlineData("Derretir la mitad de la butter.")]
    public void Amount_IsLeftToTheList_WhenItMayBeOnlyAShare(string step) => Assert.Null(Only(step, Butter));

    [Theory]
    // Most of it.
    [InlineData("Den Gro\u00dfteil der Butter untermischen.")]
    [InlineData("Die Butter gr\u00f6sstenteils untermischen.")]
    [InlineData("Die meiste Butter untermischen.")]
    [InlineData("Dreiviertel der Butter untermischen.")]
    [InlineData("Fast die ganze Butter untermischen.")]
    [InlineData("Stir in most of the butter.")]
    [InlineData("Incorporar la mayor\u00eda de la butter.")]
    // All but some.
    [InlineData("Butter bis auf 2 EL in eine Sch\u00fcssel geben.")]
    [InlineData("Add all but 2 tbsp of the butter.")]
    [InlineData("A\u00f1adir la butter, menos 2 cucharadas.")]
    // Only if needed or wanted.
    [InlineData("Bei Bedarf Butter zugeben.")]
    [InlineData("Falls n\u00f6tig Butter zugeben.")]
    [InlineData("Butter zugeben, falls n\u00f6tig.")]
    [InlineData("Eventuell Butter zugeben.")]
    [InlineData("Evtl. Butter zugeben.")]
    [InlineData("Nach Belieben Butter zugeben.")]
    [InlineData("So viel Butter zugeben, bis der Teig glatt ist.")]
    [InlineData("Wenn der Teig klebt, Butter zugeben.")]
    [InlineData("If needed, add butter.")]
    [InlineData("Add butter to taste.")]
    [InlineData("Si es necesario, a\u00f1adir butter.")]
    // Greasing.
    [InlineData("Mit Butter einpinseln.")]
    // A number of the step's own behind the word.
    [InlineData("Butter (10 g) in einer Pfanne schmelzen.")]
    [InlineData("Butter (ca. 10 g) schmelzen.")]
    [InlineData("Butter (weich, 10 g) schmelzen.")]
    [InlineData("Butter, ca. 10 g, schmelzen.")]
    [InlineData("Butter 10 g schmelzen.")]
    [InlineData("Melt butter (2 tbsp).")]
    public void Amount_IsLeftToTheList_WhenTheStepSaysHowMuch(string step) => Assert.Null(Only(step, Butter));

    [Theory]
    // Only if needed, without "wenn" or "falls".
    [InlineData("Ist der Teig zu fest, Butter zugeben.")]
    [InlineData("Wird die Sauce zu dick, Butter zugeben.")]
    [InlineData("Sollte der Teig kleben, Butter zugeben.")]
    [InlineData("Butter zugeben, sollte die Sauce zu dick sein.")]
    [InlineData("Klebt der Teig, Butter zugeben.")]
    [InlineData("Vielleicht noch Butter zugeben.")]
    [InlineData("Nach Wunsch Butter zugeben.")]
    [InlineData("Butter nach Gef\u00fchl zugeben.")]
    [InlineData("Nach Lust und Laune Butter zugeben.")]
    [InlineData("Ansonsten Butter zugeben.")]
    [InlineData("Man kann Butter zugeben.")]
    [InlineData("Should the dough be dry, add butter.")]
    [InlineData("Add butter as you like.")]
    [InlineData("Perhaps add butter.")]
    // Nearly all, mostly, some.
    [InlineData("Beinahe die ganze Butter untermischen.")]
    [InlineData("Nahezu die gesamte Butter untermischen.")]
    [InlineData("\u00dcberwiegend Butter nehmen.")]
    [InlineData("Mehrheitlich Butter und Milch nehmen.")]
    [InlineData("Einzelne Butter zerdr\u00fccken.")]
    [InlineData("Mehrere Butter zerdr\u00fccken.")]
    [InlineData("Vorzugsweise Butter nehmen.")]
    [InlineData("Tendenziell die weiche Butter nehmen.")]
    [InlineData("Stir in the majority of the butter.")]
    [InlineData("Stir in nearly all the butter.")]
    [InlineData("Stir in butter, saving a handful for the top.")]
    [InlineData("Occasionally butter.")]
    // As much as it takes, or for a purpose of its own.
    [InlineData("Butter zugeben, bis der Teig glatt ist.")]
    [InlineData("Butter l\u00f6ffelweise unterr\u00fchren.")]
    [InlineData("Zieht der Teig F\u00e4den, Butter zugeben.")]
    [InlineData("Butter zum Bestreichen bereitstellen.")]
    [InlineData("Add butter gradually until smooth.")]
    // Brushing and coating.
    [InlineData("Den Teig mit Butter bestreichen.")]
    [InlineData("Teigr\u00e4nder mit Butter bestreichen.")]
    [InlineData("Teig in Butter wenden.")]
    [InlineData("Fisch in Butter, dann in Ei w\u00e4lzen.")]
    [InlineData("Mit Butter betr\u00e4ufeln.")]
    [InlineData("Coat the fish in butter.")]
    [InlineData("Rebozar en butter.")]
    // The step's own number, written out or behind a colon or a dash.
    [InlineData("Butter (ein EL) schmelzen.")]
    [InlineData("Butter (einen Essl\u00f6ffel) schmelzen.")]
    [InlineData("Butter: 10 g schmelzen.")]
    [InlineData("Butter - 10 g - schmelzen.")]
    [InlineData("Butter und Mehl (10 g) mischen.")]
    [InlineData("Butter und Mehl (je 10 g) mischen.")]
    [InlineData("Melt butter (one tablespoon).")]
    public void Amount_IsLeftToTheList_WhenTheSentenceMayMeanAShare(string step) => Assert.Null(Only(step, Butter));

    [Theory]
    [InlineData("In der Sch\u00fcssel Butter und Milch verr\u00fchren.")]
    [InlineData("Anschliessend die weiche Butter unterr\u00fchren.")]
    [InlineData("Mehl (gesiebt) und Butter verkneten.")]
    [InlineData("Butter nach und nach zugeben.")]
    [InlineData("Butter nach dem Kochen zugeben.")]
    [InlineData("Geben Sie die Butter dazu.")]
    [InlineData("Butter in einer Pfanne (24 cm) schmelzen.")]
    [InlineData("Melt the softened butter.")]
    [InlineData("Derretir la butter.")]
    public void PlainSentences_KeepTheAmount(string step) =>
        Assert.Contains(StepAmounts.ForAll([step], [Butter, Line("500 g Mehl", "Mehl", 500)])[0], a => a.Line == 0);

    [Theory]
    [InlineData("Rest dar\u00fcber streuen.", false)]
    [InlineData("Rest unterr\u00fchren.", false)]
    [InlineData("Restliche dar\u00fcber geben.", false)]
    [InlineData("Den \u00fcbrigen Teil darauf verteilen.", false)]
    [InlineData("Die andere H\u00e4lfte darauf verteilen.", false)]
    [InlineData("Die zweite H\u00e4lfte unterheben.", false)]
    [InlineData("Rest mit Zucker mischen.", false)]
    [InlineData("Mit dem restlichen K\u00e4se bestreuen.", false)]
    [InlineData("\u00dcbrigen K\u00e4se dar\u00fcber streuen.", false)]
    [InlineData("K\u00e4se dar\u00fcber streuen.", false)]
    [InlineData("Mit dem K\u00e4serest bestreuen.", false)]
    [InlineData("Mit dem beiseitegestellten K\u00e4se bestreuen.", false)]
    [InlineData("Sprinkle over the last third.", false)]
    [InlineData("Top with remaining.", false)]
    [InlineData("Top with what is left.", false)]
    [InlineData("Add the other half.", false)]
    [InlineData("Cubrir con lo que queda.", false)]
    [InlineData("Restlichen Zucker zugeben.", true)]
    [InlineData("Restliche Zutaten zugeben.", true)]
    [InlineData("Die zweite H\u00e4lfte des Teigs ausrollen.", true)]
    [InlineData("Die restlichen 10 Minuten offen backen.", true)]
    [InlineData("Die andere Seite anbraten.", true)]
    [InlineData("Rest for an hour.", true)]
    [InlineData("Add the remaining sauce.", true)]
    public void ARestLater_IsOneOfThisFood_UnlessItSurelyIsNot(string later, bool shown) =>
        Assert.Equal(shown, StepAmounts.ForAll(["Gouda untermischen.", later], [Line("100 g Gouda", "Gouda", 100), Line("80 g Zucker", "Zucker", 80)])[0].Count == 1);

    [Theory]
    [InlineData("4 EL Oliven\u00f6l", "Oliven\u00f6l", "Oliven\u00f6l erhitzen.", "Restliches \u00d6l zugeben.")]
    [InlineData("4 EL Sojasauce", "Sojasauce", "Sojasauce erhitzen.", "Restliche Sauce zugeben.")]
    public void AShorterNameOfTheFood_IsTheFood(string raw, string name, string first, string later) =>
        Assert.Empty(StepAmounts.ForAll([first, later], [Line(raw, name, 4, "EL")])[0]);

    private static readonly RecipeIngredientDto[] Pantry =
    [
        Line("4 EL Oliven\u00f6l", "Oliven\u00f6l", 4, "EL"), Line("500 ml Gem\u00fcsebouillon", "Gem\u00fcsebouillon", 500, "ml"),
        Line("30 g Butter", "Butter", 30) with { Department = "dairy" },
        Line("600 g Kartoffeln", "Kartoffeln", 600), Line("100 g Gouda", "Gouda") with { Department = "dairy" },
        Line("200 ml Milch", "Milch", 200, "ml") with { Department = "dairy" }, Line("1 Lauch", "Lauch", 1, null), Line("2 EL Petersilie", "Petersilie", 2, "EL"),
    ];

    private static bool Shows(string word, params string[] screens) => StepAmounts.ForAll(screens, Pantry)[0].Any(a => a.Word == word);

    [Theory]
    [InlineData("Oliven\u00f6l", "Oliven\u00f6l in einer Pfanne erhitzen und die Zwiebeln darin and\u00fcnsten.", "Nochmals \u00d6l in die Pfanne geben und die Kartoffeln braten.")]
    [InlineData("Oliven\u00f6l", "Oliven\u00f6l in einer Pfanne erhitzen und die Zwiebeln darin and\u00fcnsten.", "Kartoffeln mit \u00d6l betr\u00e4ufeln und backen.")]
    [InlineData("Oliven\u00f6l", "Oliven\u00f6l erhitzen. Kartoffeln mit \u00d6l betr\u00e4ufeln.")]
    [InlineData("Gem\u00fcsebouillon", "Gem\u00fcsebouillon zugeben und k\u00f6cheln lassen.", "Mit Bouillon auff\u00fcllen und fertig garen.")]
    [InlineData("Petersilie", "Petersilie unterr\u00fchren.", "Mit Kr\u00e4utern garnieren.")]
    // Layers.
    [InlineData("Kartoffeln", "Kartoffeln in eine Form schichten und Rahm dar\u00fcber giessen.", "Schichten wiederholen, bis alles aufgebraucht ist.")]
    [InlineData("Kartoffeln", "Kartoffeln in eine Form schichten, Gouda darauf verteilen und die Schichten wiederholen.")]
    [InlineData("Gouda", "Kartoffeln in eine Form schichten, Gouda darauf verteilen und die Schichten wiederholen.")]
    [InlineData("Kartoffeln", "Kartoffeln in eine Form geben.", "Rahm dar\u00fcber giessen.", "Schichten wiederholen.")]
    [InlineData("Kartoffeln", "Kartoffeln in eine Form schichten.", "Gouda darauf verteilen.", "Rahm dar\u00fcber giessen.", "So weiterfahren.")]
    [InlineData("Kartoffeln", "Kartoffeln in eine Form geben.", "Repeat the layers.")]
    [InlineData("Kartoffeln", "Kartoffeln in eine Form geben.", "Repetir las capas.")]
    [InlineData("Kartoffeln", "Kartoffeln in eine Form legen.", "Rahm darauf giessen.", "Vorgang wiederholen.")]
    // The rest of the liquid.
    [InlineData("Milch", "Milch erhitzen.", "Pour in more liquid.")]
    [InlineData("Milch", "Milch mit dem Mehl verr\u00fchren.", "Restliche Fl\u00fcssigkeit einr\u00fchren.")]
    [InlineData("Milch", "Milch mit dem Mehl verr\u00fchren.", "Whisk in the remaining liquid.")]
    [InlineData("Milch", "Milch mit dem Mehl verr\u00fchren.", "A\u00f1adir el l\u00edquido restante.", "A\u00f1adir el resto del l\u00edquido.")]
    // Further layers in other words.
    [InlineData("Kartoffeln", "Kartoffeln in die Form legen, darauf Rahm geben.", "Noch zwei Schichten ebenso einf\u00fcllen.")]
    [InlineData("Kartoffeln", "Kartoffeln in die Form legen, Gouda darauf geben.", "Den Vorgang dreimal durchf\u00fchren.")]
    [InlineData("Kartoffeln", "Kartoffeln in die Form legen, Gouda darauf geben.", "Eine zweite Lage darauf geben.")]
    [InlineData("Kartoffeln", "Put the Kartoffeln in a dish and top with cheddar.", "Keep layering until the dish is full.")]
    [InlineData("Kartoffeln", "Put the Kartoffeln in a dish and top with cheddar.", "Continue until everything is used.")]
    [InlineData("Kartoffeln", "Put the Kartoffeln in a dish and top with cheddar.", "Do the same with the second layer.")]
    [InlineData("Kartoffeln", "Kartoffeln in eine Form geben.", "A\u00f1adir otra capa.")]
    // Fat and liquid by their general name.
    [InlineData("Butter", "Butter in einer Pfanne erhitzen und einen Pfannkuchen backen.", "Wieder Fett in die Pfanne geben und den n\u00e4chsten backen.")]
    [InlineData("Oliven\u00f6l", "Oliven\u00f6l erhitzen und die Zwiebeln andünsten.", "Nochmals Fett zugeben und den Speck braten.")]
    [InlineData("Butter", "Melt the Butter in a pan.", "Add more fat for the next one.")]
    [InlineData("Gem\u00fcsebouillon", "Gem\u00fcsebouillon angiessen und schmoren.", "Immer wieder Fl\u00fcssigkeit nachgiessen.")]
    [InlineData("Gem\u00fcsebouillon", "Gem\u00fcsebouillon angiessen und schmoren.", "Immer wieder Br\u00fche nachgiessen.")]
    // One piece after another in the same fat.
    [InlineData("Butter", "Butter in einer Pfanne erhitzen.", "Pfannkuchen nacheinander backen.")]
    [InlineData("Butter", "Butter in einer Pfanne erhitzen und die Pfannkuchen nacheinander backen.")]
    [InlineData("Butter", "Melt the Butter in a pan.", "Fry the pancakes in batches.")]
    public void FoodUsedAgain_UnderAnotherWord_StaysInTheList(string word, params string[] screens) => Assert.False(Shows(word, screens));

    [Theory]
    [InlineData("Oliven\u00f6l", "Oliven\u00f6l erhitzen. Zwiebeln im heissen \u00d6l and\u00fcnsten.")]
    [InlineData("Milch", "Milch erhitzen.", "K\u00e4se dar\u00fcber streuen.")]
    [InlineData("Lauch", "Lauch and\u00fcnsten.", "Der Rahm kann auch warm sein.")]
    [InlineData("Milch", "Milch und Mehl verr\u00fchren.", "Teig ausrollen.", "Falten und zweimal wiederholen.")]
    [InlineData("Milch", "Milch und Mehl verr\u00fchren.", "Die Pfanne erhitzen.", "Teig hineingeben und backen.", "Mit dem restlichen Teig wiederholen.")]
    [InlineData("Kartoffeln", "Kartoffeln sch\u00e4len und schneiden.", "In eine Form schichten.", "Schichten wiederholen.")]
    [InlineData("Butter", "Butter und Mehl verr\u00fchren.", "Kekse portionsweise backen.")]
    [InlineData("Butter", "Butter in einer Pfanne erhitzen.", "Pfannkuchen backen.")]
    [InlineData("Milch", "Milch und Mehl verr\u00fchren.", "Kartoffeln in eine Form legen.", "Noch zwei Schichten einf\u00fcllen.")]
    [InlineData("Kartoffeln", "Kartoffeln kochen.", "Fl\u00fcssigkeit nachgiessen.")]
    public void OtherFoodsAndOtherWork_LeaveTheAmount(string word, params string[] screens) => Assert.True(Shows(word, screens));

    [Theory]
    [InlineData("Add the butter until the dough is smooth.", false)]
    [InlineData("A\u00f1adir la butter hasta que la masa est\u00e9 suave.", false)]
    [InlineData("Add the butter only when the dough is dry.", false)]
    [InlineData("Add the butter once the sauce is thick.", false)]
    [InlineData("A\u00f1adir la butter cuando la masa est\u00e9 seca.", false)]
    [InlineData("Add the butter one spoon at a time.", false)]
    [InlineData("Add the butter in batches.", false)]
    [InlineData("Add the butter spoonful by spoonful.", false)]
    [InlineData("A\u00f1adir la butter cucharada a cucharada.", false)]
    [InlineData("Butter kellenweise zugeben.", false)]
    [InlineData("Add the butter and stir until smooth.", true)]
    [InlineData("Add the butter, then whisk until smooth.", true)]
    [InlineData("A\u00f1adir la butter y mezclar hasta que quede suave.", true)]
    [InlineData("Melt the butter until golden.", true)]
    public void AsMuchAsItTakes_IsReadInEnglishAndSpanishToo(string step, bool shown) => Assert.Equal(shown, Only(step, Butter) is not null);

    [Theory]
    [InlineData("Heat the olive oil in a pan.", true)]
    [InlineData("Occasionally olive oil.", false)]
    public void ANameOfTwoWords_LeadsToItself(string step, bool shown) =>
        Assert.Equal(shown, Only(step, Line("2 tbsp olive oil", "olive oil", 2, "tbsp")) is not null);

    [Theory]
    [InlineData("2 EL Raps\u00f6l", "Raps\u00f6l", "Restliches \u00d6l zugeben.", true)]
    [InlineData("5 Knoblauchzehen", "Knoblauchzehen", "Restlichen Knoblauch hacken.", true)]
    [InlineData("2 Eier", "Eier", "Mit dem restlichen verquirlten Ei bestreichen.", true)]
    [InlineData("50 g Frischk\u00e4se", "Frischk\u00e4se", "Restlichen K\u00e4se zugeben.", false)]
    public void TheRestOfAnotherLine_LeavesTheAmount(string other, string name, string later, bool shown) =>
        Assert.Equal(shown, StepAmounts.ForAll(["Gouda untermischen.", later], [Line("100 g Gouda", "Gouda", 100), Line(other, name, 2)])[0].Count == 1);

    [Theory]
    [InlineData("dairy", true)]
    [InlineData("produce", false)]
    [InlineData(null, false)]
    public void TheRestOfTheVegetables_IsNoRestOfAnotherDepartment(string? department, bool shown) =>
        Assert.Equal(shown, StepAmounts.ForAll(["Butter schmelzen.", "Restliches Gem\u00fcse zugeben."], [Butter with { Department = department }])[0].Count == 1);

    [Theory]
    [InlineData("Kartoffeln in 2 cm grosse W\u00fcrfel schneiden.")]
    [InlineData("Kartoffeln (20 cm lang) auslegen.")]
    [InlineData("Kartoffeln, 20 Minuten vorher gewaschen, zugeben.")]
    [InlineData("Kartoffeln zugeben. Bei Bedarf salzen.")]
    [InlineData("Wenn das Wasser kocht, salzen. Kartoffeln zugeben.")]
    public void TimesSizesAndOtherSentences_DoNotHideTheAmount(string step) => Assert.NotNull(Only(step, Potatoes));

    [Theory]
    [InlineData("Mit dem Rest bestreuen.", false)]
    [InlineData("Sprinkle with the rest.", false)]
    [InlineData("Cubrir con el resto.", false)]
    [InlineData("Mit dem Rest der Sauce servieren.", true)]
    [InlineData("Let the dough rest.", true)]
    public void AnUnnamedRestLater_LeavesTheAmountToTheList(string later, bool shown) =>
        Assert.Equal(shown, StepAmounts.ForAll(["Butter unterr\u00fchren.", later], [Butter])[0].Count == 1);

    [Theory]
    [InlineData("2 Zwiebeln", "Zwiebeln", "2", true)]
    [InlineData("2 Zwiebeln", "Zwiebel", "2", false)]
    [InlineData("2 Zwiebeln", "Zwiebeln", "1", false)]
    [InlineData("2 Zwiebeln", "Zwiebel", "1", true)]
    [InlineData("1 Zwiebel", "Zwiebel", "\u00bd", true)]
    [InlineData("1 Zwiebel", "Zwiebel", "2", false)]
    [InlineData("1 Zwiebel", "Zwiebeln", "2", true)]
    [InlineData("Zwiebeln", "Zwiebeln", "2", false)]
    [InlineData("2 Zwiebeln", "Zwiebel", "200 g", true)]
    public void ABareCount_StandsInFront_OnlyOfItsOwnForm(string raw, string word, string shown, bool fits) =>
        Assert.Equal(fits, StepAmounts.CountFits(Line(raw, "Zwiebel", 2, null), word, shown));

    [Fact]
    public void AnAmount_NeverBreaksInside()
    {
        Assert.Equal(("\u00be\u00a0EL", ' '), Shown("\u00be EL"));
        Assert.Equal(("1", '\u00a0'), Shown("1"));

        static (string, char) Shown(string text)
        {
            var amount = new StepAmount(0, "Zucker", true) { Text = text };
            return (amount.Unbroken, amount.Gap);
        }
    }

    [Theory]
    [InlineData("Kein Salz zugeben, Butter statt Öl nehmen.", "Butter")]
    [InlineData("Salz noch nicht zugeben, Öl erhitzen.", "Öl")]
    [InlineData("Ohne Butter braten.", null)]
    [InlineData("Melt without butter.", null)]
    [InlineData("Fry in oil instead of butter.", null)]
    [InlineData("Freír sin butter.", null)]
    [InlineData("Usar aceite en vez de butter.", null)]
    public void NegatedFood_GetsNoAmount(string step, string? only)
    {
        var amounts = StepAmounts.ForAll([step], [Line("1 TL Salz", "Salz", 1, "TL"), Line("2 EL Öl", "Öl", 2, "EL"), Butter])[0];
        Assert.Equal(only is null ? [] : [only], amounts.Select(a => a.Word));
    }

    [Theory]
    [InlineData("100 g Butter weich", "Butter", "Nudeln weich kochen.")]
    [InlineData("200 ml Milch warm", "Milch", "Nudeln warm machen.")]
    [InlineData("1 Zwiebel gehackt", "Zwiebel", "Alles fein gehackt untermischen.")]
    [InlineData("1 Zwiebel geschält und gewürfelt", "Zwiebel", "Nudeln gewürfelt zugeben.")]
    [InlineData("1 Zwiebel rot", "Zwiebel", "Nudeln rot färben.")]
    [InlineData("200 g red onion", "Zwiebel", "Fry the red pepper.")]
    [InlineData("200 g Weiche butter", "Butter", "Weiche Nudeln zugeben.")]
    public void OwnWordOfALine_IsAFood_NotWhatDescribesIt(string raw, string canonical, string step)
    {
        RecipeIngredientDto line = new(raw, canonical, 100, "g", "Supporting");
        Assert.Empty(StepIngredients.For(step, [line]));
        Assert.Empty(StepAmounts.ForAll([step], [line])[0]);
    }

    [Theory]
    [InlineData("200 g Basmatireis", "Reis", "Basmatireis kochen.", "Basmatireis")]
    [InlineData("2 Zucchini klein", "Gemüse", "Zucchini schneiden.", "Zucchini")]
    [InlineData("100 g Butter weich", "Butter", "Butter weich kneten.", "Butter")]
    [InlineData("500 g Kartoffeln festkochend", "Kartoffel", "Kartoffeln schälen.", "Kartoffeln")]
    [InlineData("3 Eier Grösse M", "Ei", "Eier verquirlen.", "Eier")]
    public void OwnWordOfALine_FindsItsStep(string raw, string canonical, string step, string word) =>
        Assert.Equal(word, Only(step, new RecipeIngredientDto(raw, canonical, 100, "g", "Supporting"))?.Word);

    [Fact]
    public void FoodNamedInTwoSteps_MayBeShared_UnlessItWasOnlyCutFirst()
    {
        var shared = StepAmounts.ForAll(["Butter schmelzen.", "Butter unterrühren."], [Butter]);
        Assert.All(shared, Assert.Empty);

        var mixed = StepAmounts.ForAll(["Butter verrühren.", "Butter auf den Teig geben."], [Butter]);
        Assert.All(mixed, Assert.Empty);

        var cut = StepAmounts.ForAll(["Kartoffeln schälen und schneiden.", "Kartoffelscheiben kochen."], [Potatoes]);
        _ = Assert.Single(cut[0]);
        Assert.Empty(cut[1]);

        var half = StepAmounts.ForAll(["Kartoffeln schälen.", "Die Hälfte der Kartoffeln kochen."], [Potatoes]);
        Assert.All(half, Assert.Empty);
    }

    [Fact]
    public void FoodOnTwoLines_AndLinesThatSayMore_StayInTheList()
    {
        Assert.Null(Only("Butter schmelzen.", Butter, Line("1 EL Butter für die Form", "Butter für die Form", 1, "EL")));
        Assert.Null(Only("Butter schmelzen.", Line("50 g Butter oder Margarine", "Butter", 50)));
        Assert.Null(Only("Butter schmelzen.", Line("50 g Butter, davon 10 g für die Form", "Butter", 50)));
        Assert.Null(Only("Salz zugeben.", Line("Salz", "Salz", null, null)));
    }

    [Fact]
    public void SplitAt_FindsTheWholeWordOnly()
    {
        var amount = new StepAmount(0, "Ei", true);
        Assert.Null(amount.SplitAt("Eis und Reis"));
        Assert.Equal(("Eis mit ", "."), amount.SplitAt("Eis mit Ei."));
    }

    private static readonly RecipeIngredientDto[] Dough = [Line("500 g Mehl", "Mehl", 500), Line("100 g Butter", "Butter", 100), Line("80 g Zucker", "Zucker", 80)];

    [Theory]
    [InlineData("Alle Zutaten zu einem glatten Teig verkneten.")]
    [InlineData("Die Teigzutaten verkneten.")]
    [InlineData("Die trockenen Zutaten mischen.")]
    [InlineData("Alles verkneten.")]
    [InlineData("Einen M\u00fcrbeteig zubereiten.")]
    [InlineData("Knead all the ingredients into a dough.")]
    [InlineData("Mix the dry ingredients.")]
    [InlineData("Amasar todos los ingredientes.")]
    public void FoodAnotherStepMayTakeUnnamed_GetsNoAmount(string unnamed) =>
        Assert.All(
            StepAmounts.ForAll([unnamed, "Die Arbeitsfl\u00e4che mit Mehl best\u00e4uben und den Teig ausrollen.", "Butter schmelzen.", "Mit Zucker bestreuen."], Dough),
            Assert.Empty);

    [Theory]
    [InlineData("Restliche Zutaten zugeben.", true)]
    [InlineData("Unter die trockenen Zutaten r\u00fchren.", true)]
    [InlineData("Alles verr\u00fchren.", true)]
    [InlineData("Alle Zutaten verkneten.", false)]
    public void WhatWasNamedBefore_IsNotTakenAgain_ByTheRest(string later, bool shown) =>
        Assert.Equal(shown ? ["Butter", "Mehl"] : [], StepAmounts.ForAll(["Butter und Mehl verreiben.", later], Dough)[0].Select(a => a.Word).Order(StringComparer.Ordinal));

    [Theory]
    [InlineData("Die Arbeitsfl\u00e4che mit Mehl best\u00e4uben und den Teig ausrollen.")]
    [InlineData("Den Teig auf Mehl ausrollen.")]
    [InlineData("Die Form mit Butter einfetten und den Teig hineinlegen.")]
    [InlineData("Die Form mit Butter und Mehl ausstreuen.")]
    [InlineData("Die Form mit Butter ausstreichen.")]
    [InlineData("Mit Zucker bestreuen.")]
    [InlineData("Bestreuen Sie den Teig mit Zucker.")]
    [InlineData("Dust the worktop with Mehl.")]
    [InlineData("Grease the tin with Butter.")]
    [InlineData("Sprinkle with Zucker.")]
    [InlineData("Engrasar el molde con Butter.")]
    [InlineData("Espolvorear con Zucker.")]
    public void DustingGreasingAndSprinkling_TakeOnlyAShare(string step) => Assert.Empty(StepAmounts.ForAll([step], Dough)[0]);

    [Fact]
    public void ASpoonfulForTheTin_KeepsItsAmount() =>
        Assert.NotNull(Only("Die Form mit Butter einfetten.", Line("1 EL Butter", "Butter", 1, "EL")));

    [Theory]
    [InlineData("Poulet salzen und im \u00d6l rundum anbraten.", "Salz")]
    [InlineData("Salzen und pfeffern.", "Salz")]
    [InlineData("Alles gut pfeffern.", "Pfeffer")]
    [InlineData("Die Form buttern.", "Butter")]
    [InlineData("Die Form \u00f6len.", "\u00d6l")]
    [InlineData("Die Beeren zuckern.", "Zucker")]
    [InlineData("Die Form mehlen.", "Mehl")]
    public void AVerbMadeOfAFood_IsNotTheFood(string step, string food) => Assert.Null(Only(step, Line($"1 TL {food}", food, 1, "TL")));

    [Theory]
    [InlineData("Gem\u00fcse waschen und in W\u00fcrfel schneiden.", "2 Zucchini", "Gem\u00fcse", "3 Karotten", "Karotte")]
    [InlineData("K\u00e4se zugeben.", "100 g Gouda", "K\u00e4se", "50 g Parmesan", "Parmesan")]
    public void AWiderName_GetsNoSingleLinesAmount(string step, string raw, string rated, string otherRaw, string otherRated) =>
        Assert.Empty(StepAmounts.ForAll([step], [new(raw, rated, 2, null, "Supporting"), new(otherRaw, otherRated, 3, null, "Supporting")])[0]);
}
