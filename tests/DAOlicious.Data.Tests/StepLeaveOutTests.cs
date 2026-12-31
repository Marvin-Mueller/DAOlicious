using DAOlicious.Data;

namespace DAOlicious.Data.Tests;

public class StepLeaveOutTests
{
    private static readonly string[] LeftOut = ["Hühnerbrühepulver", "Ingwer", "Knoblauchzehe", "Sojasauce", "Mirin"];

    private static readonly string[] Kept =
        ["Hühnerbrühepulver", "Wasser", "Ingwer", "Knoblauchzehe", "Sojasauce", "Mirin", "Ei", "Nudeln", "Hähnchenbrustfilet", "Fett", "Pak Choi", "Pilz"];

    [Theory]
    [InlineData( // a sentence about left-out things only goes as a whole
        "Das Hühnerbrühepulver mit dem heißen Wasser verrühren. Den Ingwer und die Knoblauchzehe klein schneiden in Sojasauce und Mirin erhitzen. Das Ei kochen.",
        "Das Hühnerbrühepulver mit dem heißen Wasser verrühren. Das Ei kochen.")]
    [InlineData( // a whole enumeration after a preposition goes with it
        "Danach die Brühe mit Nudeln durch ein Sieb über Sojasauce, Mirin, Ingwer und Knoblauchzehe abgießen, sodass sich beides vermischt.",
        "Danach die Brühe mit Nudeln durch ein Sieb abgießen, sodass sich beides vermischt.")]
    [InlineData( // left-out items of an enumeration go, the kept one stays
        "Das Hähnchenbrustfilet in ein wenig Fett, Sojasauce und Mirin anbraten.",
        "Das Hähnchenbrustfilet in ein wenig Fett anbraten.")]
    [InlineData( // the last comma of a chain becomes the join
        "Nudeln, Ingwer, Pak Choi und Mirin in die Schüssel geben.",
        "Nudeln und Pak Choi in die Schüssel geben.")]
    [InlineData( // the first item of a pair
        "Ingwer und Pilze anschwitzen.",
        "Pilze anschwitzen.")]
    [InlineData( // a second clause about something else keeps the sentence
        "Den Ingwer zugeben und alles gut verrühren.",
        "Den Ingwer zugeben und alles gut verrühren.")]
    [InlineData( // an abbreviation is no sentence end
        "Ingwer, z. B. frisch gerieben, und Nudeln mischen.",
        "Ingwer, z. B. frisch gerieben, und Nudeln mischen.")]
    [InlineData( // a join between clauses is no enumeration
        "Die Nudeln anbraten und den Knoblauchzehe kurz mitbraten.",
        "Die Nudeln anbraten und den Knoblauchzehe kurz mitbraten.")]
    [InlineData( // a comma before a subordinate clause is no enumeration
        "Den Knoblauchzehe, bis er duftet, mit den Nudeln anbraten.",
        "Den Knoblauchzehe, bis er duftet, mit den Nudeln anbraten.")]
    [InlineData( // a preposition the sentence needs stays
        "Die Nudeln zum Ingwer geben.",
        "Die Nudeln zum Ingwer geben.")]
    [InlineData( // nothing to remove
        "Die Nudeln kochen.",
        "Die Nudeln kochen.")]
    public void Clean_TakesLeftOutIngredientsOutWhereTheSentenceStaysWhole(string step, string expected) =>
        Assert.Equal(expected, StepLeaveOut.Clean(step, LeftOut, Kept));

    [Theory]
    [InlineData("Mit Salz und Pfeffer abschmecken.", "Mit Salz abschmecken.")]
    [InlineData("Salz, Pfeffer und Paprika zugeben.", "Salz und Paprika zugeben.")]
    [InlineData("Season with salt and Pfeffer.", "Season with salt.")]
    public void Clean_KnowsSaltAsKept_WithoutALineForIt(string step, string expected) =>
        Assert.Equal(expected, StepLeaveOut.Clean(step, ["Pfeffer"], ["Paprika"]));

