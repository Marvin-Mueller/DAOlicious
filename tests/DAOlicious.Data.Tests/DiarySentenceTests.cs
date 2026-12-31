using System.Globalization;
using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Data.Tests;

/// <summary>One diary sentence, read by fixed words (docs/features/diary-sentence.md).</summary>
public sealed class DiarySentenceTests
{
    /// <summary>A Friday evening.</summary>
    private static readonly DateTime Evening = new(2026, 12, 11, 21, 30, 0, DateTimeKind.Unspecified);

    private static readonly SentenceFoods Foods = new(["Tomate", "Käse", "Brot", "Joghurt", "Reis"], ["Schnelle Shakshuka mit Feta"]);

    private static readonly string[] NewStatements = [".", ";", ":", "!", " -", " –", "...", "…", "\n"];

    private static SentenceReading Read(string text, string language = "de", DateTime? now = null, DateTime? eaten = null) =>
        DiarySentence.Read(text, DiaryWords.For(language), now ?? Evening, Foods.Contains, (day, _) => eaten is { } at && DateOnly.FromDateTime(at) == day ? at : null);

    private static string At(DateTime at) => at.ToString("dd HH:mm", CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("Bauchweh nach dem Abendessen", Complaints.Stomach)]
    [InlineData("Ich habe starke Kopfschmerzen und mir ist ein bisschen übel", Complaints.Headache | Complaints.Nausea)]
    [InlineData("Mir ist seit heute Morgen total schlecht", Complaints.Nausea)]
    [InlineData("Kein Bauchweh, aber müde", Complaints.Tired)]
    [InlineData("Keine Blähungen und kein Kopfweh, nur Juckreiz", Complaints.Skin)]
    [InlineData("Nase läuft und Herzrasen", Complaints.Nose | Complaints.Heart)]
    [InlineData("migraene", Complaints.Headache)]
    [InlineData("Ohne Milch gegessen und trotzdem Bauchweh", Complaints.Stomach)]
    [InlineData("Buuchweh nach em Znacht", Complaints.Stomach)]
    [InlineData("Kopfsalat gegessen", Complaints.None)]
    [InlineData("Das Bauchweh ist weg", Complaints.None)]
    public void Complaints_AreFoundByTheirWords(string text, Complaints expected) => Assert.Equal(expected, Read(text).Complaints);

    [Theory]
    [InlineData("en", "Stomach ache after dinner", Complaints.Stomach)]
    [InlineData("en", "I don't have a headache but I'm so tired", Complaints.Tired)]
    [InlineData("en", "Runny nose and itching since lunch", Complaints.Nose | Complaints.Skin)]
    [InlineData("es", "Dolor de barriga después de la cena", Complaints.Stomach)]
    [InlineData("de", "Mir tut der Bauch weh", Complaints.Stomach)]
    [InlineData("de", "Mir tut der Kopf weh", Complaints.Headache)]
    [InlineData("en", "My stomach hurt after dinner", Complaints.Stomach)]
    [InlineData("en", "My stomach doesn't hurt", Complaints.None)]
    [InlineData("es", "Me dolió la barriga", Complaints.Stomach)]
    [InlineData("es", "No tengo náuseas, pero me duele mucho la cabeza", Complaints.Headache)]
    public void Complaints_InOtherLanguages(string language, string text, Complaints expected) => Assert.Equal(expected, Read(text, language).Complaints);

    [Theory]
    [InlineData("leichtes Bauchweh", 1)]
    [InlineData("Bauchweh, ziemlich", 2)]
    [InlineData("sehr starkes Kopfweh", 3)]
    [InlineData("Bauchweh", 0)]
    [InlineData("Nach leichtem Abendessen Bauchweh", 0)]
    [InlineData("Leichtes Abendessen, Bauchweh", 0)]
    public void Strength_IsOnlyWhatTheSentenceSays(string text, int expected) => Assert.Equal(expected, Read(text).Strength);

    [Theory]
    [InlineData("Alles gut", true)]
    [InlineData("Gut", true)]
    [InlineData("Heute keine Beschwerden", true)]
    [InlineData("Weder Bauchweh noch Kopfweh", true)]
    [InlineData("Shakshuka gut vertragen", true)]
    [InlineData("Mir geht es nicht gut", false)]
    [InlineData("Tomatensuppe nicht vertragen", false)]
    [InlineData("Alles gut, nur Kopfweh", false)]
    public void Good_NeedsAClearWord(string text, bool good)
    {
        var reading = Read(text);

        Assert.Equal(good, reading.Good);
        Assert.Equal(!good, reading.HasComplaint);
    }

    [Theory]
    [InlineData("Bauchweh nach dem Abendessen", "11 20:00")]
    [InlineData("Bauchweh um 3", "11 15:00")]
    [InlineData("Bauchweh um 8:15", "11 08:15")]
    [InlineData("Seit halb drei Kopfweh", "11 14:30")]
    [InlineData("Kopfweh um 22 Uhr", "10 22:00")]
    [InlineData("Vor zwei Stunden Bauchweh", "11 19:30")]
    [InlineData("Vor einer halben Stunde Bauchweh", "11 21:00")]
    [InlineData("Seit 20 Minuten Bauchweh", "11 21:10")]
    [InlineData("Gestern Abend Bauchweh", "10 20:00")]
    [InlineData("Gestern um 9 Kopfweh", "10 09:00")]
    [InlineData("Gestern um 9 am Abend Kopfweh", "10 21:00")]
    [InlineData("Am Mittwoch Kopfweh", "09 12:00")]
    [InlineData("Heute Nacht Bauchweh", "11 02:00")]
    [InlineData("Zwei Stunden nach dem Mittagessen Bauchweh", "11 14:30")]
    [InlineData("Vor dem Mittagessen Bauchweh", "11 11:30")]
    [InlineData("Bauchweh", "11 21:30")]
    [InlineData("Zum Mittagessen Käsebrot, jetzt Bauchweh", "11 21:30")]
    public void ComplaintTime(string text, string expected) => Assert.Equal(expected, At(Read(text).ComplaintAt));

    [Theory]
    [InlineData("en", "Headache two hours ago", "11 19:30")]
    [InlineData("en", "Headache last night", "10 23:00")]
    [InlineData("en", "Bloated at 3 pm", "11 15:00")]
    [InlineData("es", "Migraña hace una hora", "11 20:30")]
    [InlineData("es", "Migraña a las 5", "11 17:00")]
    public void ComplaintTime_InOtherLanguages(string language, string text, string expected) => Assert.Equal(expected, At(Read(text, language).ComplaintAt));

    [Fact]
    public void AfterAMeal_InTheMorning_MeansLastNight() =>
        Assert.Equal("10 20:00", At(Read("Bauchweh nach dem Abendessen", now: Evening.Date.AddHours(7)).ComplaintAt));

