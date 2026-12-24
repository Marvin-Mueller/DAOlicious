namespace DAOlicious.Domain;

/// <summary>
/// A saved selection of people who usually eat together (e.g. "Haushalt").
/// Purely a shortcut for choosing the audience: the verdict for a group is the
/// verdict for its members via <see cref="VerdictRule.Evaluate(IReadOnlyList{FlaggedIngredient}, IReadOnlyList{IntoleranceSettings})"/>.
/// At most one group is the default, used when nobody was chosen for today.
/// </summary>
/// <param name="Id">Stable id, always starting with <see cref="IdPrefix"/>.</param>
/// <param name="Name">Display name.</param>
/// <param name="MemberIds">Ids of <see cref="PersonProfile"/>s; unknown ids are ignored when resolving.</param>
/// <param name="IsDefault">True for the household's default group.</param>
public sealed record CookingGroup(string Id, string Name, IReadOnlyList<string> MemberIds, bool IsDefault = false)
{
    /// <summary>Prefix that keeps group ids distinct from person ids in one selection key.</summary>
    public const string IdPrefix = "g-";

    /// <summary>
    /// The group that says who is in the household: the default one, as long as somebody in it still
    /// exists. Groups keep the ids of deleted people, and a group of nobody must not decide.
    /// </summary>
    public static CookingGroup? Household(IEnumerable<CookingGroup> groups, IEnumerable<PersonProfile> people) =>
        groups.FirstOrDefault(g => g.IsDefault && people.Any(p => p.Guest is null && g.MemberIds.Contains(p.Id)));
}
