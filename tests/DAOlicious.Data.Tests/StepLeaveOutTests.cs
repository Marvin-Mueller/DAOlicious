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
    [InlineData("Knoblauchzehen", "Gehackten Knoblauch, Kümmel, Salz und wenig Wasser zugeben.", "Gehackten Kümmel, Salz und wenig Wasser zugeben.")]
    [InlineData("knoblauchzehe", "Die Nudeln mit Knoblauch und Kümmel mischen.", "Die Nudeln mit Kümmel mischen.")]
    [InlineData("Zwiebelringe", "Kümmel und Zwiebel anbraten.", "Kümmel anbraten.")]
    [InlineData("Schwarze Oliven", "Kümmel und Oliven zugeben.", "Kümmel zugeben.")]
    public void MarkStep_KnowsTheFoodAlone_WhereTheListNamesAPieceOrColour(string leftOut, string step, string expected) =>
        Assert.Equal(expected, Text(step, [leftOut], [$"frische {leftOut}", "Kümmel", "Wasser", "Nudeln"]));

    [Theory]
    [InlineData("Grüne Oliven", "Olivenöl", "Oliven und Salz unterrühren.", "Salz unterrühren.")]
    [InlineData("Schwarze Oliven", "natives Olivenöl, mild", "Kümmel und Oliven zugeben.", "Kümmel zugeben.")]
    public void MarkStep_AKeptOilIsNotTheFoodAlone(string leftOut, string oil, string step, string expected) =>
        Assert.Equal(expected, Text(step, [leftOut], [leftOut, oil, "Kümmel"]));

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
    [InlineData("Teigblätter", "Mehl", "Den Teig kneten.")]
    [InlineData("Rote Sauce", "Mehl", "Die Sauce abschmecken und Kümmel zugeben.")]
    public void MarkStep_KeepsAWordThatCanMeanAnotherThing(string leftOut, string kept, string step)
    {
        var parts = AdaptedRecipe.MarkStep(step, null, [leftOut], [leftOut, kept, "Kümmel"]);

        Assert.Equal(step, string.Concat(parts.Select(p => p.Text)));
        Assert.DoesNotContain(parts, p => p.LeftOut);
    }

    private static string Text(string step, string[] leftOut, string[] kept) =>
        string.Concat(AdaptedRecipe.MarkStep(step, null, leftOut, kept).Select(p => p.Text));
}