    [Fact]
    public void AfterAMeal_CountsFromTheLoggedOne_ButNeverLiesInTheFuture()
    {
        Assert.Equal("11 19:15", At(Read("Bauchweh nach dem Abendessen", eaten: Evening.Date.AddHours(18.25)).ComplaintAt));
        Assert.Equal("11 21:30", At(Read("Bauchweh nach dem Essen", eaten: Evening.AddMinutes(-10)).ComplaintAt));
    }

    [Theory]
    [InlineData("Zum Mittagessen gab es Käsebrot mit Tomaten", "Käsebrot mit Tomaten", "11 12:30")]
    [InlineData("Ich habe heute um 7 Uhr Müsli gegessen", "Müsli", "11 19:00")]
    [InlineData("Pizza gegessen, danach Bauchweh", "Pizza", "11 20:30")]
    [InlineData("Gestern Abend Pizza gegessen, heute Morgen Kopfweh", "Pizza", "10 20:00")]
    [InlineData("Bauchweh nach der Tomatensuppe", "Tomatensuppe", "11 20:30")]
    [InlineData("Shakshuka gut vertragen", "Shakshuka", "11 20:30")]
    [InlineData("Käsebrot", "Käsebrot", "11 21:30")]
    [InlineData("Bauchweh nach dem Raclette bei Freunden", "Raclette bei Freunden", "11 20:30")]
    [InlineData("Um 12 Raclette und Rotwein, zwei Stunden später leichtes Kopfweh", "Raclette und Rotwein", "11 12:00")]
    [InlineData("Raclette, danach Bauchweh", "Raclette", "11 20:30")]
    [InlineData("Zum Mittagessen Raclette und jetzt Bauchweh", "Raclette", "11 12:30")]
    [InlineData("Raclette zum Mittagessen und jetzt Bauchweh", "Raclette", "11 12:30")]
    [InlineData("Zum Frühstück Joghurt, dann Kopfweh", "Joghurt", "11 08:00")]
    public void Food_IsWhatThePersonWrote(string text, string food, string at)
    {
        var reading = Read(text);

        Assert.Equal((food, at), (reading.Food, At(reading.MealAt)));
    }

    [Theory]
    [InlineData("Nach der Arbeit Kopfweh")]
    [InlineData("Bauchweh nach dem Abendessen")]
    [InlineData("Heute nichts gegessen, Kopfweh")]
    [InlineData("Keine Milch getrunken")]
    [InlineData("Ich hatte Kopfweh beim Lesen")]
    [InlineData("Bauchweh wie immer, hielt lange an")]
    public void Food_IsNotGuessed(string text) => Assert.Null(Read(text).Food);

    [Fact]
    public void MealAndComplaint_EachKeepTheirTime()
    {
        var reading = Read("Um 12 Pizza gegessen, um 15 Uhr Bauchweh");

        Assert.Equal(("11 12:00", "11 15:00"), (At(reading.MealAt), At(reading.ComplaintAt)));
        reading = Read("Gestern Abend Pizza gegessen, heute Morgen Kopfweh");
        Assert.Equal(("10 20:00", "11 08:00"), (At(reading.MealAt), At(reading.ComplaintAt)));
        reading = Read("Gestern Abend Käsebrot gegessen, danach starkes Bauchweh");
        Assert.Equal(("10 20:00", "10 21:00"), (At(reading.MealAt), At(reading.ComplaintAt)));
        reading = Read("Gestern Käsebrot gegessen, danach Bauchweh");
        Assert.Equal(("10 12:00", "10 13:00"), (At(reading.MealAt), At(reading.ComplaintAt)));
        reading = Read("Gestern Käsebrot gegessen, heute Bauchweh");
        Assert.Equal(("10 12:00", "11 21:30"), (At(reading.MealAt), At(reading.ComplaintAt)));
        reading = Read("Um 12 Pizza gegessen, drei Stunden später Bauchweh");
        Assert.Equal(("11 12:00", "11 15:00"), (At(reading.MealAt), At(reading.ComplaintAt)));
    }

    [Fact]
    public void TheMealIsNamed_WithoutAFood()
    {
        Assert.Equal((MealSlot.Dinner, false), (Read("Bauchweh nach dem Abendessen").Meal!.Value, Read("Bauchweh nach dem Abendessen").Ate));
        Assert.False(Read("Ich hatte Kopfweh").Ate);
        Assert.True(Read("Abendessen gegessen wie geplant").Ate);
        Assert.Null(Read("Abendessen gegessen wie geplant").Food);
    }

    [Theory]
    [InlineData("Zwei Gläser Wein, jetzt Kopfweh", DayFactors.Alcohol)]
    [InlineData("Viel Stress und Kopfweh, Ibuprofen genommen", DayFactors.Stress | DayFactors.Painkillers)]
    [InlineData("Kein Alkohol, trotzdem Kopfweh", DayFactors.None)]
    [InlineData("Weder Wein noch Bier, müde", DayFactors.None)]
    [InlineData("Weder Käse noch Wein", DayFactors.None)]
    [InlineData("Weder Kaffee noch Wein, Kopfweh", DayFactors.None)]
    [InlineData("Kein Wein und Bier getrunken, Kopfweh", DayFactors.None)]
    [InlineData("Kein Sport und Wein getrunken", DayFactors.Alcohol)]
    [InlineData("Heute kein Training und Bier getrunken", DayFactors.Alcohol)]
    [InlineData("Kein Stress und Wein getrunken, Kopfweh", DayFactors.Alcohol)]
    [InlineData("Kein Stress und Bier zum Abendessen", DayFactors.Alcohol)]
    [InlineData("Ohne Stress und Wein zum Abendessen", DayFactors.Alcohol)]
    [InlineData("Ohne Stress und Wein und kein Kopfweh", DayFactors.None)]
    [InlineData("Kein Stress oder Alkohol, trotzdem Kopfweh", DayFactors.None)]
    [InlineData("Kein Stress, Wein getrunken, Kopfweh", DayFactors.Alcohol)]
    [InlineData("Weinsauce gegessen", DayFactors.None)]
    public void Factors_AreMarked(string text, DayFactors expected) => Assert.Equal(expected, Read(text).Factors);

    [Theory]
    [InlineData("")]
    [InlineData("??? !!!")]
    [InlineData("Der Himmel ist blau")]
    public void NothingUnderstood_IsSaid(string text) => Assert.True(Read(text).IsEmpty);

    [Theory]
    [InlineData("de")]
    [InlineData("en")]
    [InlineData("es")]
    public void Words_CoverEveryComplaintFactorAndMeal(string language)
    {
        var words = DiaryWords.For(language);

        Assert.Equal(DiaryEntry.ComplaintKinds.Where(k => k != Complaints.Other).Order(), words.Complaints.Keys.Order());
        Assert.Equal(DiaryEntry.FactorKinds.Order(), words.Factors.Keys.Order());
        Assert.Equal(DiaryEntry.Strengths, words.Strength.Keys.Order());
        Assert.Equal(Enum.GetValues<MealSlot>(), words.Meals.Keys.Order());
        Assert.Equal(7, words.Weekdays.Count);
        Assert.Same(words, DiaryWords.For(language));
    }

