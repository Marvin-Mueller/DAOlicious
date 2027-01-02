using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DAOlicious.Data;

/// <summary>
/// The words of one language that <see cref="RecipeSentence"/> knows (<c>data/recipe-words.json</c>):
/// plain data, compared without case and accents like the diary's (<see cref="DiaryWords"/>).
/// </summary>
public sealed record RecipeWords
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private static readonly ConcurrentDictionary<string, RecipeWords> Loaded = new(StringComparer.Ordinal);

    /// <summary>"Schnell".</summary>
    public required IReadOnlyList<string> Quick { get; init; }

    /// <summary>Amounts of time in words, keyed by their minutes ("halbe Stunde").</summary>
    public required IReadOnlyDictionary<int, IReadOnlyList<string>> Durations { get; init; }

    /// <summary>Names of the minute.</summary>
    public required IReadOnlyList<string> Minutes { get; init; }

    /// <summary>Names of the hour.</summary>
    public required IReadOnlyList<string> Hours { get; init; }

    /// <summary>"And a half", behind a number or its hour.</summary>
    public required IReadOnlyList<string> Half { get; init; }

    /// <summary>"Unter", "bis": in front of a time.</summary>
    public required IReadOnlyList<string> UpTo { get; init; }

    /// <summary>"Mindestens": a time that is no limit, which the list has no filter for.</summary>
    public required IReadOnlyList<string> Over { get; init; }

    /// <summary>"Ofen", behind a "no".</summary>
    public required IReadOnlyList<string> Oven { get; init; }

    /// <summary>"Aus dem Ofen".</summary>
    public required IReadOnlyList<string> FromOven { get; init; }

    /// <summary>"Ofenfrei": no oven in one word.</summary>
    public required IReadOnlyList<string> NoOven { get; init; }

    /// <summary>"Ohne", "kein", "frei von".</summary>
    public required IReadOnlyList<string> No { get; init; }

    /// <summary>Words between "ohne" and what it is about, which change nothing about it ("die", "frische").</summary>
    public required IReadOnlyList<string> Article { get; init; }

    /// <summary>"Free", behind a word of its own ("gluten free").</summary>
    public required IReadOnlyList<string> Free { get; init; }

    /// <summary>What the language calls histamine.</summary>
    public required string Histamine { get; init; }

    /// <summary>"Histaminarm".</summary>
    public required IReadOnlyList<string> LowHistamine { get; init; }

    /// <summary>Words per diet, keyed as in the list's address.</summary>
    public required IReadOnlyDictionary<string, IReadOnlyList<string>> Diets { get; init; }

    /// <summary>"Saisonal".</summary>
    public required IReadOnlyList<string> Season { get; init; }

    /// <summary>"Lieblingsrezepte".</summary>
    public required IReadOnlyList<string> Favorites { get; init; }

    /// <summary>"Was da ist".</summary>
    public required IReadOnlyList<string> Pantry { get; init; }

    /// <summary>Words per category key, only those that are no part of a dish's name.</summary>
    public required IReadOnlyDictionary<string, IReadOnlyList<string>> Categories { get; init; }

    /// <summary>Wishes no stored value answers ("einfach"): named as not understood instead of searched for.</summary>
    public required IReadOnlyList<string> Unread { get; init; }

    /// <summary>"Mit": ends a list behind "ohne".</summary>
    public required IReadOnlyList<string> With { get; init; }

    /// <summary>"Oder".</summary>
    public required IReadOnlyList<string> Or { get; init; }

    /// <summary>What joins a list behind "ohne".</summary>
    public required IReadOnlyList<string> And { get; init; }

    /// <summary>Words that say nothing about a recipe.</summary>
    public required IReadOnlyList<string> Filler { get; init; }

    /// <summary>The words of a base language (<c>de</c>, <c>en</c>, <c>es</c>); German when there are none.</summary>
    public static RecipeWords For(string? language) => Loaded.GetOrAdd(language is "en" or "es" ? language : "de", Load);

    private static RecipeWords Load(string language)
    {
        using var stream = typeof(RecipeWords).Assembly.GetManifestResourceStream("DAOlicious.Data.recipe-words.json")
            ?? throw new InvalidOperationException("recipe-words.json is not embedded.");
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.GetProperty(language).Deserialize<RecipeWords>(JsonOptions)
            ?? throw new InvalidOperationException($"recipe-words.json has no words for {language}.");
    }
}
