using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// Runtime path: "check an ingredient" over what ingest already stored. Looks up an
/// ingredient in the recipes of the DB (stored flags and canonical names); no knowledge-base
/// lookup, no scoring, no network.
/// </summary>
public interface IIngredientCatalog
{
    /// <summary>
    /// The ingredient that best matches the typed text, or null when no recipe contains one
    /// (a text shorter than <see cref="IngredientCatalog.MinQueryLength"/> has to be the whole name).
    /// </summary>
    /// <param name="query">Text as typed, e.g. "Sahne".</param>
    /// <param name="language">Language for the shown names; null = German original.</param>
    /// <param name="excludeIds">Recipes that do not count (in the trash, ADR 0013).</param>
    IngredientInfo? FindIngredient(string? query, ContentLanguage? language = null, IReadOnlySet<string>? excludeIds = null);

    /// <summary>
    /// Every ingredient the recipes know: what <see cref="FindIngredient"/> searches, for a caller
    /// with more than one question (<see cref="IngredientCatalog.Find"/>, <see cref="IngredientCatalog.TypedNames"/>).
    /// </summary>
    /// <param name="excludeIds">Recipes that do not count (in the trash, ADR 0013).</param>
    IReadOnlyList<IngredientInfo> Ingredients(IReadOnlySet<string>? excludeIds = null);
}

/// <summary>No recipe DB behind the check (a test replaced the recipe query): nothing is found.</summary>
public sealed class NoIngredientCatalog : IIngredientCatalog
{
    /// <summary>The one instance.</summary>
    public static readonly NoIngredientCatalog Instance = new();

    private NoIngredientCatalog()
    {
    }

    /// <inheritdoc />
    public IngredientInfo? FindIngredient(string? query, ContentLanguage? language = null, IReadOnlySet<string>? excludeIds = null) => null;

    /// <inheritdoc />
    public IReadOnlyList<IngredientInfo> Ingredients(IReadOnlySet<string>? excludeIds = null) => [];
}

/// <summary>
/// One ingredient as the recipes in the DB know it.
/// </summary>
/// <param name="CanonicalName">Canonical (German) name, the key of the person's own lists.</param>
/// <param name="DisplayName">Name to show, in the chosen language when stored.</param>
/// <param name="Flag">
/// Stored flag of the ingredient (load, substitutes), or null when ingest never flagged it:
/// then it carries no known load on the list.
/// </param>
/// <param name="RecipeCount">In how many recipes it appears.</param>
/// <param name="LegacyOnly">
/// Only recipes with an older flags format contain it: their flags may lack traits and
/// residual loads, so the check must not call it fine for people who need them.
/// </param>
/// <param name="Department">Store department most of its recipe lines carry, or null when none does.</param>
/// <param name="Spelling">The canonical name as a recipe line writes it ("Junger Gouda"), or null when no line does.</param>
public sealed record IngredientInfo(
    string CanonicalName, string DisplayName, FlaggedIngredientDto? Flag, int RecipeCount, bool LegacyOnly = false, string? Department = null, string? Spelling = null)
{
    /// <summary>Drawn icon most of its recipe lines carry (docs/features/ingredient-icons.md), or null when none does.</summary>
    public string? Icon { get; init; }
}

/// <summary>What one person should know about an ingredient.</summary>
/// <param name="Verdict">
/// Green = fine, Yellow = with the substitute, under a condition or unchecked, Red = better not and no substitute known.
/// The structural role belongs to a recipe line, so it plays no part here: in a recipe a
/// "Red" ingredient may still only make it Yellow when it can be left out.
/// </param>
/// <param name="Substitution">Substitute that solves it for this person, or null.</param>
/// <param name="Concerns">Why it is a problem (null when fine).</param>
/// <param name="OwnExperience">
/// The person's own list decides: fine although the list advises against it, or a problem
/// although the list calls it fine.
/// </param>
/// <param name="Flag">The flag the advice is based on (an empty one when ingest never flagged the ingredient).</param>
/// <param name="OldRating">
/// Not ruled out, but only older recipes carry the ingredient and this person needs flags
/// they lack (<see cref="RecipeEvaluation.NeedsFullFlags"/>): shown as "old rating", never Green.
/// </param>
/// <param name="Unchecked">
/// Not ruled out, but a list this person needs does not know the ingredient
/// (<see cref="KnowledgeGapRule"/>): shown as unchecked, never Green (ADR 0074).
/// </param>
/// <param name="Conditions">What has to hold for the food to be fine for this person, e.g. only a little; null or empty = nothing.</param>
/// <param name="UpToGrams">The person's own amount for <see cref="FoodCondition.UpTo"/>.</param>
public sealed record IngredientAdvice(
    Verdict Verdict,
    SubstitutionDto? Substitution,
    Concerns? Concerns,
    bool OwnExperience,
    FlaggedIngredientDto Flag,
    bool OldRating = false,
    bool Unchecked = false,
    IReadOnlyList<FoodCondition>? Conditions = null,
    int? UpToGrams = null);