    [Fact]
    public void SameDish_GoesByItsOwnWords()
    {
        Assert.True(SentenceFoods.SameDish("die Shakshuka von gestern", "Schnelle Shakshuka mit Feta"));
        Assert.False(SentenceFoods.SameDish("Pizza mit Feta", "Shakshuka mit Lauch"));
    }

    /// <summary>A complaint read as a good day would make its meals count as tolerated.</summary>
    [Theory]
    [InlineData("de", "Das Bauchweh geht nicht weg", Complaints.Stomach)]
    [InlineData("de", "Bauchweh ist nicht weg", Complaints.Stomach)]
    [InlineData("de", "Bauchweh auf dem Weg zur Arbeit", Complaints.Stomach)]
    [InlineData("de", "Müde, Bauchweh ist weg", Complaints.Tired)]
    [InlineData("de", "Kein Bauchweh, müde", Complaints.Tired)]
    [InlineData("de", "Kein Bauchweh, Kopfweh", Complaints.Headache)]
    [InlineData("de", "Kein Bauchweh Kopfweh", Complaints.Headache)]
    [InlineData("de", "Kein Bauchweh und müde", Complaints.Tired)]
    [InlineData("de", "Kein Kopfweh, aber mein Bauch drückt", Complaints.Stomach)]
    [InlineData("de", "Kein Bauchweh, aber Halsweh", Complaints.None)]
    [InlineData("de", "Mir geht es heute nicht wirklich gut", Complaints.None)]
    [InlineData("de", "Mir geht es seit gestern nicht mehr gut", Complaints.None)]
    [InlineData("de", "Nichts vertragen", Complaints.None)]
    [InlineData("de", "Mir war nach der Pizza richtig schlecht", Complaints.Nausea)]
    [InlineData("en", "Headache is not gone", Complaints.Headache)]
    [InlineData("en", "Headache for over an hour", Complaints.Headache)]
    [InlineData("en", "No headache, stomach ache", Complaints.Stomach)]
    [InlineData("en", "No headache but my stomach feels weird", Complaints.None)]
    [InlineData("en", "I don't feel good", Complaints.None)]
    [InlineData("en", "I'm not feeling well", Complaints.None)]
    [InlineData("en", "I wasn't well", Complaints.None)]
    [InlineData("es", "Sin dolor de cabeza pero con mucho malestar", Complaints.None)]
    [InlineData("es", "No me siento nada bien", Complaints.None)]
    [InlineData("de", "Kein starkes Bauchweh, nur leicht", Complaints.Stomach)]
    [InlineData("de", "Kein starkes Bauchweh", Complaints.Stomach)]
    [InlineData("de", "Nicht so starkes Bauchweh", Complaints.Stomach)]
    [InlineData("de", "Nicht mehr so starkes Bauchweh", Complaints.Stomach)]
    [InlineData("de", "Noch nie so starkes Bauchweh", Complaints.Stomach)]
    [InlineData("de", "Weder starkes Bauchweh noch Kopfweh", Complaints.Stomach)]
    [InlineData("de", "Weder Bauchweh noch starkes Kopfweh", Complaints.Headache)]
    [InlineData("de", "Nicht besonders müde", Complaints.Tired)]
    [InlineData("de", "Ich fühle mich schlecht", Complaints.None)]
    [InlineData("de", "Ich fühl mich elend", Complaints.None)]
    [InlineData("de", "Ich fühle mich nicht gut", Complaints.None)]
    [InlineData("de", "Kaum Bauchweh", Complaints.Stomach)]
    [InlineData("en", "No bad headache", Complaints.Headache)]
    [InlineData("en", "Not that tired", Complaints.Tired)]
    [InlineData("es", "No me duele mucho la cabeza", Complaints.Headache)]
    [InlineData("es", "No tengo dolor de cabeza fuerte", Complaints.Headache)]
    [InlineData("de", "Heute ohne grosse Beschwerden", Complaints.None)]
    [InlineData("es", "No me siento muy bien", Complaints.None)]
    [InlineData("de", "Heute nicht ohne Bauchweh", Complaints.Stomach)]
    [InlineData("de", "Nicht ganz ohne Beschwerden", Complaints.None)]
    [InlineData("de", "Der ganze Tag war nicht ohne Beschwerden", Complaints.None)]
    [InlineData("de", "Es ging nicht ohne Übelkeit", Complaints.Nausea)]
    [InlineData("de", "Käse nie ohne Bauchweh", Complaints.Stomach)]
    [InlineData("de", "Ich war nie ohne Schmerzen", Complaints.None)]
    [InlineData("de", "Nichts ohne Bauchweh vertragen", Complaints.Stomach)]
    [InlineData("de", "Kein Tag ohne Bauchweh", Complaints.Stomach)]
    [InlineData("de", "Nöd ohni Buuchweh", Complaints.Stomach)]
    [InlineData("de", "Nid ohni Buuchweh gsi", Complaints.Stomach)]
    [InlineData("en", "Not without pain", Complaints.None)]
    [InlineData("en", "Wasn't without pain", Complaints.None)]
    [InlineData("en", "I was not without a headache", Complaints.Headache)]
    [InlineData("es", "No sin molestias", Complaints.None)]
    [InlineData("es", "Nunca sin dolor de cabeza", Complaints.Headache)]
    [InlineData("de", "Noch nie war mir vom Schwindel so schlecht", Complaints.Nausea | Complaints.Heart)]
    [InlineData("de", "Nie ist mir bei Migräne schlecht", Complaints.Headache)]
    [InlineData("es", "No me duele por los gases la barriga", Complaints.Bloating)]
    [InlineData("es", "No me duele con la diarrea la barriga", Complaints.Stomach)]
    [InlineData("en", "No stomach cramps or hurt", Complaints.Stomach)]
    [InlineData("de", "Heute nicht wenig Kopfweh", Complaints.Headache)]
    [InlineData("de", "Nicht wenig Bauchweh nach Käse", Complaints.Stomach)]
    [InlineData("de", "War nicht wenig müde", Complaints.Tired)]
    [InlineData("de", "Nicht wenig gebläht", Complaints.Bloating)]
    [InlineData("de", "Nid wenig Buuchweh", Complaints.Stomach)]
    [InlineData("de", "Nid wenig müed", Complaints.Tired)]
    [InlineData("de", "Kein leichtes Bauchweh", Complaints.Stomach)]
    [InlineData("de", "Nicht schwaches Bauchweh", Complaints.Stomach)]
    [InlineData("de", "Nicht etwas Bauchweh", Complaints.Stomach)]
    [InlineData("en", "No slight headache", Complaints.Headache)]
    [InlineData("en", "No little headache", Complaints.Headache)]
    [InlineData("en", "Not little pain", Complaints.None)]
    [InlineData("en", "Not slightly tired", Complaints.Tired)]
    [InlineData("es", "No poco dolor de cabeza", Complaints.Headache)]
    [InlineData("es", "Nada leve dolor", Complaints.None)]
    [InlineData("de", "Kein Bauchweh, leichtes Kopfweh oder Schwindel", Complaints.Headache | Complaints.Heart)]
    [InlineData("de", "Weder gegessen noch geschlafen und noch müde", Complaints.Tired)]
    [InlineData("de", "Weder Wein noch Bier und noch Bauchweh", Complaints.Stomach)]
    [InlineData("de", "Kein Bauchweh, noch müde", Complaints.Tired)]
    [InlineData("de", "Kein Bauchweh noch müde", Complaints.Tired)]
    [InlineData("de", "Kein Bauchweh, bin noch müde", Complaints.Tired)]
    [InlineData("de", "Kein Bauchweh, mir ist noch übel", Complaints.Nausea)]
    [InlineData("de", "Heute kein Kopfweh, noch schlapp", Complaints.Tired)]
    [InlineData("de", "Nicht müde, noch Bauchweh", Complaints.Stomach)]
    [InlineData("de", "Kein Ausschlag, noch Juckreiz", Complaints.Skin)]
    [InlineData("de", "Kei Buuchweh, noch müed", Complaints.Tired)]
    [InlineData("de", "Kein Bauchweh, kein Kopfweh, noch müde", Complaints.Tired)]
    [InlineData("de", "Alles gut, kein Bauchweh, noch müde", Complaints.Tired)]
    [InlineData("de", "Käse gegessen, kein Bauchweh, noch müde", Complaints.Tired)]
    [InlineData("de", "Gestern kein Bauchweh, noch müde", Complaints.Tired)]
    [InlineData("de", "Kein Bauchweh. Noch müde", Complaints.Tired)]
    [InlineData("de", "Weder Bauchweh noch Kopfweh. Noch müde.", Complaints.Tired)]
    [InlineData("de", "Weder Bauchweh noch Kopfweh, noch müde", Complaints.Tired)]
    [InlineData("de", "Kein Bauchweh. Kopfweh oder Migräne", Complaints.Headache)]
    [InlineData("de", "Kein Bauchweh; Kopfweh oder Schwindel", Complaints.Headache | Complaints.Heart)]
    [InlineData("de", "Kein Bauchweh: Kopfweh oder Schwindel", Complaints.Headache | Complaints.Heart)]
    [InlineData("de", "Kein Kopfweh, bin müde oder schlapp", Complaints.Tired)]
    [InlineData("de", "Kein Kopfweh, müde oder schlapp", Complaints.Tired)]
    [InlineData("de", "Kein Bauchweh, hatte Kopfweh oder Migräne", Complaints.Headache)]
    [InlineData("de", "Kein Bauchweh, mir ist übel oder schwindlig", Complaints.Nausea | Complaints.Heart)]
    [InlineData("de", "Kein Kopfweh, auch müde oder schlapp", Complaints.Tired)]
    [InlineData("de", "Kei Buuchweh, bi müed oder schlapp", Complaints.Tired)]
    [InlineData("en", "No headache. Tired or dizzy", Complaints.Tired | Complaints.Heart)]
    [InlineData("en", "No headache, tired or dizzy", Complaints.Tired | Complaints.Heart)]
    [InlineData("en", "No headache, was tired or exhausted", Complaints.Tired)]
    [InlineData("en", "No headache, felt bloated or gassy", Complaints.Bloating)]
    [InlineData("en", "No headache, had stomach ache or cramps", Complaints.Stomach)]
    [InlineData("es", "Sin dolor de cabeza. Náuseas o mareos", Complaints.Nausea | Complaints.Heart)]
    [InlineData("es", "No me duele la cabeza, tengo náuseas o mareo", Complaints.Nausea | Complaints.Heart)]
    [InlineData("es", "Sin dolor de cabeza, tuve náuseas o mareos", Complaints.Nausea | Complaints.Heart)]
    [InlineData("es", "No tengo dolor de cabeza, me siento cansado o mareado", Complaints.Tired | Complaints.Heart)]
    [InlineData("de", "Weder Bauchweh, noch müde", Complaints.Tired)]
    [InlineData("de", "Weder Bauchweh, Kopfweh, noch müde", Complaints.Tired)]
    public void Complaint_IsNeverAGoodDay(string language, string text, Complaints expected)
    {
        var reading = Read(text, language);

        Assert.Equal((expected, true, false), (reading.Complaints, reading.HasComplaint, reading.Good));
    }