    [Theory]
    [InlineData("Das Fleisch salzen und Pfeffer darübermahlen.")]
    [InlineData("Das Wasser salzen und Pfeffer zugeben.")]
    [InlineData("Das Fleisch salzen, Pfeffer und Zucker zugeben.", "Das Fleisch salzen, Zucker zugeben.")]
    [InlineData("Das Blech buttern und Pfeffer aufstreuen.")]
    [InlineData("Das Fleisch pfeffern, Zucker zugeben.")] // the left-out food as a verb
    public void Clean_NeverTakesAVerbForAFood(string step, string? expected = null)
    {
        string[][] lists = [["Fleisch", "Zucker", "Butter"], ["Fleisch", "Zucker", "Butter", "Salz"]];
        Assert.All(lists, kept => Assert.Equal(expected ?? step, StepLeaveOut.Clean(step, ["Pfeffer"], kept)));
    }

    [Theory]
    [InlineData("Das Fleisch braten. Die Auberginen mit Salz bestreuen.", "Das Fleisch braten.")]
    [InlineData("Das Fleisch braten. Die Auberginen salzen.", "Das Fleisch braten.")]
    [InlineData("Das Fleisch braten. Die Auberginen in Scheiben schneiden, salzen.", "Das Fleisch braten.")]
    [InlineData("Das Fleisch braten. Auberginen würfeln & salzen.", "Das Fleisch braten.")]
    [InlineData("Das Fleisch braten. Die Auberginen (geschält) salzen.", "Das Fleisch braten.")]
    [InlineData("Das Fleisch braten. Die Auberginen mit grobem Meersalz bestreuen.", "Das Fleisch braten.")]
    [InlineData("Das Fleisch braten. Auberginen würfeln, Nudelwasser salzen.", "Das Fleisch braten. Auberginen würfeln, Nudelwasser salzen.")]
    [InlineData("Das Fleisch braten. Die Auberginen (und das Wasser) salzen.", "Das Fleisch braten. Die Auberginen (und das Wasser) salzen.")]
    [InlineData("Das Fleisch braten. Die Auberginen (auch das Wasser) salzen.", "Das Fleisch braten. Die Auberginen (auch das Wasser) salzen.")]
    [InlineData("Das Fleisch braten. Die Auberginen (Wasser zugeben) salzen.", "Das Fleisch braten. Die Auberginen (Wasser zugeben) salzen.")]
    [InlineData("Das Fleisch braten. Auberginen zugeben, salzen.", "Das Fleisch braten. Auberginen zugeben, salzen.")]
    [InlineData("Das Fleisch braten. Mit Salz, Auberginen anrichten.", "Das Fleisch braten. Mit Salz, Auberginen anrichten.")]
    public void Clean_SaltOnTheLeftOutFoodGoesAlong(string step, string expected) =>
        Assert.Equal(expected, StepLeaveOut.Clean(step, ["Auberginen"], ["Fleisch"]));

    [Theory]
    [InlineData("Die Nudeln kochen. Salz zugeben, Pfeffer darübermahlen.")]
    [InlineData("Die Nudeln kochen. Mit Salz & Pfeffer abschmecken.")]
    [InlineData("Die Nudeln kochen. Mit Salz/Pfeffer würzen.")]
    [InlineData("Die Nudeln kochen. Mit Pfeffer, mit Salz abschmecken.", "Die Nudeln kochen. Mit Salz abschmecken.")]
    [InlineData("Die Nudeln kochen. Den Pfeffer mit etwas Salz mörsern.", "Die Nudeln kochen.")] // the salt only serves the pepper
    [InlineData("Die Nudeln kochen. Kräftig salzen, pfeffern.")]
    [InlineData("Die Nudeln kochen. Salzen & pfeffern.")]
    [InlineData("Die Nudeln kochen. Erst salzen dann pfeffern.")]
    [InlineData("Die Nudeln kochen. Mit Pfeffer würzen, salzen.", "Die Nudeln kochen. Würzen, salzen.")]
    [InlineData("Die Nudeln kochen. Mit Meersalz, Pfeffer abschmecken.")]
    [InlineData("Die Nudeln kochen. Den Pfeffer mit Meersalz mörsern.", "Die Nudeln kochen.")]
    [InlineData("Die Nudeln mit Pfeffer (und Salz) würzen.")]
    [InlineData("Die Nudeln kochen. Mit Pfeffer & Meersalz abschmecken.")]
    [InlineData("Die Nudeln kochen. Mit Pfeffer/Meersalz würzen.")]
    [InlineData("Die Nudeln kochen. Mit Pfeffer, Meersalz abschmecken.", "Die Nudeln kochen. Mit Meersalz abschmecken.")]
    [InlineData("Sazonar con Pfeffer y con sal.")]
    public void Clean_KeepsTheSaltASentenceAsksFor(string step, string? expected = null) =>
        Assert.Equal(expected ?? step, StepLeaveOut.Clean(step, ["Pfeffer"], ["Nudeln"]));

