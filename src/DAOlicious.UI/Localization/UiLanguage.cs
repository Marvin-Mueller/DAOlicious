using System.Globalization;

namespace DAOlicious.Web.Localization;

/// <summary>
/// A language the UI can be shown in. <see cref="Code"/> is our own key (cookie, file
/// name); <see cref="HtmlLang"/> is the BCP 47 tag for &lt;html lang&gt;; dates and
/// numbers use <see cref="Culture"/>. Texts missing in a language fall back along
/// <see cref="Fallback"/> (e.g. Zurich German → Swiss Standard German → German).
/// <see cref="VariantName"/> names it among the German variants. See docs/adr/0008-multilingual-ui.md.
/// </summary>
public sealed record UiLanguage(
    string Code,
    string NativeName,
    string HtmlLang,
    string CultureName,
    string? Fallback,
    bool Extended,
    bool MustBeComplete,
    string? VariantName = null)
{
    /// <summary>Culture for dates and numbers.</summary>
    public CultureInfo Culture => CultureInfo.GetCultureInfo(CultureName);

    /// <summary>Base language without region or dialect ("de", "en", "es").</summary>
    public string BaseLanguage => Code.StartsWith("gsw", StringComparison.Ordinal) ? "de" : Code[..2];

    /// <summary>
    /// Language for recipe content and knowledge-base names: this language and its fallbacks
    /// up to (not including) German, which is the original. Swiss variants respell ß → ss.
    /// </summary>
    public DAOlicious.Data.ContentLanguage Content
    {
        get
        {
            var chain = new List<string>();
            for (var lang = this; lang is not null && lang != German; lang = Find(lang.Fallback))
            {
                chain.Add(lang.Code);
            }

            return new(chain, chain.Contains(SwissGerman.Code));
        }
    }

    /// <summary>Hochdeutsch (Germany). Default and source language: every key starts here.</summary>
    public static readonly UiLanguage German = new("de", "Deutsch", "de", "de-DE", null, false, true, "Hochdeutsch (Deutschland)");

    /// <summary>Swiss Standard German: derived from German (ß → ss) plus Swiss terms.</summary>
    public static readonly UiLanguage SwissGerman = new("de-CH", "Schweizer Hochdeutsch", "de-CH", "de-CH", "de", true, false);

    /// <summary>Zurich dialect (written Swiss German).</summary>
    public static readonly UiLanguage Zurich = new("gsw-zh", "Züritüütsch", "gsw-CH", "de-CH", "de-CH", true, true);

    /// <summary>Bernese dialect (written Swiss German).</summary>
    public static readonly UiLanguage Bern = new("gsw-be", "Bärndüütsch", "gsw-CH", "de-CH", "de-CH", true, true);

    /// <summary>English.</summary>
    public static readonly UiLanguage English = new("en", "English", "en", "en-GB", "de", false, true);

    /// <summary>Spanish.</summary>
    public static readonly UiLanguage Spanish = new("es", "Español", "es", "es-ES", "de", false, true);

    /// <summary>Every supported language, main ones first.</summary>
    public static readonly IReadOnlyList<UiLanguage> All = [German, English, Spanish, SwissGerman, Zurich, Bern];

    /// <summary>The language with this code, or null.</summary>
    public static UiLanguage? Find(string? code) =>
        All.FirstOrDefault(l => string.Equals(l.Code, code?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Best language for an Accept-Language header. Swiss browsers (de-CH, gsw) get Swiss
    /// Standard German, never a dialect: dialects are an explicit choice. Nothing matching → German.
    /// </summary>
    public static UiLanguage FromAcceptLanguage(string? header)
    {
        foreach (var tag in ParseAcceptLanguage(header))
        {
            var upper = tag.ToUpperInvariant();
            UiLanguage? match = upper switch
            {
                "DE-CH" or "DE-LI" or "GSW" or "GSW-CH" => SwissGerman,
                _ when upper.StartsWith("DE", StringComparison.Ordinal) => German,
                _ when upper.StartsWith("EN", StringComparison.Ordinal) => English,
                _ when upper.StartsWith("ES", StringComparison.Ordinal) => Spanish,
                _ => null,
            };
            if (match is not null)
            {
                return match;
            }
        }

        return German;
    }

    /// <summary>Language tags of an Accept-Language header, highest quality first.</summary>
    private static IEnumerable<string> ParseAcceptLanguage(string? header) =>
        (header ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select((part, index) =>
            {
                var pieces = part.Split(';', StringSplitOptions.TrimEntries);
                var q = 1.0;
                foreach (var p in pieces.Skip(1))
                {
                    if (p.StartsWith("q=", StringComparison.OrdinalIgnoreCase)
                        && double.TryParse(p[2..], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
                    {
                        q = parsed;
                    }
                }

                return (Tag: pieces[0], Q: q, Index: index);
            })
            .Where(t => t.Q > 0 && t.Tag != "*")
            .OrderByDescending(t => t.Q)
            .ThenBy(t => t.Index)
            .Select(t => t.Tag);
}