    /// <summary>"Nicht wenig" is a lot, whatever the words: only "kein bisschen" denies.</summary>
    [Theory]
    [InlineData("de", "Bauchweh")]
    [InlineData("en", "headache")]
    [InlineData("es", "dolor de cabeza")]
    public void NegationBeforeASmallStrength_NeverDeniesTheComplaint(string language, string complaint)
    {
        var words = DiaryWords.For(language);
        var texts = words.No.SelectMany(no => words.Strength[1].Except(words.Least).Select(weak => $"{no} {weak} {complaint}")).ToList();

        Assert.NotEmpty(texts);
        Assert.All(texts, text =>
        {
            var reading = Read(text, language);
            Assert.True(reading is { HasComplaint: true, Good: false }, text);
        });
    }

    /// <summary>Only a plain list goes on with a negation: another word or mark starts a new statement.</summary>
    [Theory]
    [InlineData("de", "Kein Bauchweh", "Kopfweh oder Schwindel")]
    [InlineData("en", "No stomach ache", "headache or nausea")]
    [InlineData("es", "Sin dolor de cabeza", "náuseas o mareo")]
    public void NewStatement_IsNeverDeniedByTheOneBefore(string language, string denied, string felt)
    {
        var words = DiaryWords.For(language);
        List<string> texts =
        [
            .. words.Between.Concat(words.Degree).Concat(words.Still).Except(words.No).Select(word => $"{denied}, {word} {felt}"),
            .. NewStatements.Select(mark => $"{denied}{mark} {felt}"),
        ];

        Assert.All(texts, text =>
        {
            var reading = Read(text, language);
            Assert.True(reading is { HasComplaint: true, Good: false }, text);
        });
    }

