using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>A time of day named by a word ("am Abend"), as the hour it stands for.</summary>
/// <param name="Hour">Local hour.</param>
/// <param name="Words">The words.</param>
/// <param name="Day">Days from today when the word names the day too ("last night").</param>
public sealed record DayPart(int Hour, IReadOnlyList<string> Words, int? Day = null);

/// <summary>
/// The words of one language that <see cref="DiarySentence"/> knows (<c>data/diary-words.json</c>):
/// plain data, compared without case and accents. The file explains its small pattern signs.
/// </summary>
public sealed record DiaryWords
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private static readonly ConcurrentDictionary<string, DiaryWords> Loaded = new(StringComparer.Ordinal);

    /// <summary>Words per kind of complaint.</summary>
    public required IReadOnlyDictionary<Complaints, IReadOnlyList<string>> Complaints { get; init; }

    /// <summary>Words for "something was wrong" without saying what.</summary>
    public required IReadOnlyList<string> Unwell { get; init; }

    /// <summary>Words for a day or meal without complaints.</summary>
    public required IReadOnlyList<string> Good { get; init; }

    /// <summary>Those of <see cref="Good"/> that speak of a meal ("vertragen").</summary>
    public required IReadOnlyList<string> Tolerated { get; init; }

    /// <summary>
    /// Every small word a clearly good day may hold ("mir", "ist", "den ganzen Tag"). Whatever is not in here
    /// leaves it open, so a word that limits or doubts ("noch", "nach", "mehr", "vielleicht") never belongs in it.
    /// </summary>
    public required IReadOnlyList<string> Plain { get; init; }

    /// <summary>"Und".</summary>
    public required IReadOnlyList<string> And { get; init; }

    /// <summary>Words that only mean a good day when the sentence says nothing else ("Gut").</summary>
    public required IReadOnlyList<string> GoodAlone { get; init; }

    /// <summary>Words per strength (1 to 3).</summary>
    public required IReadOnlyDictionary<int, IReadOnlyList<string>> Strength { get; init; }

    /// <summary>"So", "besonders": like a strength, a negation in front denies only the degree ("nicht so müde").</summary>
    public required IReadOnlyList<string> Degree { get; init; }

    /// <summary>"Bis", "kaum", "wieder": it was not all good, or not all the time. Never a food.</summary>
    public required IReadOnlyList<string> Limits { get; init; }

    /// <summary>Words per day mark.</summary>
    public required IReadOnlyDictionary<DayFactors, IReadOnlyList<string>> Factors { get; init; }

    /// <summary>Negations in front of a word.</summary>
    public required IReadOnlyList<string> No { get; init; }

    /// <summary>Those of <see cref="No"/> that say "without": behind another negation the complaint was there ("nie ohne Bauchweh").</summary>
    public required IReadOnlyList<string> Without { get; init; }

    /// <summary>"Bisschen": the one small strength a negation denies altogether ("kein bisschen müde").</summary>
    public required IReadOnlyList<string> Least { get; init; }

    /// <summary>"Weder": denies what follows its "noch" as well.</summary>
    public required IReadOnlyList<string> Neither { get; init; }

    /// <summary>Those of <see cref="No"/> that only repeat an earlier negation ("no tengo ningún dolor").</summary>
    public required IReadOnlyList<string> Agreeing { get; init; }

    /// <summary>"Weg", "vorbei": a complaint that is over.</summary>
    public required IReadOnlyList<string> Over { get; init; }

    /// <summary>Words that may stand between a complaint and "weg" ("ist", "wieder").</summary>
    public required IReadOnlyList<string> OverLinks { get; init; }

    /// <summary>"Aber": what follows is told apart from what came before.</summary>
    public required IReadOnlyList<string> But { get; init; }

    /// <summary>"Oder", "noch": a negation goes on to the next complaint of a list.</summary>
    public required IReadOnlyList<string> Or { get; init; }

    /// <summary>Those of <see cref="Or"/> that mean "still" unless a "weder" stands before them.</summary>
    public required IReadOnlyList<string> Still { get; init; }

    /// <summary>"Irgendwelche": may stand behind an "oder" that goes on with a negation.</summary>
    public required IReadOnlyList<string> Any { get; init; }

    /// <summary>
    /// How a complaint starts that tells how somebody is or what happened ("müde", "mir ist schlecht"), unlike one
    /// that is a name ("Kopfweh"). A list never mixes the two behind a comma.
    /// </summary>
    public required IReadOnlyList<string> States { get; init; }

    /// <summary>Words that may stand between a negation and what it negates.</summary>
    public required IReadOnlyList<string> Between { get; init; }

    /// <summary>Names of the meals.</summary>
    public required IReadOnlyDictionary<MealSlot, IReadOnlyList<string>> Meals { get; init; }

    /// <summary>"Essen": a meal without saying which.</summary>
    public required IReadOnlyList<string> Food { get; init; }

    /// <summary>"Nach".</summary>
    public required IReadOnlyList<string> After { get; init; }

    /// <summary>"Später", behind an amount of time.</summary>
    public required IReadOnlyList<string> Later { get; init; }

    /// <summary>"Vor".</summary>
    public required IReadOnlyList<string> Before { get; init; }

    /// <summary>Words that say something was eaten or drunk.</summary>
    public required IReadOnlyList<string> Ate { get; init; }

    /// <summary>"Gab", "hatte": eating only beside a food, since one has complaints as well.</summary>
    public required IReadOnlyList<string> Served { get; init; }

    /// <summary>"Jetzt".</summary>
    public required IReadOnlyList<string> Now { get; init; }

    /// <summary>Words per day, counted from today.</summary>
    public required IReadOnlyDictionary<int, IReadOnlyList<string>> Days { get; init; }

    /// <summary>Words per weekday (0 is Sunday).</summary>
    public required IReadOnlyDictionary<int, IReadOnlyList<string>> Weekdays { get; init; }

    /// <summary>Names of the months (1 is January).</summary>
    public required IReadOnlyDictionary<int, IReadOnlyList<string>> Months { get; init; }

    /// <summary>"Am", in front of a date: "am 5.12.", "am 5.".</summary>
    public required IReadOnlyList<string> DateLead { get; init; }

    /// <summary>Small words inside a date ("5th of December").</summary>
    public required IReadOnlyList<string> DateLinks { get; init; }

    /// <summary>"Letzten" beside a weekday.</summary>
    public required IReadOnlyList<string> Last { get; init; }

    /// <summary>Names of the day and the week as an amount, keyed by their days.</summary>
    public required IReadOnlyDictionary<int, IReadOnlyList<string>> DayUnits { get; init; }

    /// <summary>Times of day.</summary>
    public required IReadOnlyList<DayPart> Parts { get; init; }

    /// <summary>"Vor", "seit" in front of an amount of time.</summary>
    public required IReadOnlyList<string> Ago { get; init; }

    /// <summary>"Seit": something began then and goes on.</summary>
    public required IReadOnlyList<string> Since { get; init; }

    /// <summary>"Ago" behind an amount of time.</summary>
    public required IReadOnlyList<string> AgoBehind { get; init; }

    /// <summary>Names of the hour as an amount.</summary>
    public required IReadOnlyList<string> Hours { get; init; }

    /// <summary>Names of the minute as an amount.</summary>
    public required IReadOnlyList<string> Minutes { get; init; }

    /// <summary>"Uhr", behind a clock time.</summary>
    public required IReadOnlyList<string> Clock { get; init; }

    /// <summary>"am" of a clock time.</summary>
    public required IReadOnlyList<string> Am { get; init; }

    /// <summary>"pm" of a clock time.</summary>
    public required IReadOnlyList<string> Pm { get; init; }

    /// <summary>"Um", in front of a clock time.</summary>
    public required IReadOnlyList<string> At { get; init; }

    /// <summary>German "halb drei": half an hour before three.</summary>
    public required IReadOnlyList<string> HalfTo { get; init; }

    /// <summary>Numbers as words, keyed by their value.</summary>
    public required IReadOnlyDictionary<string, IReadOnlyList<string>> Numbers { get; init; }

    /// <summary>Words dropped at both ends of what was eaten.</summary>
    public required IReadOnlyList<string> Edge { get; init; }

    /// <summary>The words of a base language (<c>de</c>, <c>en</c>, <c>es</c>); German when there are none.</summary>
    public static DiaryWords For(string? language) => Loaded.GetOrAdd(language is "en" or "es" ? language : "de", Load);

    /// <summary>A text for comparing: upper case, no accents, "ss" for the sharp s.</summary>
    public static string Fold(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var folded = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            _ = CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark
                ? folded
                : folded.Append(c == '\u00df' ? "SS" : char.ToUpperInvariant(c).ToString());
        }

        return folded.ToString();
    }

    private static DiaryWords Load(string language)
    {
        using var stream = typeof(DiaryWords).Assembly.GetManifestResourceStream("DAOlicious.Data.diary-words.json")
            ?? throw new InvalidOperationException("diary-words.json is not embedded.");
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.GetProperty(language).Deserialize<DiaryWords>(JsonOptions)
            ?? throw new InvalidOperationException($"diary-words.json has no words for {language}.");
    }
}
