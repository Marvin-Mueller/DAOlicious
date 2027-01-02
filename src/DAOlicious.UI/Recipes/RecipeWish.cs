using DAOlicious.Data;
using DAOlicious.Domain;

namespace DAOlicious.Web.Recipes;

/// <summary>A single food to leave out.</summary>
/// <param name="Names">The word as typed, with the food's other names.</param>
/// <param name="OnlyTranslated">Whether only translated ingredients know the word; a recipe without them cannot answer then.</param>
public sealed record LeftOut(IReadOnlyList<string> Names, bool OnlyTranslated = false);

/// <summary>
/// What a typed search asks for beyond words (docs/features/one-field.md): the understood parts, checked
/// against stored fields only. Whether a recipe is free of a substance comes from its stored rating
/// (<paramref name="Suits"/>), never from the words.
/// </summary>
/// <param name="Text">The search text it was read from.</param>
/// <param name="Sentence">The parts of the text.</param>
/// <param name="Foods">Single foods to leave out.</param>
/// <param name="Suits">Ids of the recipes that are rated fine, as written, for somebody who avoids the named substances; null when none was named.</param>
public sealed record RecipeWish(string Text, RecipeSentence Sentence, IReadOnlyList<LeftOut> Foods, IReadOnlySet<string>? Suits)
{
    /// <summary>Kept, because the filter sheet asks for the same recipes once per choice.</summary>
    private readonly Dictionary<string, int> _scores = [with(StringComparer.Ordinal)];
    private readonly IReadOnlyList<IReadOnlyList<RecipeSearch>> _search =
        [.. Sentence.Words.Select(group => (IReadOnlyList<RecipeSearch>)[.. group.Select(RecipeSearch.Parse)])];

    /// <summary>The parts, those joined by "oder" together: one of them is enough.</summary>
    private readonly IReadOnlyList<IReadOnlyList<WishPart>> _choices = Choices(Sentence.Parts);

    /// <summary>The words that are still searched for, as an ordinary search; null when there are none.</summary>
    public string? Words => Sentence.Words.Count == 0 ? null : string.Join(' ', Sentence.Words.SelectMany(w => w));

    /// <summary>The parts that narrow the list.</summary>
    public int Count => Sentence.Parts.Count(p => p.Kind != WishKind.Unread);

    /// <summary>Whether what is at home counts.</summary>
    public bool FromPantry => Has(WishKind.Pantry);

    private static List<List<WishPart>> Choices(IReadOnlyList<WishPart> parts)
    {
        var choices = new List<List<WishPart>>();
        foreach (var part in parts)
        {
            if (part.Or && choices.Count > 0)
            {
                choices[^1].Add(part);
            }
            else
            {
                choices.Add([part]);
            }
        }

        return choices;
    }

    private bool Has(WishKind kind) => Sentence.Parts.Any(p => p.Kind == kind);

    /// <summary>How well a recipe answers the wish: 0 = not at all.</summary>
    /// <param name="recipe">The recipe as listed.</param>
    /// <param name="extras">The household's own data on it.</param>
    /// <param name="month">The month for "in season".</param>
    /// <param name="terms">What is searched besides the title.</param>
    internal int Score(RecipeListItem recipe, RecipeExtras? extras, int? month, Func<IEnumerable<string>> terms)
    {
        if (!_scores.TryGetValue(recipe.Id, out var score))
        {
            score = (IsNamed(recipe), Keeps(recipe, extras, month)) switch
            {
                (true, _) => int.MaxValue,
                (_, true) => WordScore(recipe, [.. terms()]),
                _ => 0,
            };
            _scores[recipe.Id] = score;
        }

        return score;
    }

    /// <summary>
    /// A dish whose name is what was typed ("Schneller Apfelkuchen") is always found, however long it takes.
    /// Not next to something to leave out: a name promises nothing about that.
    /// </summary>
    private bool IsNamed(RecipeListItem recipe)
    {
        var words = RecipeSearch.Parse(Text).Words;
        return words.Count > 1 && !Has(WishKind.Without) && !Has(WishKind.Diet)
            && $" {string.Join(' ', RecipeSearch.Parse(recipe.Title).Words)} ".Contains($" {string.Join(' ', words)} ", StringComparison.Ordinal);
    }

    private bool Keeps(RecipeListItem recipe, RecipeExtras? extras, int? month) =>
        Suits?.Contains(recipe.Id) != false
        && Foods.All(food => LeavesOut(recipe, food))
        && _choices.All(choice => choice.Any(part => Answers(part, recipe, extras, month)));

    private static bool Answers(WishPart part, RecipeListItem recipe, RecipeExtras? extras, int? month) =>
        part.Kind switch
        {
            WishKind.Time => recipe.TotalTimeMinutes <= part.Minutes,
            WishKind.NoOven => recipe.Oven == false,
            WishKind.Oven => recipe.Oven == true,
            WishKind.Diet => RecipeListView.Fits(recipe, RecipeListView.DietOptions.Single(o => o.Value == part.Word).Diet),
            WishKind.Season => month is { } m && recipe.Season?.InSeason(m) == true,
            WishKind.Favorite => extras is { Favorite: true },
            WishKind.Category => RecipeTags.Has(RecipeTags.Effective(recipe.Tags, extras), part.Word),
            // Decided above, by the pantry rule of the list, or not at all.
            WishKind.Without or WishKind.Pantry or WishKind.Unread => true,
            _ => true,
        };

    /// <summary>A recipe whose ingredients nobody read keeps no promise.</summary>
    private static bool LeavesOut(RecipeListItem recipe, LeftOut food) =>
        recipe.CanonicalNames is { Count: > 0 } names
        && (!food.OnlyTranslated || recipe.TranslatedNames is { Count: > 0 })
        && !food.Names.Any(word => names.Concat(recipe.Ingredients ?? []).Any(n => TasteRule.MatchesFood(word, n))
            || (recipe.TranslatedNames ?? []).Any(n => TasteRule.MatchesTranslated(word, n)));

    private int WordScore(RecipeListItem recipe, string[] terms)
    {
        var total = 0;
        foreach (var group in _search)
        {
            var best = group.Max(word => word.Score(recipe.Title, terms));
            if (best == 0)
            {
                return 0;
            }

            total += best;
        }

        return Math.Max(total, 1);
    }
}