/// <summary>Pure building blocks of the ingredient check (index, matching, advice per person).</summary>
public static class IngredientCatalog
{
    /// <summary>Shorter text is not looked up (every recipe search would match something).</summary>
    public const int MinQueryLength = 3;

    /// <summary>A prefix match may differ by this many letters (plural, a typed word not finished yet).</summary>
    public const int MaxExtraLetters = 2;

    /// <summary>A longer name is a whole recipe line rather than a food to offer.</summary>
    private const int MaxNameLength = 40;

    /// <summary>
    /// Collects the ingredients of all recipes: canonical name → stored flag and number of
    /// recipes. Flags of current-format rows count before older ones, and together they give the
    /// strictest answer (<see cref="StrictestFlag"/>), so a milder line ("laktosefrei") never speaks
    /// for the food. Flags without a canonical name (older rows) count under their display name.
    /// </summary>
    public static IReadOnlyList<IngredientInfo> Build(
        IEnumerable<(IReadOnlyList<FlaggedIngredientDto> Flags, IReadOnlyList<RecipeIngredientDto> Ingredients, bool Legacy)> recipes)
    {
        ArgumentNullException.ThrowIfNull(recipes);
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var current = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var flags = new Dictionary<string, List<(FlaggedIngredientDto Flag, bool Legacy)>>(StringComparer.OrdinalIgnoreCase);
        var departments = new List<(string Name, string Department)>();
        var icons = new List<(string Name, string Icon)>();
        var spellings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (recipeFlags, ingredients, legacy) in recipes)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var flag in recipeFlags)
            {
                // A gap flag of an unparsed line carries its raw text as display name ("etwas"):
                // no ingredient to look up (ADR 0070).
                if (flag.Gap is not null && string.IsNullOrWhiteSpace(flag.CanonicalName))
                {
                    continue;
                }

                var key = Key(flag.CanonicalName ?? flag.DisplayName);
                if (key.Length == 0)
                {
                    continue;
                }

                _ = names.Add(key);
                if (!flags.TryGetValue(key, out var known))
                {
                    flags[key] = known = [];
                }

                known.Add((flag, legacy));
            }

            foreach (var line in ingredients)
            {
                if (Key(line.CanonicalName) is { Length: > 0 } key)
                {
                    _ = names.Add(key);
                    if (SpellingIn(line, key) is { } spelling)
                    {
                        _ = spellings.TryAdd(key, spelling);
                    }

                    if (line.Icon is { Length: > 0 } icon)
                    {
                        icons.Add((key, icon));
                    }

                    if (ShoppingDepartments.Normalize(line.Department) is not ShoppingDepartments.Other and var department)
                    {
                        departments.Add((key, department));
                    }
                }
            }

            foreach (var name in names)
            {
                counts[name] = counts.GetValueOrDefault(name) + 1;
                if (!legacy)
                {
                    _ = current.Add(name);
                }
            }
        }

        var usual = departments
            .GroupBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.CountBy(d => d.Department).OrderByDescending(d => d.Value).ThenBy(d => ShoppingDepartments.Rank(d.Key)).First().Key,
                StringComparer.OrdinalIgnoreCase);
        var drawn = icons
            .GroupBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.CountBy(i => i.Icon).OrderByDescending(i => i.Value).ThenBy(i => i.Key, StringComparer.Ordinal).First().Key,
                StringComparer.OrdinalIgnoreCase);
        return [.. counts
            .Select(c =>
            {
                var flag = flags.TryGetValue(c.Key, out var f) ? OneFlag(f) : null;
                return new IngredientInfo(
                    c.Key, DisplayOf(c.Key, flag), flag, c.Value, !current.Contains(c.Key), usual.GetValueOrDefault(c.Key), spellings.GetValueOrDefault(c.Key))
                {
                    Icon = drawn.GetValueOrDefault(c.Key),
                };
            })
            .OrderBy(i => i.CanonicalName, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Best match for the typed text: the same name (canonical or a stored translation), else a
    /// name at most <see cref="MaxExtraLetters"/> letters longer or shorter that starts with the
    /// text or that the text starts with ("Tomaten" → "tomate", "toma" → "tomate", but not
    /// "eis" → "eisbergsalat"); among several, the closest one, then the one in most recipes.
    /// Below <see cref="MinQueryLength"/> characters only the same name counts ("ei", not "mi").
    /// </summary>
    public static IngredientInfo? Find(IReadOnlyList<IngredientInfo> index, string? query, ContentLanguage? language = null)
    {
        ArgumentNullException.ThrowIfNull(index);
        var typed = Fold(query);
        if (typed.Length == 0)
        {
            return null;
        }

        var match = index
                .Where(i => Names(i).Any(n => n == typed))
                .OrderByDescending(i => i.RecipeCount)
                .ThenBy(i => i.CanonicalName, StringComparer.Ordinal)
                .FirstOrDefault()
            ?? index
                .Where(i => IsNear(Fold(i.CanonicalName), typed))
                .OrderBy(i => Math.Abs(i.CanonicalName.Length - typed.Length))
                .ThenByDescending(i => i.RecipeCount)
                .ThenBy(i => i.CanonicalName, StringComparer.Ordinal)
                .FirstOrDefault();
        return match is null ? null : Localize(match, language ?? ContentLanguage.Original);
    }

    /// <summary>The ingredient with exactly this canonical name, however short ("ei"), or null.</summary>
    public static IngredientInfo? Named(IReadOnlyList<IngredientInfo> index, string? canonicalName, ContentLanguage? language = null)
    {
        ArgumentNullException.ThrowIfNull(index);
        var key = Key(canonicalName);
        return index.FirstOrDefault(i => Key(i.CanonicalName) == key) is { } info ? Localize(info, language ?? ContentLanguage.Original) : null;
    }

    /// <summary>
    /// Names to offer while a food is typed, in the chosen language and alphabetical, the most
    /// used ones when there are more than <paramref name="max"/>. Every name leads
    /// <see cref="Find"/> to an ingredient that passes <paramref name="offered"/>: one name can
    /// stand for two ingredients, and the one in most recipes answers for it. Collective entries
    /// of the list ("Gemüse allgemein") are no single food and stay out.
    /// </summary>
    public static IReadOnlyList<string> TypedNames(IReadOnlyList<IngredientInfo> index, ContentLanguage language, Func<IngredientInfo, bool> offered, int max = 800)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(offered);
        var byUse = index.OrderByDescending(i => i.RecipeCount).ThenBy(i => i.CanonicalName, StringComparer.Ordinal).ToList();
        var answers = new Dictionary<string, IngredientInfo>(StringComparer.Ordinal);
        foreach (var info in byUse)
        {
            foreach (var name in Names(info))
            {
                _ = answers.TryAdd(name, info);
            }
        }

        return [.. byUse
            .Where(i => !IsCollective(i))
            .Select(i => Localize(i, language).DisplayName.Trim())
            .Where(n => n.Length is >= MinQueryLength and <= MaxNameLength && answers.TryGetValue(Fold(n), out var answer) && !IsCollective(answer) && offered(answer))
            .DistinctBy(Fold)
            .Take(max)
            .Order(StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>
    /// What the ingredient means for one person, with the same rules as a recipe line
    /// (<see cref="VerdictRule"/>): own experience first, then the list; the substitute is the
    /// one the recipe page would choose for this person. The answer is about the food, not a
    /// line of a recipe, so what has to hold for it is named (<see cref="FoodOverview.Judge"/>).
    /// </summary>
    public static IngredientAdvice AdviceFor(IngredientInfo ingredient, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(ingredient);
        ArgumentNullException.ThrowIfNull(settings);
        IReadOnlyList<IntoleranceSettings> audience = [settings];
        var flag = FlagOf(ingredient);
        var domain = RecipeEvaluation.ToDomain(flag);
        var (fit, conditions, upTo) = FoodOverview.Judge(ingredient, settings);
        var old = fit == FoodFit.Unchecked && !KnowledgeGapRule.Counts(domain, settings);
        var gap = fit == FoodFit.Unchecked && !old;
        if (!VerdictRule.IsProblematic(domain, settings))
        {
            var ownExperience = VerdictRule.IsLiftedByOwnExperience(domain, audience);
            var open = fit == FoodFit.Unchecked || conditions.Contains(FoodCondition.UpTo);
            return new IngredientAdvice(open ? Verdict.Yellow : Verdict.Green, null, null, ownExperience, flag, old, gap, conditions, upTo);
        }

        var substitution = RecipeEvaluation.ChosenSubstitution(flag, audience);
        var concerns = VerdictRule.ConcernsFor(domain, audience);
        var ownOnly = concerns.Personal && !VerdictRule.IsProblematic(domain.Load, settings);
        return new IngredientAdvice(
            substitution is null && fit == FoodFit.Avoid ? Verdict.Red : Verdict.Yellow, substitution, concerns, ownOnly, flag, old, gap, conditions, upTo);
    }

    /// <summary>The ingredient's flag under its own name, an empty one when ingest never flagged it.</summary>
    internal static FlaggedIngredientDto FlagOf(IngredientInfo info) =>
        (info.Flag ?? Unflagged(info)) with { CanonicalName = info.CanonicalName };

    /// <summary>
    /// Whether only older recipes hold the food and this person needs what their flags lack. Their
    /// own experience settles it (at this amount), but never for an allergy or a diet: a missing
    /// trait of that kind would count whatever they tolerate.
    /// </summary>
    internal static bool IsOldRating(IngredientInfo info, IntoleranceSettings settings, decimal? grams = null) =>
        info.LegacyOnly
        && RecipeEvaluation.NeedsFullFlags([settings])
        && (!settings.Tolerates(info.CanonicalName, grams) || (settings.EffectiveAvoid & ~TraitDoseRule.Dosable) != FoodTraits.None);

    /// <summary>Whether the name is a food to show in a list, not a collective entry or a whole recipe line.</summary>
    public static bool IsFoodName(IngredientInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        return info.CanonicalName.Length is >= 2 and <= MaxNameLength && !IsCollective(info);
    }

    /// <summary>
    /// The name to list a food under in this language: in German as the recipes write it, never the
    /// wording of a rating list's entry (ADR 0090). Flags carry the translated name of the entry, so
    /// it only stands for the food when the entry is that food ("Tomaten" for "tomate").
    /// </summary>
    public static string FoodName(IngredientInfo info, ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(language);
        var own = info.Spelling ?? (char.ToUpperInvariant(info.CanonicalName[0]) + info.CanonicalName[1..]);
        if (language.IsOriginal || info.Flag is null || !IsSameWord(Fold(WithoutNote(info.Flag.DisplayName)), Fold(info.CanonicalName)))
        {
            return own;
        }

        var shown = RecipeTranslations.Localize(info.Flag, language).DisplayName;
        return string.Equals(shown, info.Flag.DisplayName, StringComparison.Ordinal) || WithoutNote(shown) is not { Length: > 0 } name
            ? own
            : name;
    }

    private static string WithoutNote(string name) => name.Split(" (")[0].Trim();

    /// <summary>The same word, its plural ("walnüsse" for "walnuss") or the word with a state ("knoblauch frisch").</summary>
    private static bool IsSameWord(string entry, string food)
    {
        var (name, own) = (Plain(entry), Plain(food));
        return name.StartsWith(own, StringComparison.Ordinal) && (name.Length - own.Length <= MaxExtraLetters || name[own.Length] == ' ');

        static string Plain(string text)
        {
            return text.Replace('ä', 'a').Replace('ö', 'o').Replace('ü', 'u');
        }
    }

    /// <summary>The name in the line's own upper and lower case, with a capital first letter.</summary>
    private static string? SpellingIn(RecipeIngredientDto line, string key) =>
        line.RawText.IndexOf(key, StringComparison.OrdinalIgnoreCase) is var at and >= 0
            ? char.ToUpperInvariant(line.RawText[at]) + line.RawText.Substring(at + 1, key.Length - 1)
            : null;

    private static IngredientInfo Localize(IngredientInfo info, ContentLanguage language)
    {
        if (language.IsOriginal || info.Flag is null)
        {
            return info;
        }

        var flag = RecipeTranslations.Localize(info.Flag, language);
        return info with { Flag = flag, DisplayName = string.IsNullOrWhiteSpace(flag.DisplayName) ? info.DisplayName : flag.DisplayName };
    }

    /// <summary>A recipe line ingest did not flag: nothing on the list, only the person's own experience counts.</summary>
    private static FlaggedIngredientDto Unflagged(IngredientInfo info) => new(
        info.DisplayName, "Supporting", nameof(ToleranceClass.WellTolerated), [], false, nameof(LactoseLoad.None), null);

    /// <summary>
    /// The list marks its collective entries with "allgemein", some only in the shown name
    /// ("Nüsse (allgemein)"). A group without the mark ("Küchenkräuter") is what recipes
    /// themselves write, so it stays a food like any other.
    /// </summary>
    public static bool IsCollective(IngredientInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        return info.CanonicalName.Contains("allgemein", StringComparison.OrdinalIgnoreCase)
            || info.Flag?.DisplayName.Contains("allgemein", StringComparison.OrdinalIgnoreCase) == true;
    }

    private static IEnumerable<string> Names(IngredientInfo info) =>
        [Fold(info.CanonicalName), Fold(info.Flag?.DisplayName), .. (info.Flag?.DisplayNames?.Values ?? []).Select(Fold)];

    /// <summary>The strictest reading of a food's flags (<see cref="StrictestFlag"/>), older rows only where no current one has it.</summary>
    private static FlaggedIngredientDto OneFlag(List<(FlaggedIngredientDto Flag, bool Legacy)> flags)
    {
        var legacy = flags.TrueForAll(f => f.Legacy);
        return StrictestFlag.Of([.. flags.Where(f => f.Legacy == legacy).Select(f => f.Flag).OrderByDescending(Detail)]);
    }

    /// <summary>Newer flags carry more (all candidates, translations): the most complete one gives the names.</summary>
    private static int Detail(FlaggedIngredientDto flag) =>
        (flag.CanonicalName is null ? 0 : 4) + (flag.Alternatives?.Count ?? 0) + (flag.DisplayNames is null ? 0 : 1);

    /// <summary>
    /// One name starts with the other and they differ by at most <see cref="MaxExtraLetters"/> letters.
    /// A name of two letters starts too many words ("ei" → "eis"), so only its plural is near ("Eier", "Öle").
    /// </summary>
    private static bool IsNear(string name, string typed) =>
        typed.Length >= MinQueryLength
        && (name.Length >= MinQueryLength || typed == name + "er" || typed == name + "e")
        && Math.Abs(name.Length - typed.Length) <= MaxExtraLetters
        && (name.StartsWith(typed, StringComparison.Ordinal) || typed.StartsWith(name, StringComparison.Ordinal));

    private static string DisplayOf(string key, FlaggedIngredientDto? flag) =>
        !string.IsNullOrWhiteSpace(flag?.DisplayName) ? flag.DisplayName : char.ToUpperInvariant(key[0]) + key[1..];

    /// <summary>Canonical names are stored in lower case, so typed text is compared the same way.</summary>
#pragma warning disable CA1308 // Normalisation to lower case matches the stored canonical names
    private static string Key(string? name) => (name ?? "").Trim().ToLowerInvariant();
#pragma warning restore CA1308

    /// <summary>A name as it is compared: Swiss spelling writes "ss" for the sharp s, on the page and when typed.</summary>
    private static string Fold(string? name) => Key(name).Replace("\u00df", "ss", StringComparison.Ordinal);
}