    [Theory]
    [InlineData("Salz", "Kräftig salzen.")]
    [InlineData("Kräutersalz", "Das Kräutersalz zugeben.")]
    [InlineData("Grobes Meersalz", "Grobes Meersalz zugeben.")]
    public void Clean_SaltThatIsLeftOutItselfGoes(string leftOut, string sentence) =>
        Assert.Equal("Die Nudeln kochen.", StepLeaveOut.Clean($"Die Nudeln kochen. {sentence}", [leftOut], ["Nudeln"]));

    [Fact]
    public void Clean_KeepsASentenceWithANumber_AndNeverEmptiesAStep()
    {
        Assert.Equal("Ingwer 5 Minuten ziehen lassen.", StepLeaveOut.Clean("Ingwer 5 Minuten ziehen lassen.", LeftOut, Kept));
        Assert.Equal("Den Ingwer reiben.", StepLeaveOut.Clean("Den Ingwer reiben.", LeftOut, Kept));
    }

    [Fact]
    public void MarkStep_WithKeptNames_MarksOnlyWhatMustStay()
    {
        var parts = AdaptedRecipe.MarkStep(
            "Das Hühnerbrühepulver mit dem heißen Wasser verrühren. Den Ingwer klein schneiden.", null, LeftOut, Kept);

        Assert.Equal("Das Hühnerbrühepulver mit dem heißen Wasser verrühren.", string.Concat(parts.Select(p => p.Text)));
        Assert.Equal(["Hühnerbrühepulver"], parts.Where(p => p.LeftOut).Select(p => p.Text));
    }

    [Theory]
    [InlineData("Knoblauchzehen", "Knoblauch, Kümmel, Salz und wenig Wasser zugeben.", "Kümmel, Salz und wenig Wasser zugeben.")]
    [InlineData("knoblauchzehe", "Die Nudeln mit Knoblauch und Kümmel mischen.", "Die Nudeln mit Kümmel mischen.")]
    [InlineData("Zwiebelringe", "Kümmel und Zwiebel anbraten.", "Kümmel anbraten.")]
    [InlineData("Schwarze Oliven", "Kümmel und Oliven zugeben.", "Kümmel zugeben.")]
    [InlineData("junger gouda", "Kümmel und Gouda mischen.", "Kümmel mischen.")]
    [InlineData("Junger geriebener Gouda", "Kümmel und Gouda mischen.", "Kümmel mischen.")]
    [InlineData("Frische Knoblauchzehen", "Kümmel und Knoblauch anbraten.", "Kümmel anbraten.")]
    [InlineData("Frische Knoblauchzehen", "Kümmel und Knoblauchzehen anbraten.", "Kümmel anbraten.")]
    public void MarkStep_KnowsTheFoodAlone_WhereTheListNamesAPieceOrDescribesIt(string leftOut, string step, string expected) =>
        Assert.Equal(expected, Text(step, [leftOut], [$"frische {leftOut}", "Kümmel", "Wasser", "Nudeln"]));

    [Theory]
    [InlineData("Grüne Oliven", "Olivenöl", "Oliven und Salz unterrühren.", "Salz unterrühren.")]
    [InlineData("Schwarze Oliven", "natives Olivenöl, mild", "Kümmel und Oliven zugeben.", "Kümmel zugeben.")]
    public void MarkStep_AKeptOilIsNotTheFoodAlone(string leftOut, string oil, string step, string expected) =>
        Assert.Equal(expected, Text(step, [leftOut], [leftOut, oil, "Kümmel"]));

    [Fact]
    public void MarkStep_MarksTheCheeseTheListDescribes()
    {
        const string Step = "Die Masse in die Form füllen und den geriebenen Gouda gleichmäßig darüber verteilen.";
        var parts = AdaptedRecipe.MarkStep(Step, null, ["Junger Gouda"], ["junger gouda", "Kartoffel", "Butter"]);

        Assert.Equal(Step, string.Concat(parts.Select(p => p.Text)));
        Assert.Equal(["Gouda"], parts.Where(p => p.LeftOut).Select(p => p.Text));
    }

