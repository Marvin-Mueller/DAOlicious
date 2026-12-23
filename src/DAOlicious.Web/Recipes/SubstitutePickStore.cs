using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// The substitute a household picked for one ingredient of one recipe (docs/features/substitutes.md
/// decision 7), instead of the suggested one.
/// </summary>
/// <param name="Original">Canonical name of the replaced ingredient (<c>sahne</c>).</param>
/// <param name="Substitute">German display name of the picked substitute, as the ingest stores it; empty for a split.</param>
/// <param name="Split">
/// "Take one portion out" instead of a substitute for everyone (docs/features/split-portion.md):
/// the others eat the original, the affected people's portion is kept apart. One choice per line,
/// so a split replaces a substitute pick and the other way round. Older files have no such field.
/// </param>
/// <param name="Taste">
/// A portion taken out for a dislike or "likes it mild"; <paramref name="Original"/> is then the
/// person's id (<see cref="TasteSplit.Picked"/>). It changes no amount, so it stands beside the
/// substitute or split of a line instead of replacing it.
/// </param>
public sealed record SubstitutePick(string RecipeId, string Original, string Substitute, bool Split = false, bool Taste = false);

/// <summary>
/// The household's substitute picks per recipe in <c>substitute-picks.json</c> next to the
/// profiles (in the backup, <see cref="Operations.DataFiles"/>). A household memory like the
/// experience store: a pick only moves a stored candidate to the front
/// (<see cref="DAOlicious.Data.SubstituteRanking"/>), it never changes the traffic light, and a
/// pick that does not work for the party is skipped by the evaluation. Picks stay when a recipe
/// is deleted and come back with it; a substitute the knowledge base renames simply no longer
/// matches. <paramref name="gate"/> is the household's lock (ADR 0027).
/// </summary>
public sealed class SubstitutePickStore(string filePath, Lock? gate = null, HouseholdStamp? stamp = null)
{
    /// <summary>File name next to the profiles (also in the backup).</summary>
    public const string FileName = "substitute-picks.json";

    private readonly Lock _gate = gate ?? new();
    private readonly JsonListFile<SubstitutePick> _file = new(filePath, stamp);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>The picks of one recipe.</summary>
    public IReadOnlyList<SubstitutePick> ForRecipe(string recipeId)
    {
        lock (_gate)
        {
            return [.. Load().Where(p => string.Equals(p.RecipeId, recipeId, StringComparison.Ordinal))];
        }
    }

    /// <summary>The lookup the ranking uses for one recipe: original to picked substitute.</summary>
    public DAOlicious.Data.SubstituteRanking.Pick? PickFor(string recipeId)
    {
        var picks = ForRecipe(recipeId).Where(p => p is { Split: false, Taste: false }).ToList();
        if (picks.Count == 0)
        {
            return null;
        }

        var byOriginal = picks.ToDictionary(p => p.Original, p => p.Substitute, StringComparer.OrdinalIgnoreCase);
        return original => byOriginal.GetValueOrDefault(original);
    }

    /// <summary>The ingredients (canonical names) of a recipe whose portion the household takes out.</summary>
    public IReadOnlyList<string> SplitsFor(string recipeId) => SplitsOf(ForRecipe(recipeId));

    /// <summary>The ingredients among a recipe's <paramref name="picks"/> whose portion is taken out for what somebody does not tolerate.</summary>
    internal static IReadOnlyList<string> SplitsOf(IEnumerable<SubstitutePick> picks) => [.. picks.Where(p => p.Split).Select(p => p.Original)];

    /// <summary>The people whose portion is taken out for a taste among a recipe's <paramref name="picks"/>.</summary>
    internal static IReadOnlyList<string> TastesOf(IEnumerable<SubstitutePick> picks) => [.. picks.Where(p => p.Taste).Select(p => p.Original)];

    /// <summary>
    /// Takes the portion of <paramref name="people"/> (ids the caller has checked) out for a taste
    /// (<paramref name="taken"/> true) or not any more.
    /// </summary>
    public void SetTaste(string recipeId, IReadOnlyCollection<string> people, bool taken)
    {
        lock (_gate)
        {
            var all = Load();
            _ = all.RemoveAll(p => p.Taste && string.Equals(p.RecipeId, recipeId, StringComparison.Ordinal)
                && people.Contains(p.Original, StringComparer.Ordinal));
            if (taken)
            {
                all.AddRange(people.Distinct(StringComparer.Ordinal).Select(person => new SubstitutePick(recipeId, person, "", Taste: true)));
            }

            _file.Save(all);
        }
    }

    /// <summary>Forgets the taste choices of a deleted person.</summary>
    public void RemovePerson(string? personId)
    {
        lock (_gate)
        {
            var all = Load();
            if (all.RemoveAll(p => p.Taste && string.Equals(p.Original, personId, StringComparison.Ordinal)) > 0)
            {
                _file.Save(all);
            }
        }
    }

    /// <summary>
    /// Takes one portion out for an ingredient of a recipe (<paramref name="split"/> true), replacing
    /// a substitute pick of that line, or goes back to the suggestion for everyone. Stores nothing
    /// for an empty recipe or ingredient or a name over the length limit.
    /// </summary>
    public void SetSplit(string? recipeId, string? original, bool split) =>
        _ = Store(recipeId, original, "", split);

    /// <summary>
    /// Picks <paramref name="substitute"/> for an ingredient of a recipe, replacing an earlier
    /// pick; an empty substitute goes back to the suggestion. Returns false and stores nothing for
    /// an empty recipe or ingredient or a name over <see cref="SubstituteExperienceStore.MaxNameLength"/>.
    /// </summary>
    public bool Set(string? recipeId, string? original, string? substitute) =>
        Store(recipeId, original, substitute, split: false);

    private bool Store(string? recipeId, string? original, string? substitute, bool split)
    {
        var recipe = (recipeId ?? "").Trim();
        var from = (original ?? "").Trim();
        var to = (substitute ?? "").Trim();
        if (recipe.Length == 0 || from.Length is 0 or > SubstituteExperienceStore.MaxNameLength || to.Length > SubstituteExperienceStore.MaxNameLength)
        {
            return false;
        }

        lock (_gate)
        {
            var all = Load();
            _ = all.RemoveAll(p => !p.Taste && string.Equals(p.RecipeId, recipe, StringComparison.Ordinal)
                && string.Equals(p.Original, from, StringComparison.OrdinalIgnoreCase));
            if (split)
            {
                all.Add(new SubstitutePick(recipe, from, "", Split: true));
            }
            else if (to.Length > 0)
            {
                all.Add(new SubstitutePick(recipe, from, to));
            }

            _file.Save(all);
            return true;
        }
    }

    /// <summary>A copy: the file's cache must not change before a save.</summary>
    private List<SubstitutePick> Load() =>
        [.. _file.Load(p => p is { RecipeId.Length: > 0, Original.Length: > 0 } && (p.Split || p.Taste || p.Substitute is { Length: > 0 })) ?? []];
}
