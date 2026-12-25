using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DAOlicious.Web.Import;

/// <summary>What was said about a person and what they changed on the review page so far.</summary>
/// <param name="PersonId">The person it is about; null = one to be added.</param>
/// <param name="Name">The name as typed.</param>
/// <param name="Text">The words, as typed.</param>
/// <param name="ForToday">Whether the new person joins "Today for" and the reader goes on at <paramref name="ReturnUrl"/>.</param>
/// <param name="ReturnUrl">Where the reader came from.</param>
/// <param name="Picks">Switches set on the review page, by setting.</param>
public sealed record PersonWords(
    string? PersonId, string? Name, string Text, bool ForToday, string? ReturnUrl, IReadOnlyDictionary<string, bool>? Picks = null);

/// <summary>A setting the ingest may answer with.</summary>
public sealed record PersonWordsChoice(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name);

/// <summary>A setting or food the ingest found.</summary>
public sealed record PersonWordsItem(
    [property: JsonPropertyName("choice")] string? Choice,
    [property: JsonPropertyName("food")] string? Food,
    [property: JsonPropertyName("traces")] bool Traces,
    [property: JsonPropertyName("sure")] bool Sure,
    [property: JsonPropertyName("quote")] string? Quote);

/// <summary>What the ingest read (<c>person.json</c>, contract in <c>person_words.py</c>).</summary>
/// <param name="Version">Contract version.</param>
/// <param name="Asked">Whether the words were read, not only a photo.</param>
/// <param name="Lines">The entries of the photographed pass.</param>
/// <param name="Items">What they mean.</param>
/// <param name="Left">Parts that name no setting.</param>
public sealed record PersonWordsAnswer(
    [property: JsonPropertyName("v")] int Version,
    [property: JsonPropertyName("asked")] bool Asked,
    [property: JsonPropertyName("lines")] IReadOnlyList<string>? Lines,
    [property: JsonPropertyName("items")] IReadOnlyList<PersonWordsItem>? Items,
    [property: JsonPropertyName("left")] IReadOnlyList<string>? Left);

/// <summary>
/// Words about a person (docs/features/person-in-own-words.md): a draft folder marked <c>kind.txt</c> =
/// <c>person</c>, so that nothing about anyone's health travels in an address. The ingest
/// (<c>daolicious_ingest.person_words</c>) deletes the photo; the folder goes when the person is saved
/// or after <see cref="PersonLifetime"/>.
/// </summary>
public sealed partial class DraftStore
{
    /// <summary>How long an unfinished description stays.</summary>
    public static readonly TimeSpan PersonLifetime = TimeSpan.FromHours(24);

    /// <summary>At most this many readings per household within a day.</summary>
    public const int MaxPersonReadsPerDay = 20;

    private const string PersonKind = "person";
    private const string PersonFile = "person-words.json";
    private const string PersonReadLog = "person-read.log";

    private static readonly JsonSerializerOptions PersonJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private sealed record PersonRequest(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("sentences")] IReadOnlyList<string> Sentences,
        [property: JsonPropertyName("choices")] IReadOnlyList<PersonWordsChoice> Choices);

    /// <summary>Creates the folder for a description; <paramref name="files"/> are the photographed pages of an allergy pass, if any.</summary>
    public async Task<string> CreatePersonAsync(PersonWords words, IReadOnlyList<DraftFile> files, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(words);
        var id = await CreateAsync(files, text: null, url: null, ct).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(FolderOf(id), "kind.txt"), PersonKind, ct).ConfigureAwait(false);
        WritePerson(id, words);
        return id;
    }

    /// <summary>The description, or null when the id names none that is still kept.</summary>
    public PersonWords? PersonOf(string? id) =>
        IsValidId(id) && ReadLine(id!, "kind.txt") == PersonKind
        && Directory.GetLastWriteTimeUtc(FolderOf(id!)) >= time.GetUtcNow().UtcDateTime - PersonLifetime
            ? ReadPlateFile<PersonWords>(id!, PersonFile)
            : null;

    /// <summary>Keeps what was changed on the review page.</summary>
    public void WritePerson(string id, PersonWords words) =>
        File.WriteAllText(Path.Combine(FolderOf(id), PersonFile), JsonSerializer.Serialize(words, PersonJson));

    /// <summary>
    /// Writes what the ingest may read: <paramref name="sentences"/> (none for a photo alone) and the
    /// settings it can choose from. False when today's readings are used up.
    /// </summary>
    public bool RequestPersonRead(string id, IReadOnlyList<string> sentences, IReadOnlyList<PersonWordsChoice> choices)
    {
        if (!CountToday(PersonReadLog, MaxPersonReadsPerDay))
        {
            return false;
        }

        File.WriteAllText(Path.Combine(FolderOf(id), "person-request.json"), JsonSerializer.Serialize(new PersonRequest(1, sentences, choices), PersonJson));
        return true;
    }

    /// <summary>What the ingest read, or null when it has not (yet).</summary>
    public PersonWordsAnswer? PersonAnswerOf(string id) =>
        ReadPlateFile<PersonWordsAnswer>(id, "person.json") is { Version: 1 } answer ? answer : null;
}
