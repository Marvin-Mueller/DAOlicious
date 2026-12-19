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
    [InlineData( // nothing to remove
        "Die Nudeln kochen.",
        "Die Nudeln kochen.")]
    public void Clean_TakesLeftOutIngredientsOutWhereTheSentenceStaysWhole(string step, string expected) =>
        Assert.Equal(expected, StepLeaveOut.Clean(step, LeftOut, Kept));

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
}
