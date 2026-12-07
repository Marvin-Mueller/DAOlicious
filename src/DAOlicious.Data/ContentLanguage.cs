namespace DAOlicious.Data;

/// <summary>
/// Language for recipe content and knowledge-base names on the runtime path. Only picks
/// texts that ingest already stored (flags_json, recipe_translations); never translates.
/// </summary>
/// <param name="Chain">
/// Language codes to try in order ("gsw-zh", "de-CH"); empty = German original.
/// </param>
/// <param name="SwissSpelling">German texts are shown with "ss" instead of "ß".</param>
public sealed record ContentLanguage(IReadOnlyList<string> Chain, bool SwissSpelling = false)
{
    /// <summary>German original, as imported.</summary>
    public static readonly ContentLanguage Original = new([]);

    /// <summary>True when nothing has to be picked or respelled.</summary>
    public bool IsOriginal => Chain.Count == 0 && !SwissSpelling;

    /// <summary>
    /// The first translation along the chain, otherwise the German text
    /// (respelled for Swiss German).
    /// </summary>
    public string Pick(string german, IReadOnlyDictionary<string, string>? translations)
    {
        ArgumentNullException.ThrowIfNull(german);
        if (translations is not null)
        {
            foreach (var code in Chain)
            {
                if (translations.TryGetValue(code, out var text) && !string.IsNullOrWhiteSpace(text))
                {
                    return text;
                }
            }
        }

        return Spell(german);
    }

    /// <summary>German text in the chosen spelling ("ß" → "ss" for Swiss German).</summary>
    public string Spell(string german)
    {
        ArgumentNullException.ThrowIfNull(german);
        return SwissSpelling ? german.Replace("ß", "ss", StringComparison.Ordinal) : german;
    }
}
