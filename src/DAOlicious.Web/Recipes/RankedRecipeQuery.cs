using DAOlicious.Data;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The household's recipe reader with its substitute experience applied (docs/features/substitutes.md
/// decision 5) and its picks for single recipes in front (decision 7): every recipe detail comes
/// with each flag's substitutes in the household's order,
/// so every page and endpoint that evaluates it (recipe page, adapted view, shopping list,
/// cooking mode, diary nutrition) picks the same substitute. The order is read from the German
/// detail (the stored keys) and applied to the one in the asked language. Lists, ingredient
/// names and variants pass through: they carry no substitute choice. Runtime path: two cached
/// reads and a sort, no knowledge base.
/// </summary>
/// <param name="inner">The household's recipe DB.</param>
/// <param name="experience">The household's answers to "Hat der Ersatz geklappt?".</param>
/// <param name="picks">The substitutes the household picked for single recipes (decision 7); null = none.</param>
public sealed class RankedRecipeQuery(IRecipeQuery inner, SubstituteExperienceStore experience, SubstitutePickStore? picks = null) : RecipeQueryDecorator(inner)
{
    /// <inheritdoc />
    public override RecipeDetail? GetById(string id, ContentLanguage? language = null) =>
        Ranked(id, Inner.GetById(id, language), language, () => Inner.GetById(id));

    /// <inheritdoc />
    public override RecipeDetail? GetOriginal(string id, ContentLanguage? language = null) =>
        Ranked(id, Inner.GetOriginal(id, language), language, () => Inner.GetOriginal(id));

    private RecipeDetail? Ranked(string id, RecipeDetail? detail, ContentLanguage? language, Func<RecipeDetail?> germanText) =>
        WithSplits(id, Ordered(id, detail, language, germanText));

    /// <summary>
    /// "Take one portion out" (docs/plans/split-portion.md stage 2b) rides on the detail, so every
    /// reader that builds the list or the lines from it applies the same choice.
    /// </summary>
    private RecipeDetail? WithSplits(string id, RecipeDetail? detail) =>
        detail is not null && picks?.SplitsFor(id) is { Count: > 0 } splits ? detail with { SplitPicks = splits } : detail;

    private RecipeDetail? Ordered(string id, RecipeDetail? detail, ContentLanguage? language, Func<RecipeDetail?> germanText)
    {
        if (detail?.Flags.Any(f => f.Alternatives is { Count: > 1 }) != true)
        {
            return detail;
        }

        var pick = picks?.PickFor(id);
        if (pick is null && experience.All().Count == 0)
        {
            return detail;
        }

        var german = language?.IsOriginal != false ? detail : germanText();
        return german is null ? detail : SubstituteRanking.Apply(detail, SubstituteRanking.Orders(german, experience.Balance(), pick));
    }
}
