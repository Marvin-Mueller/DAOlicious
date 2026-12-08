using DAOlicious.Data;
using DAOlicious.Web.Articles;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Which kitchen how-tos a screen of the cooking mode shows (docs/features/techniques.md, decision 2): the tags
/// stored at ingest for a step, placed on the screen (<see cref="StepSplitter"/> part) whose
/// text holds the tag's offset in the German step. Translations, and a German text the offset
/// no longer fits, put every tag of the step on its first screen. Pure and deterministic.
/// </summary>
public static class StepHowTos
{
    /// <summary>Most how-tos on one screen.</summary>
    public const int MaxPerScreen = 3;

    /// <summary>
    /// The technique ids for screen <paramref name="part"/> (0-based) of step
    /// <paramref name="step"/> (0-based), in text order, each once.
    /// </summary>
    /// <param name="techniques">The recipe's stored tags.</param>
    /// <param name="step">Index of the step.</param>
    /// <param name="part">Index of the screen within the step.</param>
    /// <param name="stepText">The step as shown (German original or a translation).</param>
    /// <param name="parts">The step's screens as <see cref="StepSplitter.Split"/> cut them.</param>
    /// <param name="original">True when <paramref name="stepText"/> is the stored German text the offsets point into.</param>
    public static IReadOnlyList<string> For(
        IReadOnlyList<StepTechnique>? techniques, int step, int part, string stepText, IReadOnlyList<string> parts, bool original)
    {
        ArgumentNullException.ThrowIfNull(stepText);
        ArgumentNullException.ThrowIfNull(parts);
        return techniques is null || parts.Count == 0
            ? []
            : [.. techniques
            .Where(t => t.Step == step && PartOf(t.At, stepText, parts, original) == part)
            .OrderBy(t => t.At)
            .Select(t => t.Id)
            .Distinct(StringComparer.Ordinal)
            .Take(MaxPerScreen)];
    }

    /// <summary>The how-to article of a technique id; null when the vocabulary knows it but no text exists yet.</summary>
    public static Article? Article(string id) =>
        ArticleCatalog.Shared.For([ArticleTopics.Technique(id)]) is [{ Kind: Articles.Article.Technique } article] ? article : null;

    /// <summary>The techniques of a recipe that have a how-to, each once, in step order: one sheet each on the cooking page.</summary>
    public static IReadOnlyList<Article> Sheets(IReadOnlyList<StepTechnique>? techniques) =>
        techniques is null ? [] : [.. techniques.Select(t => t.Id).Distinct(StringComparer.Ordinal).Select(Article).OfType<Article>()];

    /// <summary>Id of a how-to's sheet on the cooking page.</summary>
    public static string SheetId(string articleId) => "howto-" + articleId;

    /// <summary>
    /// The screen that holds offset <paramref name="at"/>: found by walking the parts through the
    /// trimmed step; a remark after the last part (<see cref="SplitStep.Note"/>) counts as the
    /// last screen. Not the original, an offset past the text or parts that cannot be found: 0.
    /// </summary>
    internal static int PartOf(int at, string stepText, IReadOnlyList<string> parts, bool original)
    {
        var trimmed = stepText.Trim();
        var position = at - (stepText.Length - stepText.TrimStart().Length);
        if (!original || position < 0 || position >= trimmed.Length)
        {
            return 0;
        }

        var cursor = 0;
        for (var k = 0; k < parts.Count; k++)
        {
            var start = trimmed.IndexOf(parts[k], cursor, StringComparison.Ordinal);
            if (start < 0)
            {
                return 0;
            }

            cursor = start + parts[k].Length;
            if (position < cursor)
            {
                return k;
            }
        }

        return parts.Count - 1;
    }
}
