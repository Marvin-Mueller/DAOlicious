using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DAOlicious.Data;

/// <summary>Reads the word lists of one base language from an embedded file, once per language.</summary>
/// <typeparam name="T">The record the lists are read into.</typeparam>
internal static class SentenceWords<T>
    where T : class
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private static readonly ConcurrentDictionary<string, T> Loaded = new(StringComparer.Ordinal);

    /// <summary>The words of a base language (<c>de</c>, <c>en</c>, <c>es</c>); German when there are none.</summary>
    /// <param name="file">File name under <c>data/</c>.</param>
    /// <param name="language">Base language code.</param>
    public static T For(string file, string? language) =>
        Loaded.GetOrAdd(language is "en" or "es" ? language : "de", static (code, name) => Load(name, code), file);

    private static T Load(string file, string language)
    {
        using var stream = typeof(SentenceWords<T>).Assembly.GetManifestResourceStream($"DAOlicious.Data.{file}")
            ?? throw new InvalidOperationException($"{file} is not embedded.");
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.GetProperty(language).Deserialize<T>(JsonOptions)
            ?? throw new InvalidOperationException($"{file} has no words for {language}.");
    }
}