    /// <summary>Neither ticked as a complaint nor as a good day: the sheet asks.</summary>
    [Theory]
    [InlineData("de", "Mir ist nicht schlecht")]
    [InlineData("de", "Das Bauchweh ist weg")]
    [InlineData("de", "Alles andere als gut")]
    [InlineData("de", "Es geht mir nicht schlecht, aber der Bauch rumort")]
    [InlineData("de", "Kein Kopfweh, aber irgendwie komisch")]
    [InlineData("de", "Kein Kopfweh, nach der Pizza komisch gefühlt")]
    [InlineData("de", "Kein Bauchweh, aber nach der Pizza unruhig")]
    [InlineData("de", "Alles gut bis zum Mittagessen")]
    [InlineData("de", "Bis zum Abendessen alles gut")]
    [InlineData("de", "Mir ging es gut bis zum Znacht")]
    [InlineData("de", "Alles gut, bis ich Käse ass")]
    [InlineData("de", "Käsebrot kaum vertragen")]
    [InlineData("de", "Raclette kaum vertragen")]
    [InlineData("de", "Käsebrot halbwegs vertragen")]
    [InlineData("de", "Käsebrot komisch vertragen")]
    [InlineData("de", "Käsebrot unruhig vertragen")]
    [InlineData("de", "Etwas vertragen")]
    [InlineData("de", "Vor dem Abendessen alles gut")]
    [InlineData("de", "Zum Abendessen alles gut, unruhig")]
    [InlineData("de", "Jetzt wieder alles gut")]
    [InlineData("de", "Kein Bauchweh bis zum Abendessen")]
    [InlineData("en", "I felt good until dinner")]
    [InlineData("en", "Cheese barely tolerated")]
    [InlineData("en", "Felt fine before dinner")]
    [InlineData("es", "Todo bien hasta la cena")]
    [InlineData("es", "Hasta la cena todo bien")]
    [InlineData("es", "Antes de la cena todo bien")]
    [InlineData("de", "Alles gut ausser am Abend")]
    [InlineData("de", "Kein Bauchweh, gestern schon")]
    [InlineData("de", "Heute kein Kopfweh, gestern starkes")]
    [InlineData("de", "Kein Bauchweh, aber gut war es nicht")]
    [InlineData("de", "Seit zwei Stunden alles gut")]
    [InlineData("de", "Seit dem Mittagessen alles gut")]
    [InlineData("de", "Kein Bauchweh nach dem Raclette")]
    [InlineData("de", "Hatte kein Kopfweh mehr")]
    [InlineData("de", "Zum Mittagessen Raclette, alles gut")]
    [InlineData("de", "Heute kein Bauchweh, aber gestern")]
    [InlineData("de", "Heute kein Bauchweh, dafür gestern")]
    [InlineData("de", "Heute alles gut, aber gestern Abend")]
    [InlineData("en", "No headache today, but yesterday")]
    [InlineData("es", "Hoy no me duele la cabeza, pero ayer")]
    [InlineData("de", "Alles gut, aber am Morgen")]
    [InlineData("de", "Kein Kopfweh, aber nach dem Abendessen")]
    [InlineData("de", "Heute Morgen alles gut")]
    [InlineData("de", "Mir ging es am Morgen noch gut")]
    [InlineData("de", "Am Morgen alles gut, am Abend")]
    [InlineData("de", "Heute Nachmittag kein Bauchweh")]
    [InlineData("en", "Felt fine this morning")]
    [InlineData("en", "No headache this morning")]
    [InlineData("de", "Um 8 alles gut")]
    [InlineData("en", "Felt good for an hour")]
    [InlineData("de", "Nach einer Stunde kein Bauchweh mehr")]
    [InlineData("de", "Um 15 Uhr kein Bauchweh mehr")]
    [InlineData("de", "Nach Ibuprofen kein Kopfweh mehr")]
    [InlineData("es", "Después de una hora ya no me duele la cabeza")]
    [InlineData("en", "No more headache after an hour")]
    [InlineData("de", "Alles gut heute, gestern weniger")]
    [InlineData("de", "Alles gut?")]
    [InlineData("de", "Hoffentlich alles gut")]
    [InlineData("de", "Vielleicht alles gut")]
    [InlineData("de", "Eine Stunde alles gut")]
    [InlineData("de", "Den halben Tag alles gut")]
    [InlineData("de", "Nach dem Zahnarzt alles gut")]
    [InlineData("de", "Nach dem Training kein Bauchweh")]
    [InlineData("de", "Nach dem Aperol alles gut")]
    [InlineData("de", "Danach alles gut")]
    [InlineData("de", "Später alles gut")]
    [InlineData("de", "Zuerst kein Bauchweh dann Pizza")]
    [InlineData("de", "Kein Bauchweh dank Paracetamol")]
    [InlineData("de", "Paracetamol genommen alles gut")]
    [InlineData("de", "Fieber, alles gut")]
    [InlineData("de", "Noch kein Bauchweh")]
    [InlineData("de", "Bisher kein Bauchweh")]
    [InlineData("de", "Bis jetzt alles gut")]
    [InlineData("de", "Jetzt alles gut")]
    [InlineData("de", "Heute Nacht kein Bauchweh")]
    [InlineData("de", "Abends alles gut")]
    [InlineData("de", "Zum Frühstück alles gut")]
    [InlineData("de", "Beim Mittagessen kein Bauchweh")]
    [InlineData("de", "Nach dem Essen alles gut")]
    [InlineData("de", "Letzte Woche alles gut")]
    [InlineData("de", "Heute und gestern alles gut")]
    [InlineData("de", "Am Morgen nach Käsebrot alles gut")]
    [InlineData("de", "Am Morgen nach dem Käsebrot und Tomaten alles gut")]
    [InlineData("de", "Zum Mittagessen Kopfdruck, alles gut")]
    [InlineData("de", "Alles gut mit Kopfdruck")]
    [InlineData("de", "Alles gut Druck im Kopf")]
    [InlineData("de", "Morgen alles gut")]
    [InlineData("de", "Mittwochabend alles gut")]
    [InlineData("de", "Gestern nicht, heute kein Bauchweh")]
    [InlineData("de", "Alles gut wenn ich nichts esse")]
    [InlineData("de", "Mir ging es gut, der Pizza sei Dank nicht")]
    [InlineData("de", "Hüt am Morge kei Buchweh")]
    [InlineData("de", "Kein Bauchweh im Vergleich zu gestern")]
    [InlineData("de", "Super Stress")]
    [InlineData("de", "Käse nicht gegessen, alles gut")]
    [InlineData("de", "Kein Käse, alles gut")]
    [InlineData("en", "All good so far")]
    [InlineData("en", "All good until 8")]
    [InlineData("en", "Everything was fine at noon")]
    [InlineData("en", "Felt great after the pill")]
    [InlineData("en", "I would feel good")]
    [InlineData("en", "No headache anymore")]
    [InlineData("en", "No headache for an hour")]
    [InlineData("en", "Felt fine after dinner")]
    [InlineData("en", "Felt good at first")]
    [InlineData("en", "Fine yesterday, today")]
    [InlineData("es", "Todo bien por la mañana")]
    [InlineData("es", "Esta tarde todo bien")]
    [InlineData("es", "Hoy todo bien, ayer")]
    [InlineData("es", "Todo bien a las 8")]
    [InlineData("es", "Ya no me duele la cabeza")]
    [InlineData("es", "Por ahora todo bien")]
    [InlineData("es", "Todo bien después de cenar")]
    [InlineData("de", "Nie kein Bauchweh")]
    [InlineData("de", "Heute nicht keine Beschwerden")]
    [InlineData("de", "Ohne Bauchweh war es nicht")]
    [InlineData("de", "Es war nicht so, dass ich ohne Bauchweh war")]
    [InlineData("de", "Mir ist weder schlecht noch schwindlig")]
    [InlineData("de", "Ohne Alkohol kein Kopfweh")]
    [InlineData("de", "Ohne Stress keine Beschwerden")]
    [InlineData("de", "Ohne Brot kein Bauchweh")]
    [InlineData("en", "Never no headache")]
    [InlineData("en", "I feel neither sick nor dizzy")]
    [InlineData("es", "Sin queso no me duele la barriga")]
    [InlineData("de", "Nie Wein und Bier ohne Kopfweh")]
    [InlineData("de", "Kein Wein und Bier ohne Kopfweh")]
    [InlineData("de", "Nie Wein, Bier und Schnaps ohne Kopfweh")]
    [InlineData("de", "Nie Alkohol und Stress ohne Kopfweh")]
    [InlineData("de", "Ohne Wein und Bier kein Kopfweh")]
    [InlineData("en", "Never wine and beer without a headache")]
    [InlineData("es", "Nunca vino y cerveza sin dolor de cabeza")]
    [InlineData("de", "Alles gut 🤢")]
    [InlineData("de", "Kein Kopfweh, 🤢")]
    [InlineData("de", "Alles gut :(")]
    [InlineData("en", "All good 😵‍💫")]
    public void Doubt_TicksNothing(string language, string text)
    {
        var reading = Read(text, language);

        Assert.Equal((false, false), (reading.HasComplaint, reading.Good));
    }

