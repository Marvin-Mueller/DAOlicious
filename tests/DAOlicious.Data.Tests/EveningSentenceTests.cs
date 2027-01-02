using System.Globalization;
using DAOlicious.Data;

namespace DAOlicious.Data.Tests;

/// <summary>One sentence about a meal with guests, read by fixed words (docs/plans/evening.md).</summary>
public sealed class EveningSentenceTests
{
    /// <summary>A Wednesday morning.</summary>
    private static readonly DateTime Now = new(2027, 1, 6, 9, 0, 0, DateTimeKind.Unspecified);

    private static readonly (string Id, string Name)[] People = [("p-kim", "Kim"), ("p-alex", "Alex")];

    private static EveningReading? Read(string text, string language = "de", DateTime? now = null) =>
        EveningSentence.Read(text, language, now ?? Now, People);

    private static string Shown(EveningReading? reading) => reading is null
        ? "-"
        : string.Create(CultureInfo.InvariantCulture, $"{reading.Day:MM-dd} {reading.Meal} {reading.ServeAt:HH:mm} {reading.Guests?.ToString(CultureInfo.InvariantCulture) ?? "?"}");

    [Theory]
    [InlineData("Samstag kommen vier Freunde zum Znacht", "01-09 Dinner 18:30 4")]
    [InlineData("Am Samstag kommen 4 Freunde zum Essen", "01-09 Dinner 18:30 4")]
    [InlineData("Samstagabend kommen meine Eltern", "01-09 Dinner 18:30 2")]
    [InlineData("Freitagmittag Besuch von zwei Kollegen", "01-08 Lunch 12:30 2")]
    [InlineData("Morgen Abend kommen Gäste", "01-07 Dinner 18:30 ?")]
    [InlineData("morgen kommen 6 Gäste um 19 Uhr", "01-07 Dinner 19:00 6")]
    [InlineData("Übermorgen kommt meine Schwester zum Zmittag", "01-08 Lunch 12:30 1")]
    [InlineData("Heute Abend kommen ein paar Freunde", "01-06 Dinner 18:30 ?")]
    [InlineData("Sonntag Brunch mit sechs Freunden um 10", "01-10 Breakfast 10:00 6")]
    [InlineData("Am 14. kommen drei Freundinnen um halb acht", "01-14 Dinner 19:30 3")]
    [InlineData("Am 14.2. feiern wir Geburtstag mit 8 Gästen", "02-14 Dinner 18:30 8")]
    [InlineData("14. Februar Geburtstag", "02-14 Dinner 18:30 ?")]
    [InlineData("Nächsten Samstag kommen meine Mutter und mein Bruder um 7", "01-09 Dinner 19:00 2")]
    [InlineData("Übernächsten Freitag kommen vier gute Freunde", "01-15 Dinner 18:30 4")]
    [InlineData("In zwei Wochen kommen die Schwiegereltern und zwei Freunde", "01-20 Dinner 18:30 4")]
    [InlineData("Samstag kommen 6 Leute zum Essen, 19:30", "01-09 Dinner 19:30 6")]
    [InlineData("Am Samschtig chömed vier Fründe zum Znacht", "01-09 Dinner 18:30 4")]
    [InlineData("Freunde kommen zum Essen", "01-06 Dinner 18:30 ?")]
    [InlineData("Mittwoch kommen zwei Freunde zum Znacht", "01-06 Dinner 18:30 2")]
    public void German_IsRead(string text, string expected) => Assert.Equal(expected, Shown(Read(text)));

    [Theory]
    [InlineData("en", "Saturday four friends are coming for dinner", "01-09 Dinner 18:30 4")]
    [InlineData("en", "Tomorrow my parents come over at 7 pm", "01-07 Dinner 19:00 2")]
    [InlineData("en", "Four friends are coming on Friday at half past seven", "01-08 Dinner 19:30 4")]
    [InlineData("en", "Birthday party on the 14th with 8 guests", "01-14 Dinner 18:30 8")]
    [InlineData("en", "Having two friends over for lunch on Friday", "01-08 Lunch 12:30 2")]
    [InlineData("es", "El sábado vienen cuatro amigos a cenar", "01-09 Dinner 18:30 4")]
    [InlineData("es", "Mañana vienen mis padres a las 8", "01-07 Dinner 20:00 2")]
    [InlineData("es", "El viernes vienen seis amigos a cenar a las ocho y media", "01-08 Dinner 20:30 6")]
    public void OtherLanguages_AreRead(string language, string text, string expected) => Assert.Equal(expected, Shown(Read(text, language)));

    [Theory]
    [InlineData("schnell, ohne Ofen, mit Zucchini")]
    [InlineData("Lasagne am Freitag")]
    [InlineData("Rezepte für Gäste am Samstag")]
    [InlineData("Ideen für Geburtstag")]
    [InlineData("Geburtstagskuchen")]
    [InlineData("Brunch")]
    [InlineData("Gäste")]
    [InlineData("Gestern hatten wir Gäste")]
    [InlineData("Letzten Samstag kamen vier Freunde")]
    [InlineData("Samstag gehen wir zu Freunden essen")]
    [InlineData("Samstag sind wir bei Freunden eingeladen")]
    [InlineData("Was koche ich am Samstag für Gäste?")]
    [InlineData("Bauchweh nach dem Abendessen")]
    [InlineData("Essen für 6 Personen am Samstag")]
    [InlineData("Darf Kim Erdnüsse essen")]
    [InlineData("Milch kommt auf die Liste")]
    public void OtherSentences_AreLeftToTheirReaders(string text) => Assert.Null(Read(text));

    [Fact]
    public void PeopleTheHouseholdKeeps_AreNamedNotCounted()
    {
        var reading = Read("Samstag kommen Kim und zwei Freunde");

        Assert.NotNull(reading);
        Assert.Equal(["p-kim"], reading.Known);
        Assert.Equal(2, reading.Guests);
    }

    [Fact]
    public void TheWholeTable_IsKeptApartFromTheGuests()
    {
        var reading = Read("Samstag essen wir zu sechst mit Freunden");

        Assert.NotNull(reading);
        Assert.Equal(6, reading.Table);
        Assert.Null(reading.Guests);
    }

    [Fact]
    public void TheOccasion_KeepsItsWrittenName() => Assert.Equal("Geburtstag", Read("Am 14.2. feiern wir Geburtstag mit 8 Gästen")?.Occasion);

    [Theory]
    [InlineData("Freunde kommen zum Essen", 21, "01-07")]
    [InlineData("Mittwoch kommen zwei Freunde", 21, "01-13")]
    [InlineData("Heute kommen zwei Freunde", 21, "01-06")]
    public void AMealThatIsOver_IsTheNextOne(string text, int hour, string day) =>
        Assert.Equal(day, Read(text, now: Now.Date.AddHours(hour))?.Day.ToString("MM-dd", CultureInfo.InvariantCulture));

    [Fact]
    public void Reading_TakesTheSameSentenceTheSameWay() =>
        Assert.Equal(Shown(Read("Samstag kommen vier Freunde zum Znacht")), Shown(Read("Samstag kommen vier Freunde zum Znacht")));
}