    [Fact]
    public void MarkStep_ATranslatedLineIsStillTheFoodsOwn()
    {
        const string Step = "Add the olives to the pan.";
        var parts = AdaptedRecipe.MarkStep(Step, null, ["schwarze olive", "Black olives"], ["schwarze olive", "pitted black olives", "Butter"]);

        Assert.Equal(["olives"], parts.Where(p => p.LeftOut).Select(p => p.Text));
    }

    [Fact]
    public void MarkStep_ASentenceWithOnlyTheFoodAlone_StaysMarked()
    {
        var parts = AdaptedRecipe.MarkStep("Die Nudeln kochen. Den Knoblauch hacken.", null, ["Knoblauchzehen"], ["Knoblauchzehen", "Nudeln"]);

        Assert.Equal("Die Nudeln kochen. Den Knoblauch hacken.", string.Concat(parts.Select(p => p.Text)));
        Assert.Equal(["Knoblauch"], parts.Where(p => p.LeftOut).Select(p => p.Text));
    }

    [Theory]
    [InlineData("Junger Gouda", "Den jungen Gouda und die Butter in die Pfanne geben.", "Die Butter in die Pfanne geben.")]
    [InlineData("Getrocknete Tomaten", "Die getrockneten Tomaten und das Basilikum zugeben.", "Das Basilikum zugeben.")]
    [InlineData("Frischer Ingwer", "Den frischen Ingwer und den Knoblauch zugeben.", "Den Knoblauch zugeben.")]
    [InlineData("Gouda", "Butter, geriebenen Gouda und Basilikum mischen.")] // the basil may be grated too
    [InlineData("Gouda", "Butter, geriebenen Gouda und das Basilikum mischen.", "Butter und das Basilikum mischen.")]
    [InlineData("Knoblauchzehen", "Butter und gehackten Knoblauch, Basilikum zugeben.")]
    [InlineData("Knoblauchzehen", "Butter und gehackten Knoblauch & Basilikum zugeben.")]
    [InlineData("Gouda", "Den würzigen Gouda und die Butter zugeben.", "Die Butter zugeben.")] // the article tells it is an adjective
    [InlineData("Gouda", "Mit würzigem Gouda und Butter mischen.")]
    [InlineData("Gouda", "Butter und den geriebenen Gouda mischen.", "Butter mischen.")]
    [InlineData("Junger Gouda", "Den geriebenen Gouda und Butter zugeben.")] // the butter is not grated
    [InlineData("Junger Gouda", "Den fein geriebenen Gouda und die Butter zugeben.")]
    [InlineData("Junger Gouda", "Den jungen, geriebenen Gouda und die Butter zugeben.")]
    [InlineData("Knoblauchzehen", "Gehackten Knoblauch, Basilikum und Butter zugeben.")] // the basil may be chopped too
    [InlineData("Tomate", "Die gehackten Tomaten und die Butter zugeben.")] // a kept line is chopped tomatoes
    public void MarkStep_NeverLeavesAnAdjectiveBehind(string leftOut, string step, string? expected = null) =>
        Assert.Equal(expected ?? step, Text(step, [leftOut],
            [leftOut, "Butter", "Basilikum", leftOut == "Tomate" ? "Gehackte Tomaten" : "Wasser", leftOut == "Knoblauchzehen" ? "Wasser" : "Knoblauch"]));

    [Theory]
    [InlineData("Knoblauch", "Schäle Knoblauch und die Zwiebeln.", "Schäle die Zwiebeln.")]
    [InlineData("Gouda", "Wasche die Tomaten und schneide Gouda in Würfel.")]
    [InlineData("Gouda", "Wasche die Tomaten und verknete Gouda und die Butter.", "Wasche die Tomaten und verknete die Butter.")]
    [InlineData("Junger Gouda", "Reibe Gouda und die Butter in die Schüssel.", "Reibe die Butter in die Schüssel.")]
    [InlineData("Junger Gouda", "Reibe jungen Gouda und die Butter in die Schüssel.")]
    [InlineData("Gouda", "Combine Gouda and the Butter in a bowl.", "Combine the Butter in a bowl.")]
    [InlineData("Gouda", "Then Gouda and the Butter.", "Then the Butter.")]
    [InlineData("Gouda", "Heute Gouda und die Butter zugeben.", "Heute die Butter zugeben.")]
    [InlineData("Gouda", "Außerdem Gouda und die Butter zugeben.", "Außerdem die Butter zugeben.")]
    [InlineData("Gouda", "Butter sowie Gouda mischen.", "Butter mischen.")]
    [InlineData("Pfeffer", "Mit Salz sowie Pfeffer würzen.", "Mit Salz würzen.")]
    [InlineData("Knoblauch", "Dann werden Knoblauch, Zwiebel und Butter gemischt.", "Dann werden Zwiebel und Butter gemischt.")]
    [InlineData("Knoblauch", "Wir geben Knoblauch und Zwiebel dazu.", "Wir geben Zwiebel dazu.")]
    [InlineData("Knoblauch", "Jetzt können Knoblauch und Zwiebel dazu.", "Jetzt können Zwiebel dazu.")]
    public void MarkStep_NeverTakesAVerbOrAdverbForAnAdjective(string leftOut, string step, string? expected = null) =>
        Assert.Equal(expected ?? step, Text(step, [leftOut], [leftOut, "Butter", "Zwiebel", "Tomate"]));

