using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// Foods the line names at a cut of meat that nothing rated: the parser drops a phrase with the food in it ("Hüftsteak, in
/// Tomatensauce", "Schweinelende ohne Knochen – Kasseler"), so the cut would pass for the whole line.
/// </summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// Fish is a certain allergen of the line, wherever it stands, so its histamine counts as certainly. Any other food only
    /// leaves the line open, see <see cref="LosesAFood"/>.
    /// </summary>
    private IntoleranceProfile? WithLostFish(IntoleranceProfile? profile, string name, string line)
    {
        if (profile is null || !profile.Contains.HasFlag(FoodTraits.Fish))
        {
            return profile;
        }

        var fish = LostFoods(profile.Histamine, name, line).Where(f => f.IsFish).Select(f => f.Histamine).OfType<HistamineProfile>().ToList();
        return fish.Count == 0 ? profile : profile with { Histamine = Worst([.. fish, profile.Histamine]) };
    }

    /// <summary>Whether a food of the line, or a kept product the lists do not rate, is worse than everything that went into its rating.</summary>
    private bool LosesAFood(Reading reading, string name, string line) =>
        NamesAnUnclearCut(name) && ProfileOf(reading) is { } profile && LostFoods(profile.Histamine, name, line).Any();

    private bool NamesAnUnclearCut(string name) => UnclearCutsIn(name).Any();

    private IEnumerable<string> UnclearCutsIn(string name) =>
        FoodsNamedIn(name).SelectMany(RatedMeatsIn).Where(meat => SighiProfileRepository.NeedsAClearLine(OrganicApart(meat)));

    /// <summary>The foods the rating saw. What stands behind "ohne" is not among them.</summary>
    private IEnumerable<string> FoodsNamedIn(string name)
    {
        var plain = WithPlainHyphens(name);
        return Joined(plain) is { Count: > 0 } parts ? parts.SelectMany(p => p.Split(Or)) : plain.Split(Or);
    }

    private IEnumerable<(HistamineProfile? Histamine, bool IsFish)> LostFoods(HistamineProfile rated, string name, string line)
    {
        if (rated.Class == ToleranceClass.Avoid)
        {
            yield break;
        }

        line = WithPlainHyphens(line);
        var seen = string.Join(' ', FoodsNamedIn(name).Select(f => LeftOut().Replace(f, string.Empty)));
        foreach (var word in UnclearCutsIn(name).SelectMany(meat => WordsAround(line, meat)).Where(w => w.PartAt > 0 && !RuledOut().IsMatch(w.InFront)).DistinctBy(w => w.Text))
        {
            if (IsNamedIn(seen, word.Text))
            {
                continue;
            }

            // "zum Sauerbraten", "für Pastrami" is what the fresh cut becomes.
            var (match, own, _) = Lookup(word.Text, word.Text);
            if (own is null ? IsKeptProduct(word.Text) && !ForPurpose().IsMatch(word.InFront) && !NotInTheLine().IsMatch(word.InFront) : own.Class < rated.Class)
            {
                yield return (own, match.Contains.HasFlag(FoodTraits.Fish));
            }
        }
    }

    /// <summary>"Tomaten" arrives as "tomate".</summary>
    private static bool IsNamedIn(string name, string word) =>
        LineWord().Matches(name).Any(w =>
            word.StartsWith(w.Value, StringComparison.OrdinalIgnoreCase) && word.Length - w.Value.Length <= 2);
}