    [Theory]
    [InlineData("de", "Weder Bauchweh noch Kopfweh")]
    [InlineData("de", "Kein Bauchweh, Kopfweh oder Schwindel")]
    [InlineData("de", "Weder Bauchweh, noch Kopfweh")]
    [InlineData("de", "Weder Bauchweh, Kopfweh noch Schwindel")]
    [InlineData("de", "Heute weder Bauchweh, Kopfweh noch Übelkeit gehabt")]
    [InlineData("de", "Weder müde, schlapp noch schwindlig")]
    [InlineData("en", "Neither headache, nausea nor cramps")]
    [InlineData("de", "Alles gut 😊")]
    [InlineData("de", "Alles gut 👍🏼")]
    [InlineData("de", "Alles gut :)")]
    [InlineData("de", "Kein Bauchweh oder irgendwelche Krämpfe")]
    [InlineData("de", "Nicht müde, schlapp oder schwindlig")]
    [InlineData("en", "No headache, nausea or cramps")]
    [InlineData("en", "No headache or any nausea")]
    [InlineData("es", "No tengo dolor, náuseas o mareo")]
    [InlineData("es", "No estoy cansado, mareado o hinchado")]
    [InlineData("de", "Mir geht es heute sehr gut")]
    [InlineData("de", "Alles gut nach der Tomatensuppe")]
    [InlineData("de", "Heute kein Alkohol und alles gut")]
    [InlineData("en", "I feel really good today")]
    [InlineData("en", "No headache or nausea")]
    [InlineData("en", "I don't have a headache")]
    [InlineData("es", "No tengo náuseas ni dolor de cabeza")]
    [InlineData("es", "Hoy estoy muy bien")]
    [InlineData("de", "Ich fühle mich gut")]
    [InlineData("de", "Heute fühle ich mich richtig gut")]
    [InlineData("de", "Kein bisschen Bauchweh")]
    [InlineData("de", "Leichtes Abendessen, alles gut")]
    [InlineData("de", "Ein bisschen Wein und alles gut")]
    [InlineData("de", "Raclette gegessen, alles gut")]
    [InlineData("de", "Käsebrot sehr gut vertragen")]
    [InlineData("en", "I'm not really tired")]
    [InlineData("de", "Heute kein Bauchweh gehabt")]
    [InlineData("de", "Halbes Käsebrot gegessen, alles gut")]
    [InlineData("de", "Mir gehts gut")]
    [InlineData("en", "Joghurt went down well")]
    [InlineData("de", "Heute alles gut")]
    [InlineData("de", "Den ganzen Tag alles gut")]
    [InlineData("de", "Heute den ganzen Tag kein Bauchweh")]
    [InlineData("de", "Pizza um 12 gegessen, alles gut")]
    [InlineData("de", "Um 12 Pizza gegessen alles gut")]
    [InlineData("de", "Um 12 Käsebrot gegessen und alles gut")]
    [InlineData("de", "Am Morgen Käsebrot und alles gut")]
    [InlineData("de", "Heute Morgen Käsebrot, alles gut")]
    [InlineData("de", "Abendessen gut vertragen")]
    [InlineData("de", "Znacht guet vertreit")]
    [InlineData("de", "Kein Bauchweh, kein Kopfweh")]
    [InlineData("de", "Weder müde noch Bauchweh")]
    [InlineData("de", "Zwei Stück Pizza gegessen, alles gut")]
    [InlineData("de", "Zwei Gläser Wein, alles gut")]
    [InlineData("de", "Mittwoch alles gut")]
    [InlineData("de", "Am 5.12. alles gut")]
    [InlineData("de", "Mir geht es sehr gut")]
    [InlineData("de", "Heute super")]
    [InlineData("de", "Zum Glück kein Bauchweh")]
    [InlineData("de", "Heute keine Beschwerden gehabt")]
    [InlineData("de", "Hüt kei Buchweh")]
    [InlineData("de", "Gestern Abend Pizza gegessen, heute alles gut")]
    [InlineData("de", "Raclette gegessen und keine Beschwerden")]
    [InlineData("en", "All good today")]
    [InlineData("en", "Ate pizza at 12, felt fine")]
    [InlineData("en", "No symptoms today")]
    [InlineData("en", "I feel great")]
    [InlineData("en", "Fine")]
    [InlineData("en", "Joghurt tolerated")]
    [InlineData("es", "Todo bien hoy")]
    [InlineData("es", "Hoy no tengo molestias")]
    [InlineData("es", "Me encuentro muy bien")]
    [InlineData("es", "Todo el día bien")]
    [InlineData("de", "Kein Bauchweh kein Durchfall")]
    [InlineData("de", "Heute ohne Alkohol und ohne Bauchweh")]
    [InlineData("en", "Neither headache nor nausea")]
    [InlineData("es", "No tengo ningún dolor")]
    [InlineData("es", "No tengo nada de dolor")]
    [InlineData("de", "Kein Alkohol und kein Kopfweh")]
    [InlineData("de", "Ohne Kopfweh und ohne Bauchweh")]
    [InlineData("de", "Kei bitzeli müed")]
    public void ClearSentences_AreAGoodDay(string language, string text) => Assert.True(Read(text, language).Good);