    [Theory]
    [InlineData("200 g Gouda und die Butter zugeben.")]
    [InlineData("200 g jungen Gouda und die Butter zugeben.")]
    [InlineData("2 kleine Stücke Gouda und die Butter zugeben.")]
    [InlineData("½ Gouda, Butter und Basilikum zugeben.")]
    [InlineData("Die Hälfte des Goudas und die Butter zugeben.")]
    [InlineData("Die Hälfte des jungen Goudas und die Butter zugeben.")]
    [InlineData("Die Hälfte vom Gouda und die Butter zugeben.")]
    [InlineData("Zwei Scheiben Gouda und die Butter zugeben.")]
    [InlineData("Scheiben Gouda und die Butter zugeben.")]
    [InlineData("Einige Scheiben Gouda und die Butter zugeben.")]
    [InlineData("Ein paar Würfel Gouda und die Butter zugeben.")]
    [InlineData("Einen Löffel Gouda und die Butter zugeben.")]
    [InlineData("Einen Hauch Gouda und die Butter zugeben.")]
    [InlineData("Mit einem Hauch Gouda und Butter bestreuen.")]
    [InlineData("Einige Goudas und die Butter zugeben.")]
    [InlineData("Die Scheiben vom Gouda und die Butter zugeben.")]
    [InlineData("Rinde des Goudas und die Butter zugeben.")]
    [InlineData("Add a slice of Gouda and the Butter.")]
    [InlineData("Den Rest Gouda und die Butter zugeben.")]
    [InlineData("Eine Prise Gouda und Butter zugeben.")]
    [InlineData("Die Rinde des Goudas und die Butter zugeben.")]
    [InlineData("Add half of the Gouda and the Butter.")]
    [InlineData("Añadir 200 g de Gouda y Butter.")]
    [InlineData("Die Hälfte der Butter und den Gouda zugeben.", "Die Hälfte der Butter zugeben.")] // the share of a kept food
    [InlineData("Butter und Gouda 10 Minuten rühren.", "Butter 10 Minuten rühren.")]
    [InlineData("In der Pfanne den Gouda und die Butter schmelzen.", "In der Pfanne die Butter schmelzen.")]
    [InlineData("In einer großen Pfanne Gouda und die Butter schmelzen.", "In einer großen Pfanne die Butter schmelzen.")]
    [InlineData("Zum Schluss Gouda und Butter zugeben.", "Zum Schluss Butter zugeben.")]
    [InlineData("Mit dem Mixer Gouda und Butter verrühren.", "Mit dem Mixer Butter verrühren.")]
    [InlineData("Dem Teig Gouda und Butter zugeben.", "Dem Teig Butter zugeben.")]
    [InlineData("Wenn der Gouda und die Butter schmelzen, rühren.", "Wenn die Butter schmelzen, rühren.")]
    [InlineData("3 Eier und Gouda verrühren.", "3 Eier verrühren.")]
    [InlineData("Nach 5 Minuten den Gouda und die Butter zugeben.", "Nach 5 Minuten die Butter zugeben.")]
    [InlineData("Nach 10 bis 15 Min Gouda und die Butter zugeben.", "Nach 10 bis 15 Min die Butter zugeben.")]
    [InlineData("Bei 180 Grad Gouda und Butter backen.", "Bei 180 Grad Butter backen.")]
    [InlineData("Bei 180°C Gouda und Butter backen.", "Bei 180°C Butter backen.")]
    [InlineData("Bei 180 °C Gouda und Butter backen.", "Bei 180 °C Butter backen.")]
    [InlineData("Bei 180 ° Gouda und Butter backen.", "Bei 180 ° Butter backen.")]
    [InlineData("1. Gouda und Butter mischen.", "1. Butter mischen.")]
    [InlineData("1. Reibe Gouda und die Butter in die Schüssel.", "1. Reibe die Butter in die Schüssel.")]
    [InlineData("Geben Sie Gouda und Butter in die Pfanne.", "Geben Sie Butter in die Pfanne.")]
    [InlineData("1. Dann der Gouda und die Butter.", "1. Dann die Butter.")]
    [InlineData("Eier schälen . Gouda und Butter mischen.", "Eier schälen. Butter mischen.")]
    [InlineData(".. Gouda und Butter mischen.", ".. Butter mischen.")]
    [InlineData("... Gouda und Butter mischen.", "... Butter mischen.")]
    [InlineData("... Reibe Gouda und die Butter in die Schüssel.", "... Reibe die Butter in die Schüssel.")]
    [InlineData("Eier schälen ... dann Gouda und Butter mischen.", "Eier schälen... dann Butter mischen.")]
    [InlineData("Butter und Gouda (200 g) zugeben.")]
    [InlineData("Butter und Gouda [200 g] zugeben.")]
    [InlineData("Butter und jungen Gouda (200 g) zugeben.")]
    [InlineData("Butter, Eier und Gouda (gerieben) mischen.")]
    [InlineData("Gouda und Butter (200 g) mischen.", "Butter (200 g) mischen.")]
    [InlineData("2 EL Gouda und die Butter zugeben.")]
    [InlineData("2 el Gouda und die Butter zugeben.")]
    [InlineData("Mit 2 EL Gouda und Butter bestreuen.")]
    [InlineData("2 EL geriebenen Gouda und die Butter zugeben.")]
    [InlineData("Einen EL Gouda und Butter zugeben.")]
    [InlineData("El Gouda y Butter.", "Butter.")]
    [InlineData("Butter und Gouda à 200 g zugeben.")]
    [InlineData("Butter und Gouda je 200 g zugeben.")]
    [InlineData("Butter und Gouda zu ca. 200 g zugeben.")]
    [InlineData("Butter und Gouda 200 g zugeben.")]
    [InlineData("Butter und Gouda, 200 g, zugeben.")]
    [InlineData("Butter und Gouda, 1/2 Stück.")]
    [InlineData("Butter und Gouda, 200 g Mehl und Zucker mischen.", "Butter, 200 g Mehl und Zucker mischen.")]
    [InlineData("Butter und Gouda 10 Minuten rühren.", "Butter 10 Minuten rühren.")]
    [InlineData("Butter und Gouda 10 bis 15 Min. rühren.", "Butter 10 bis 15 Min. rühren.")]
    [InlineData("Butter und Gouda ca. 1/2 Stunde ziehen lassen.", "Butter ca. 1/2 Stunde ziehen lassen.")]
    [InlineData("Butter und Gouda in 2 Schritten zugeben.", "Butter in 2 Schritten zugeben.")]
    [InlineData("Butter und Gouda – 200 g – zugeben.")]
    [InlineData("Butter und Gouda: 200 g, zugeben.")]
    [InlineData("Butter und Gouda, davon 200 g, zugeben.")]
    [InlineData("Butter und Gouda zu je 200 g zugeben.")]
    [InlineData("Butter und Gouda pro Person 2 Scheiben zugeben.")]
    [InlineData("Butter und Gouda/Brie zugeben.")]
    [InlineData("Butter und Gouda* zugeben.")]
    [InlineData("Butter und Gouda & Basilikum zugeben.", "Butter & Basilikum zugeben.")]
    [InlineData("2 Msp. Gouda und Butter zugeben.")]
    [InlineData("1 gestr. EL Gouda und Butter zugeben.")]
    [InlineData("Reichlich Gouda und Butter zugeben.")]
    [InlineData("Butter und Gouda-Sauce mischen.")]
    [InlineData("Die Gouda-Sauce rühren.")]
    [InlineData("2 × Gouda und die Butter zugeben.")]
    [InlineData("2 (kleine) Gouda und die Butter zugeben.")]
    [InlineData("Ein Stück (200 g) Gouda und die Butter zugeben.")]
    [InlineData("In der Pfanne (26 cm) Gouda und Butter schmelzen.", "In der Pfanne (26 cm) Butter schmelzen.")]
    public void MarkStep_NeverLeavesAnAmountToTheNextFood(string step, string? expected = null)
    {
        var parts = AdaptedRecipe.MarkStep(step, null, ["Junger Gouda"], ["Junger Gouda", "Butter", "Basilikum", "Eier"]);

        Assert.Equal(expected ?? step, string.Concat(parts.Select(p => p.Text)));
        Assert.Equal(expected is null ? 1 : 0, parts.Count(p => p.LeftOut));
    }

