using DAOlicious.Web.Household;
using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// One answer to "Hat der Ersatz geklappt?" (docs/features/substitutes.md decision 3): whether the dish
/// worked with a substitute (taste, texture, cooking), never whether someone tolerated it.
/// </summary>
/// <param name="Original">Canonical name of the replaced ingredient (<c>sahne</c>).</param>
/// <param name="Substitute">German display name of the substitute, as the ingest stores it.</param>
/// <param name="RecipeId">The recipe it was cooked in.</param>
/// <param name="On">The day of the answer.</param>
/// <param name="Worked">true = it worked.</param>
public sealed record SubstituteAnswer(string Original, string Substitute, string RecipeId, DateOnly On, bool Worked);

/// <summary>
/// The household's experience with substitutes in <c>substitute-experience.json</c> next to the
/// profiles (in the backup, <see cref="Operations.DataFiles"/>). A household memory like the
/// remembered aisle: it only reorders the stored substitutes (<see cref="DAOlicious.Data.SubstituteRanking"/>),
/// never the traffic light. Answers stay when a recipe is deleted: they are about the substitute.
/// <paramref name="gate"/> is the household's lock (ADR 0027); without one the store locks on its own.
/// </summary>
public sealed class SubstituteExperienceStore(string filePath, Lock? gate = null, HouseholdStamp? stamp = null)
{
    /// <summary>File name next to the profiles (also in the backup).</summary>
    public const string FileName = "substitute-experience.json";

    /// <summary>Longest name that is kept (original or substitute).</summary>
    public const int MaxNameLength = 120;

    private readonly Lock _gate = gate ?? new();
    private readonly JsonListFile<SubstituteAnswer> _file = new(filePath, stamp);

    /// <summary>Path of the JSON file.</summary>
    public string FilePath => _file.FilePath;

    /// <summary>Every answer, oldest first.</summary>
    public IReadOnlyList<SubstituteAnswer> All()
    {
        lock (_gate)
        {
            return [.. Load().OrderBy(a => a.On)];
        }
    }

    /// <summary>The answers given for one recipe.</summary>
    public IReadOnlyList<SubstituteAnswer> ForRecipe(string recipeId) =>
        [.. All().Where(a => string.Equals(a.RecipeId, recipeId, StringComparison.Ordinal))];

    /// <summary>
    /// "Worked" minus "did not work" per (original, substitute), over every recipe and day; the
    /// lookup the ranking uses. Names compare without case.
    /// </summary>
    public DAOlicious.Data.SubstituteRanking.Balance Balance()
    {
        var sums = All()
            .GroupBy(a => Key(a.Original, a.Substitute), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(a => a.Worked ? 1 : -1), StringComparer.OrdinalIgnoreCase);
        return (original, substitute) => sums.TryGetValue(Key(original, substitute), out var sum) ? sum : 0;
    }

    /// <summary>
    /// Stores an answer; one per original, substitute, recipe and day, so a second tap the same
    /// day replaces it. Returns false and stores nothing for empty or too long names.
    /// </summary>
    public bool Set(string? original, string? substitute, string? recipeId, DateOnly on, bool worked)
    {
        var from = (original ?? "").Trim();
        var to = (substitute ?? "").Trim();
        var recipe = (recipeId ?? "").Trim();
        if (from.Length is 0 or > MaxNameLength || to.Length is 0 or > MaxNameLength || recipe.Length == 0)
        {
            return false;
        }

        lock (_gate)
        {
            var all = Load();
            _ = all.RemoveAll(a => Same(a, from, to, recipe) && a.On == on);
            all.Add(new SubstituteAnswer(from, to, recipe, on, worked));
            _file.Save(all);
            return true;
        }
    }

    /// <summary>Takes one answer back, unless it was changed since.</summary>
    public void Remove(SubstituteAnswer answer)
    {
        lock (_gate)
        {
            var all = Load();
            if (all.Remove(answer))
            {
                _file.Save(all);
            }
        }
    }

    private static string Key(string original, string substitute) => original + "\u001f" + substitute;

    private static bool Same(SubstituteAnswer a, string original, string substitute, string recipeId) =>
        string.Equals(a.Original, original, StringComparison.OrdinalIgnoreCase)
        && string.Equals(a.Substitute, substitute, StringComparison.OrdinalIgnoreCase)
        && string.Equals(a.RecipeId, recipeId, StringComparison.Ordinal);

    /// <summary>A copy: the file's cache must not change before a save.</summary>
    private List<SubstituteAnswer> Load() =>
        [.. _file.Load(a => a is { Original.Length: > 0, Substitute.Length: > 0, RecipeId.Length: > 0 }) ?? []];
}
