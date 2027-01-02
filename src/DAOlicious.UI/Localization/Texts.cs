namespace DAOlicious.Web.Localization;

/// <summary>
/// A text that is not yet rendered: key plus arguments. Lets code outside the UI (import
/// results, audience labels) say what to show without knowing the reader's language.
/// Arguments may be <see cref="TextRef"/>s themselves.
/// </summary>
public sealed record TextRef(string Key, IReadOnlyList<object?> Args)
{
    /// <summary>A text with positional arguments for {0}, {1} ….</summary>
    public TextRef(string key, params object?[] args)
        : this(key, (IReadOnlyList<object?>)args)
    {
    }

    /// <summary>Key for text that is shown as-is (names, technical details from Python).</summary>
    public const string RawKey = "@raw";

    /// <summary>Key for a list joined with commas and a localized "and".</summary>
    public const string ListKey = "@list";

    /// <summary>Text shown as-is, e.g. a person's name.</summary>
    public static TextRef Raw(string text) => new(RawKey, text);

    /// <summary>"A, B and C" in the reader's language.</summary>
    public static TextRef List(IEnumerable<string> items) => new(ListKey, [.. items.Cast<object?>()]);

    /// <summary>German rendering (logs, API, tests).</summary>
    public override string ToString() => TextCatalog.Shared.Format(UiLanguage.German, this);
}

/// <summary>
/// The texts of one request in its language. Inject in components as <c>@inject Texts T</c>
/// and write <c>@T["Area.Key"]</c>, <c>@T["Area.Key", arg]</c> or <c>@T.Plural("Area.Key", n)</c>.
/// Keys live in <c>Locales/de.json</c> (source) and every other language file.
/// With <paramref name="plain"/> (the device's plain language switch), a key's <c>.Plain</c>
/// version is shown where one exists (docs/features/display-settings.md, point 4).
/// </summary>
public sealed class Texts(UiLanguage language, TextCatalog catalog, bool plain = false)
{
    /// <summary>Language of this request.</summary>
    public UiLanguage Language { get; } = language;

    /// <summary>True when plain-language versions are preferred.</summary>
    public bool Plain { get; } = plain;

    /// <summary>Text for a key.</summary>
    public string this[string key] => catalog.Get(Language, key, Plain);

    /// <summary>Text for a key with placeholders {0}, {1} ….</summary>
    public string this[string key, params object?[] args] => catalog.Format(Language, new TextRef(key, args), Plain);

    /// <summary>Renders a deferred text (<c>@T.Text(outcome.Message)</c>).</summary>
    public string Text(TextRef text) => catalog.Format(Language, text, Plain);

    /// <summary>
    /// Count-dependent text: uses <c>key.one</c> for 1, otherwise <c>key.other</c>
    /// (enough for German, English and Spanish). {0} is the count.
    /// </summary>
    public string Plural(string key, int count, params object?[] more) =>
        catalog.Format(Language, new TextRef($"{key}.{(count == 1 ? "one" : "other")}", [count, .. more]), Plain);

    /// <summary>Texts for a fixed language (tests, background work).</summary>
    public static Texts For(UiLanguage language, bool plain = false) => new(language, TextCatalog.Shared, plain);
}