    [Theory]
    [InlineData("Speckwürfel", "Den Speck in der Pfanne knusprig anbraten.", "Den Speck in der Pfanne knusprig anbraten.", "Speck")]
    [InlineData("Schinkenwürfel", "Butter und Schinken zugeben.", "Butter zugeben.")]
    [InlineData("Rote Kürbiswürfel", "Butter und Kürbis zugeben.", "Butter zugeben.")]
    [InlineData("Kürbiswürfel", "Den Kürbis und die Butter zugeben.", "Die Butter zugeben.")]
    [InlineData("Pilzscheiben", "Butter und Pilze zugeben.", "Butter zugeben.")]
    [InlineData("Brötchenwürfel", "Butter und Brötchen zugeben.", "Butter zugeben.")]
    [InlineData("Weiße Rüben", "Butter und Rüben zugeben.", "Butter zugeben.")]
    public void MarkStep_AGroupWordStillMeansThePiecesOfTheList(string leftOut, string step, string expected, params string[] marked)
    {
        var parts = AdaptedRecipe.MarkStep(step, null, [leftOut], [leftOut, "Butter"]);

        Assert.Equal(expected, string.Concat(parts.Select(p => p.Text)));
        Assert.Equal(marked, parts.Where(p => p.LeftOut).Select(p => p.Text));
    }