    [Theory]
    [InlineData("Kopfweh, aber nicht stark", 1)]
    [InlineData("Kopfweh, nicht so schlimm", 1)]
    [InlineData("Kein starkes Kopfweh, aber müde", 1)]
    [InlineData("Kein leichtes Kopfweh, aber müde", 2)]
    [InlineData("Kein starkes Bauchweh, nur leicht", 1)]
    [InlineData("Kopfweh, nicht sehr stark", 1)]
    [InlineData("Nicht so müde", 1)]
    [InlineData("Noch nie so starkes Bauchweh", 3)]
    [InlineData("Bauchweh, nicht nur leicht", 2)]
    [InlineData("Mir war nach der Pizza richtig schlecht", 3)]
    [InlineData("Mir geht es nicht sehr gut", 1)]
    [InlineData("Nicht wenig Bauchweh", 2)]
    [InlineData("Kein leichtes Kopfweh", 2)]
    public void Strength_CanBeDenied(string text, int expected) => Assert.Equal(expected, Read(text).Strength);

    /// <summary>The meal has a time of its own although only "nach dem Abendessen" names it.</summary>
    [Theory]
    [InlineData("Bauchweh nach dem Abendessen", 21.5, "11 19:00", "11 20:00")]
    [InlineData("Bauchweh nach dem Abendessen", 7, "10 19:00", "10 20:00")]
    [InlineData("Heute Morgen Kopfweh nach dem Abendessen", 9, "10 19:00", "11 08:00")]
    [InlineData("Bauchweh nach dem Mittagessen", 21.5, "11 12:30", "11 13:30")]
    [InlineData("Gestern Bauchweh nach dem Abendessen", 21.5, "10 19:00", "10 20:00")]
    public void NamedMeal_ComesBeforeItsComplaint(string text, double hour, string meal, string complaint)
    {
        var reading = Read(text, now: Evening.Date.AddHours(hour));

        Assert.Equal((meal, complaint), (At(reading.MealAt), At(reading.ComplaintAt)));
    }

    [Theory]
    [InlineData("de", "Käsebrot um 12, um 15 Uhr Bauchweh", "11 12:00", "11 15:00")]
    [InlineData("de", "Käsebrot um 12 um 15 Uhr Bauchweh", "11 12:00", "11 15:00")]
    [InlineData("de", "Bauchweh um 15 Uhr, Käsebrot um 12", "11 12:00", "11 15:00")]
    [InlineData("de", "Um 15 Uhr Bauchweh, um 12 Pizza gegessen", "11 12:00", "11 15:00")]
    [InlineData("en", "Ate pizza two hours ago, now headache", "11 19:30", "11 21:30")]
    [InlineData("en", "Ate pizza two hours ago now headache", "11 19:30", "11 21:30")]
    [InlineData("de", "Zum Frühstück um 7 Uhr Müsli, jetzt Bauchweh", "11 07:00", "11 21:30")]
    [InlineData("de", "Gestern zum Abendessen um 7 Pizza, heute Morgen Kopfweh", "10 19:00", "11 08:00")]
    public void TwoTimes_EachGoToTheirSide(string language, string text, string meal, string complaint)
    {
        var reading = Read(text, language);

        Assert.Equal((meal, complaint), (At(reading.MealAt), At(reading.ComplaintAt)));
    }

    [Theory]
    [InlineData("de", "Um halb eins Bauchweh", 21.5, "11 12:30")]
    [InlineData("de", "Bauchweh nach dem Essen von gestern Abend", 21.5, "10 20:00")]
    [InlineData("de", "Um 9 Uhr abends Bauchweh", 7, "10 21:00")]
    [InlineData("de", "Gestern Nacht Bauchweh", 9, "10 23:00")]
    [InlineData("de", "Seit 2,5 Stunden Bauchweh", 21.5, "11 19:00")]
    [InlineData("de", "Um ein Uhr Bauchweh", 21.5, "11 13:00")]
    [InlineData("de", "Vor 99999999 Stunden Bauchweh", 21.5, "11 21:30")]
    [InlineData("de", "Vor 99999999999999999999999999 Minuten Bauchweh", 21.5, "11 21:30")]
    [InlineData("de", "Sitzung um 12, um 15 Uhr Bauchweh", 21.5, "11 15:00")]
    [InlineData("de", "Gestern Bauchweh, heute alles gut", 21.5, "10 12:00")]
    [InlineData("de", "Heute alles gut, gestern Abend Bauchweh", 21.5, "10 20:00")]
    [InlineData("de", "Gestern Bauchweh und heute alles gut", 21.5, "10 12:00")]
    [InlineData("de", "Gestern Bauchweh, heute wieder fit", 21.5, "10 12:00")]
    [InlineData("de", "Gestern Käsebrot gegessen, danach Bauchweh, heute alles gut", 21.5, "10 13:00")]
    [InlineData("de", "Gestern kein Kopfweh, aber Bauchweh", 21.5, "10 12:00")]
    [InlineData("de", "Vor zwei Tagen Bauchweh", 21.5, "09 12:00")]
    [InlineData("de", "Vor 3 Tagen am Abend Bauchweh", 21.5, "08 20:00")]
    [InlineData("de", "Vor einer Woche Bauchweh", 21.5, "04 12:00")]
    [InlineData("de", "Letzten Freitag Bauchweh", 21.5, "04 12:00")]
    [InlineData("de", "Letzten Mittwoch Bauchweh", 21.5, "09 12:00")]
    [InlineData("en", "Headache the day before yesterday", 21.5, "09 12:00")]
    [InlineData("de", "Am 5.12. Bauchweh", 21.5, "05 12:00")]
    [InlineData("de", "Bauchweh am 5.12.", 21.5, "05 12:00")]
    [InlineData("de", "Am 5.12.2026 Bauchweh", 21.5, "05 12:00")]
    [InlineData("de", "Um 5.12 Bauchweh", 21.5, "11 17:12")]
    [InlineData("de", "Bauchweh um 5.12.", 21.5, "11 17:12")]
    [InlineData("de", "Am 5. Bauchweh", 21.5, "05 12:00")]
    [InlineData("de", "Am 5. Dezember am Abend Bauchweh", 21.5, "05 20:00")]
    [InlineData("de", "Am 31.2. Bauchweh", 21.5, "11 21:30")]
    [InlineData("en", "Headache on December 5th", 21.5, "05 12:00")]
    [InlineData("en", "Headache on the 5th of December", 21.5, "05 12:00")]
    [InlineData("en", "I may have a headache", 21.5, "11 21:30")]
    [InlineData("es", "El 5 de diciembre migraña", 21.5, "05 12:00")]
    [InlineData("de", "Mittwochabend Kopfweh", 21.5, "09 20:00")]
    [InlineData("de", "Letzten Freitagabend Bauchweh", 21.5, "04 20:00")]
    [InlineData("de", "Bauchweh um 12:\u0663\u0660", 21.5, "11 12:00")]
    [InlineData("en", "Headache two days ago", 21.5, "09 12:00")]
    [InlineData("en", "Headache last Friday", 21.5, "04 12:00")]
    [InlineData("es", "Migraña hace dos días", 21.5, "09 12:00")]
    [InlineData("es", "Migraña el viernes pasado", 21.5, "04 12:00")]
    [InlineData("en", "Headache at a party", 21.5, "11 21:30")]
    [InlineData("es", "Migraña a la una", 21.5, "11 13:00")]
    [InlineData("en", "Headache at 3 p.m.", 21.5, "11 15:00")]
    public void ComplaintTime_OddOnes(string language, string text, double hour, string expected) =>
        Assert.Equal(expected, At(Read(text, language, Evening.Date.AddHours(hour)).ComplaintAt));

