using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// The knowledge base for one recipe whose title, or else the portal's categories, name a
/// single meat species ("Hähnchen-Curry", category "Geflügel"): a generic cut or mince in its lines ("Brustfilet", "Hackfleisch") is
/// that species instead of "may be pork, may be mammal meat" (<see cref="MeatKinds.Settle"/>).
/// Everything else is the plain knowledge base. Ingest only, like <see cref="KnowledgeBase"/>.
/// </summary>
/// <param name="knowledge">The knowledge base.</param>
/// <param name="traits">Its trait matcher, which knows which lines are generic meat.</param>
/// <param name="species">Kinds of meat of the recipe's species (<see cref="TraitMatcher.SpeciesOfRecipe"/>).</param>
public sealed class RecipeTitleKnowledge(KnowledgeBase knowledge, TraitMatcher traits, FoodTraits species)
    : IIntoleranceProfileLookup, ISubstitutionLookup
{
    /// <inheritdoc />
    public IntoleranceProfile? LookupProfile(string canonicalName) => LookupProfile(canonicalName, string.Empty);

    /// <inheritdoc />
    public IntoleranceProfile? LookupProfile(string canonicalName, string rawText)
    {
        var profile = knowledge.LookupProfile(canonicalName, rawText);
        if (profile is null || !traits.SettlesByTitle(canonicalName, rawText))
        {
            return profile;
        }

        var (contains, may) = MeatKinds.Settle(profile.Contains, profile.MayContain, species);
        return profile with { Contains = contains, MayContain = may };
    }

    /// <inheritdoc />
    public string DisplayName(string canonicalName) => knowledge.DisplayName(canonicalName);

    /// <inheritdoc />
    public string DisplayName(string canonicalName, string rawText) => knowledge.DisplayName(canonicalName, rawText);

    /// <inheritdoc />
    public KnowledgeGap GapOf(string canonicalName, string rawText) => knowledge.GapOf(canonicalName, rawText);

    /// <inheritdoc />
    public bool LeavesFoodOpen(string canonicalName, string rawText) => knowledge.LeavesFoodOpen(canonicalName, rawText);

    /// <inheritdoc />
    public Substitution? Find(string canonicalName, CookingContext context) => knowledge.Find(canonicalName, context);

    /// <summary>
    /// The knowledge base's candidates; for a settled line, "check the label" only for what the
    /// line still leaves open (the species is no longer on the label to check).
    /// </summary>
    public IReadOnlyList<Substitution> FindAll(string canonicalName, string rawText, CookingContext context)
    {
        var all = knowledge.FindAll(canonicalName, rawText, context);
        return !traits.SettlesByTitle(canonicalName, rawText ?? string.Empty) ? all : [.. all
            .Select(s => s is { LabelCheck: true, Fixes: { } f } ? s with { Fixes = f with { Traits = f.Traits & ~MeatKinds.All } } : s)
            .Where(s => !s.LabelCheck || s.Fixes?.Traits is not (null or FoodTraits.None))];
    }
}
