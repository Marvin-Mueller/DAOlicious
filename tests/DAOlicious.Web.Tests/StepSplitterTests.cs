using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>Long steps become short parts in the cooking mode; remarks at the end become a note.</summary>
public sealed class StepSplitterTests
{
    private const string Cheesecake =
        "Den Knetteig auf einer bemehlten Arbeitsfläche rund ausrollen (circa 29 cm Durchmesser). "
        + "Die Springform mit dem Teig auslegen, etwa 2–3 cm am Rand hochziehen. "
        + "Nun die Füllung in die Form geben, glatt streichen und im heißen Backofen auf der zweiten Schiene von unten ca. 1 Stunde backen. "
        + "Den Kuchen im ausgeschalteten, geöffneten Ofen ca. 30 Minuten ruhen lassen. Dann herausnehmen. "
        + "Anmerkung: Das Rezept ergibt in einer Springform (26 cm) einen Kuchen von 12 Stücken. Darauf beziehen sich die Nährwertangaben pro Portion.";

    [Fact]
    public void LongStep_BecomesShortParts_AndTheRemarkANote()
    {
        var split = StepSplitter.Split(Cheesecake);

        Assert.Equal(
        [
            "Den Knetteig auf einer bemehlten Arbeitsfläche rund ausrollen (circa 29 cm Durchmesser).",
            "Die Springform mit dem Teig auslegen, etwa 2–3 cm am Rand hochziehen.",
            "Nun die Füllung in die Form geben, glatt streichen und im heißen Backofen auf der zweiten Schiene von unten ca. 1 Stunde backen.",
            "Den Kuchen im ausgeschalteten, geöffneten Ofen ca. 30 Minuten ruhen lassen. Dann herausnehmen.",
        ], split.Parts);
        Assert.StartsWith("Anmerkung: Das Rezept ergibt", split.Note, StringComparison.Ordinal);
        Assert.EndsWith("pro Portion.", split.Note, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Zwiebel schälen und fein würfeln.")]
    [InlineData("Butter schmelzen. Mehl einrühren.")]
    [InlineData("Mit Salz, Pfeffer und z. B. Muskat würzen, ca. Hälfte der Sauce beiseitestellen.")]
    public void ShortStep_StaysOnePart(string step)
    {
        var split = StepSplitter.Split(step);

        Assert.Equal([step], split.Parts);
        Assert.Null(split.Note);
    }

    [Fact]
    public void Parts_KeepEveryWord()
    {
        var split = StepSplitter.Split(Cheesecake);
        Assert.Equal(Cheesecake, string.Join(' ', split.Parts.Append(split.Note)));
    }

    [Fact]
    public void EnglishTip_BecomesANote()
    {
        var split = StepSplitter.Split("Bake for 25 minutes until golden. Tip: Freezes well for up to a month.");

        Assert.Equal(["Bake for 25 minutes until golden."], split.Parts);
        Assert.Equal("Tip: Freezes well for up to a month.", split.Note);
    }

    [Fact]
    public void OnlyARemark_StaysTheStep() =>
        Assert.Equal(["Hinweis: Am Vortag vorbereiten."], StepSplitter.Split("Hinweis: Am Vortag vorbereiten.").Parts);

    [Fact]
    public void RemarkFollowedByATimedAction_StaysInTheParts()
    {
        var split = StepSplitter.Split("Teig ausrollen. Tipp: Kalt arbeiten. Dann 20 Minuten backen.");

        Assert.Null(split.Note);
        Assert.Contains(split.Parts, part => part.Contains("20 Minuten backen", StringComparison.Ordinal));
    }
}