    [Theory]
    [InlineData("Gemüsebrühwürfel", "Reis und Gemüsebrühe zugeben.")]
    [InlineData("Hühnerbrühwürfel", "Reis zugeben, mit Hühnerbrühe auffüllen und garen.")]
    [InlineData("Bouillonwürfel", "Reis und Bouillon zugeben.")]
    [InlineData("Suppenwürfel", "Reis und Suppe zugeben.")]
    [InlineData("Fondwürfel", "Reis und Fond zugeben.")]
    public void MarkStep_KeepsTheLiquid_WhenTheStockCubeGoes(string leftOut, string step)
    {
        var parts = AdaptedRecipe.MarkStep(step, null, [leftOut], [leftOut, "Reis"]);

        Assert.Equal(step, string.Concat(parts.Select(p => p.Text)));
        Assert.DoesNotContain(parts, p => p.LeftOut);
    }

    [Theory]
    [InlineData("Rote Zwiebeln", "Zwiebel", "Kümmel und Zwiebeln anbraten.")] // the kept one in singular
    [InlineData("Schwarze Oliven", "Grüne Olive", "Kümmel und Oliven zugeben.")]
    [InlineData("Knoblauchzehen", "Knoblauchpulver", "Knoblauch und Kümmel zugeben.")] // the powder may be meant
    [InlineData("Junger Gouda", "Alter Gouda", "Kümmel und Gouda mischen.")]
    [InlineData("Frische Sahne", "Rahm", "Kümmel und Sahne mischen.")]
    [InlineData("Saure Gurken", "Tomate", "Kümmel und Gurken mischen.")] // another food, not a described one
    [InlineData("Getrocknete Pilze", "Champignons", "Zwiebeln und Pilze anbraten.")]
    [InlineData("Getrocknete Pilze", "Champignons", "Die Pilze in Scheiben schneiden.")]
    [InlineData("Gehackte Nüsse", "Mandeln", "Kümmel und Nüsse mischen.")]
    [InlineData("Gemahlene Nüsse", "Walnusskerne", "Kümmel und Nüsse mischen.")]
    [InlineData("Geröstete Kerne", "Sesam", "Kümmel und Kerne mischen.")]
    [InlineData("Gekochte Eier", "Ei", "Eier und Kümmel schaumig rühren.")]
    [InlineData("Frisches Eigelb", "Bio-Eier", "Eigelb und Kümmel verrühren.")]
    [InlineData("Geröstetes Sesamöl", "Sesamöl", "Kümmel und Sesamöl mischen.")]
    [InlineData("Mildes Olivenöl", "Olivenöl", "Mit Olivenöl beträufeln und den Kümmel zugeben.")]
    [InlineData("Braune Pilze", "Champignons", "Kümmel und Pilze zugeben.")]
    [InlineData("Getrocknete Pilzscheiben", "Champignons", "Kümmel und Pilze anbraten.")]
    [InlineData("Braune Pilzscheiben", "Champignons", "Kümmel und Pilze anbraten.")]
    [InlineData("Kleine Kürbiswürfel", "Hokkaido", "Kümmel und Kürbis zugeben.")]
    [InlineData("Geräucherte Speckwürfel", "Pancetta", "Kümmel und Speck zugeben.")]
    [InlineData("Weiße Pilze", "Champignons", "Kümmel und Pilze zugeben.")]
    [InlineData("Braune Nüsse", "Mandeln", "Kümmel und Nüsse zugeben.")]
    [InlineData("Kleiner Kürbis", "Hokkaido", "Den Kürbis und den Kümmel zugeben.")]
    [InlineData("Kleine Kürbisse", "Hokkaido", "Die Kürbisse und den Kümmel zugeben.")]
    [InlineData("Rote Kürbisse", "Kürbis", "Die Kürbisse und den Kümmel zugeben.")]
    [InlineData("Kleine Würste", "Cervelat", "Die Würste und den Kümmel zugeben.")]
    [InlineData("Reife Äpfel", "Apfel", "Kümmel und Äpfel mischen.")]
    [InlineData("Frische Tomaten", "Getrocknete Tomaten", "Kümmel und Tomaten mischen.")]
    [InlineData("Strudelblätter", "Mehl", "Kümmel zugeben. Den Strudel backen.")]
    [InlineData("Teigblätter", "Mehl", "Den Teig kneten.")]
    [InlineData("Rote Sauce", "Mehl", "Die Sauce abschmecken und Kümmel zugeben.")]
    [InlineData("Weiße Schokolade", "Kuvertüre", "Den Teig rühren. Die Schokolade schmelzen.")]
    [InlineData("Schokoladenstücke", "Kuvertüre", "Den Teig rühren. Die Schokoladen schmelzen.")]
    [InlineData("Käsescheiben", "Parmesan", "Den Auflauf backen. Mit Käse bestreuen.")]
    [InlineData("Käsescheiben", "Parmesan", "Käse und Kümmel mischen.")]
    [InlineData("Weinblätter", "Riesling", "Reis zugeben. Mit Wein ablöschen.")]
    [InlineData("Schwarzer Essig", "Balsamico", "Kümmel zugeben. Mit Essig abschmecken.")]
    [InlineData("Lasagneblätter", "Mehl", "Kümmel zugeben. Die Lasagne servieren.")]
    [InlineData("Glutenfreie Lasagneblätter", "Mehl", "Kümmel zugeben. Die glutenfreie Lasagne servieren.")]
    [InlineData("Pizzastangen", "Mehl", "Kümmel zugeben. Die Pizza backen.")]
    public void MarkStep_KeepsAWordThatCanMeanAnotherThing(string leftOut, string kept, string step)
    {
        var parts = AdaptedRecipe.MarkStep(step, null, [leftOut], [leftOut, kept, "Kümmel"]);

        Assert.Equal(step, string.Concat(parts.Select(p => p.Text)));
        Assert.DoesNotContain(parts, p => p.LeftOut);
    }

    [Theory]
    [InlineData("2 EL Petersilie und Dill zugeben.")]
    [InlineData("Mit 2 EL Petersilie und Dill bestreuen.")]
    [InlineData("2 EL Petersilie, Dill und Butter zugeben.")]
    [InlineData("2 EL gehackte Petersilie und den Dill zugeben.")]
    [InlineData("Einen EL Petersilie und Dill zugeben.")]
    public void MarkStep_ASpoonIsNoArticle(string step)
    {
        Assert.Equal(step, Text(step, ["Frische Petersilie"], ["Frische Petersilie", "Dill", "Butter"]));
        Assert.Equal(step, Text(step, ["Petersilie"], ["Petersilie", "Dill", "Butter"]));
    }

    private static string Text(string step, string[] leftOut, string[] kept) =>
        string.Concat(AdaptedRecipe.MarkStep(step, null, leftOut, kept).Select(p => p.Text));
}