    [Theory]
    [InlineData("de", "Mir war nach der Pizza richtig schlecht", "Pizza")]
    [InlineData("es", "Dolor de barriga después de la paella", "paella")]
    [InlineData("de", "Buuchweh nach em Raclette", "Raclette")]
    [InlineData("de", "Die Tomatensuppe habe ich überhaupt nicht vertragen", "Tomatensuppe")]
    [InlineData("de", "Habe Käse gar nicht gut vertragen", "Käse")]
    [InlineData("de", "Alles gut, bis ich Käse ass", "Käse")]
    [InlineData("de", "Alles gut bis zum Mittagessen", null)]
    [InlineData("en", "I felt good until dinner", null)]
    [InlineData("es", "Todo bien hasta la cena", null)]
    [InlineData("es", "No me ha sentado bien la cena", null)]
    public void Food_SurvivesTheWordsAroundIt(string language, string text, string? food) => Assert.Equal(food, Read(text, language).Food);

    /// <summary>"Seit gestern" is about today; the day it started may have been a bad one.</summary>
    [Theory]
    [InlineData("de", "Seit gestern alles gut", "11 21:30")]
    [InlineData("de", "Seit zwei Tagen kein Bauchweh", "11 21:30")]
    [InlineData("en", "No headache for two days", "11 21:30")]
    [InlineData("es", "Hace dos días que no tengo dolor de cabeza", "11 21:30")]
    [InlineData("de", "Gestern alles gut", "10 12:00")]
    [InlineData("de", "Vor zwei Tagen alles gut", "09 12:00")]
    public void GoodDay_IsTheOneTheSentenceMeans(string language, string text, string expected)
    {
        var reading = Read(text, language);

        Assert.Equal((true, expected), (reading.Good, At(reading.ComplaintAt)));
    }

    [Fact]
    public void DaysLater_PlaceTheMeal()
    {
        var reading = Read("Zwei Tage nach dem Käsebrot Ausschlag");

        Assert.Equal(("Käsebrot", "09 21:30", "11 21:30"), (reading.Food, At(reading.MealAt), At(reading.ComplaintAt)));
    }

    [Fact]
    public void MealWords_AreEatingToo()
    {
        Assert.True(Read("Gefrühstückt wie geplant").Ate);
        Assert.True(Read("He cenado", "es").Ate);
        Assert.Equal(DayFactors.None, Read("In der Regel Kopfweh nach Käse").Factors);
        Assert.Equal(DayFactors.Period, Read("Kopfweh, meine Regel ist da").Factors);
    }

    /// <summary>Left open, but the sheet offers "Ohne Beschwerden" unticked.</summary>
    [Fact]
    public void Doubt_StillOffersTheGoodDay()
    {
        Assert.True(Read("Heute Morgen alles gut").MaybeGood);
        Assert.False(Read("Alles gut").MaybeGood);
        Assert.False(Read("Alles gut, nur Kopfweh").MaybeGood);
        Assert.False(Read("Das Bauchweh ist weg").MaybeGood);
    }

    [Theory]
    [InlineData("de", "Ich habe die Tomatensuppe nicht gegessen, trotzdem Bauchweh", null)]
    [InlineData("de", "Tomatensuppe nicht gegessen, Käsebrot gegessen, Bauchweh", "Käsebrot")]
    [InlineData("en", "I didn't eat Joghurt, headache", null)]
    [InlineData("en", "I didn't eat much Joghurt, headache", "Joghurt")]
    [InlineData("de", "Montagabend Pizza gegessen", "Pizza")]
    public void Food_ThatWasNotEaten_IsLeftOut(string language, string text, string? food) => Assert.Equal(food, Read(text, language).Food);

    [Theory]
    [InlineData("en", "Cheese was not tolerated")]
    [InlineData("de", "Pizza ist mir nicht bekommen")]
    [InlineData("de", "Der Käse bekam mir nicht")]
    public void NotTolerated_IsAComplaint(string language, string text) => Assert.True(Read(text, language).Unwell);

    [Fact]
    public void DeniedStrength_BehindTheComplaint_IsMild() => Assert.Equal(1, Read("Sin dolor fuerte", "es").Strength);

    /// <summary>Whatever stands beside or inside something else: a sentence never breaks the page.</summary>
    [Theory]
    [InlineData("de")]
    [InlineData("en")]
    [InlineData("es")]
    public void AnyWordsInAnyOrder_AreRead(string language)
    {
        var words = DiaryWords.For(language);
        string[] pool =
        [
            .. words.Complaints.Values.Concat(words.Strength.Values).Concat(words.Factors.Values).Concat(words.Meals.Values).Concat(words.Days.Values).SelectMany(w => w),
            .. words.Unwell, .. words.Good, .. words.No, .. words.No, .. words.Or, .. words.Between, .. words.But, .. words.Over, .. words.After, .. words.Ate, .. words.At, .. words.Ago,
            "Käse", "8", "5.12.", ",",
        ];
        var seed = 1163u;
        string Next()
        {
            seed = unchecked((seed * 1664525) + 1013904223);
            return pool[(int)((seed >> 8) % (uint)pool.Length)].Replace("*", "", StringComparison.Ordinal);
        }

        for (var i = 0; i < 1500; i++)
        {
            var text = string.Join(' ', Enumerable.Range(0, 7).Select(_ => Next().Replace("..", Next(), StringComparison.Ordinal)));
            var error = Record.Exception(() => Read(text, language));

            Assert.True(error is null, $"{text}: {error}");
        }
    }

    /// <summary>A word that limits or doubts would tick a good day the person never had.</summary>
    [Theory]
    [InlineData("de")]
    [InlineData("en")]
    [InlineData("es")]
    public void PlainWords_NeverLimitAnything(string language)
    {
        var words = DiaryWords.For(language);

        Assert.Empty(words.Plain.Intersect([.. words.Limits, .. words.But, .. words.After, .. words.Before, .. words.Later, .. words.Now, .. words.Since, .. words.No, .. words.Or, .. words.Over]));
        Assert.Empty(words.Tolerated.Except(words.Good));
        Assert.Equal(12, words.Months.Count);
    }
}
