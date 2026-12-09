using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// How long a cooked dish frozen at home keeps its quality (docs/features/meal-prep.md point 4), as
/// the ingest exported it from the knowledge base (<c>freezer_rules</c>, data contract version 14).
/// </summary>
/// <param name="Id">Rule id ("pizza").</param>
/// <param name="Words">German dish words matched against the dish's title like dislikes ("pizza" matches
/// "Pizza Margherita"); empty = every dish no rule before it matches.</param>
/// <param name="Unless">Titles that are ruled out although they end like a word.</param>
/// <param name="FrozenMonths">Months it keeps its quality (the lower end of the source's range).</param>
/// <param name="Source">Where the value comes from, shown next to the hint.</param>
/// <param name="SourceUrl">Link to the source.</param>
public sealed record FreezerRule(
    string Id, IReadOnlyList<string> Words, IReadOnlyList<string> Unless, int FrozenMonths, string Source, string SourceUrl);

/// <summary>The freezer hint of one frozen dish: its rule and the day it is best eaten by.</summary>
/// <param name="Rule">The matching rule.</param>
/// <param name="EatBy">Frozen date plus the rule's months: the last day of the source's quality time.</param>
/// <param name="Today">The day the hint is for.</param>
public sealed record FrozenHint(FreezerRule Rule, DateOnly EatBy, DateOnly Today)
{
    /// <summary>Days before <see cref="EatBy"/> from which the row says "eat it soon".</summary>
    public const int SoonDays = 7;

    /// <summary>Frozen longer than the rule's months.</summary>
    public bool TooLong => Today > EatBy;

    /// <summary>In the last week of the rule's time: eat it soon.</summary>
    public bool Soon => !TooLong && EatBy.DayNumber - Today.DayNumber < SoonDays;
}

/// <summary>Pure rule for the freezer hint (no I/O; today comes in as input).</summary>
public static class FreezerStorage
{
    /// <summary>
    /// The freezer hint of a frozen dish (<see cref="Freezer.IsDish"/>, frozen on its
    /// <see cref="PantryItem.Added"/> date); null for any other row or when no rule fits.
    /// </summary>
    public static FrozenHint? For(PantryItem item, IReadOnlyList<FreezerRule> rules, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(rules);
        return Freezer.IsDish(item) && RuleFor(item.Name, rules) is { } rule
            ? new FrozenHint(rule, item.Added.AddMonths(rule.FrozenMonths), today)
            : null;
    }

    /// <summary>
    /// The first rule for a dish title: a word matches and no unless word does, or the rule names
    /// no words (every other dish); null when none fits.
    /// </summary>
    public static FreezerRule? RuleFor(string? title, IReadOnlyList<FreezerRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules.FirstOrDefault(r =>
            (r.Words.Count == 0 || (!string.IsNullOrWhiteSpace(title) && r.Words.Any(w => TasteRule.Matches(w, title))))
            && !r.Unless.Any(u => TasteRule.Matches(u, title)));
    }
}
