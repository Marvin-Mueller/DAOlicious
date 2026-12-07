using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// Filter parameters for the runtime path — all fields optional except HideRed.
/// The runtime is purely read-only; filters are evaluated as SQL-WHERE clauses (via index).
/// </summary>
public sealed record RecipeFilter(
    /// <summary>
    /// Hide red recipes by default (Default: true).
    /// Equivalent to WHERE verdict &lt; 2.
    /// </summary>
    bool HideRed = true,

    /// <summary>
    /// Show only recipes with this verdict (optional).
    /// </summary>
    Verdict? OnlyVerdict = null,

    /// <summary>
    /// When true: show only recipes without an unfixable core (has_unfixable_core = 0).
    /// </summary>
    bool? OnlyWithoutUnfixableCore = null,

    /// <summary>
    /// People to evaluate for (one person, or several cooking together = strictest).
    /// null = use the stored default verdict (IntoleranceSettings.Default) via SQL index.
    /// </summary>
    IReadOnlyList<IntoleranceSettings>? Audience = null,

    /// <summary>
    /// Language for titles and flag names (stored translations only); null = German original.
    /// </summary>
    ContentLanguage? Language = null)
{
    /// <summary>Default filter: hide red recipes, no further restrictions.</summary>
    public static readonly RecipeFilter Default = new();
}
