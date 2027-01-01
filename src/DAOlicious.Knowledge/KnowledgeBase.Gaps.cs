using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Which questions the rating lists leave open for a line (ADR 0070).</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// Which rating lists do not know the line (ADR 0070), the one place that decides it:
    /// two questions, histamine and allergens (with lactose), each answered by its own lists.
    /// Histamine is known by a histamine entry (with alias, fish and compound-head fallbacks),
    /// allergens by a trait entry that states something or a checked allergen-free food; a
    /// checked neutral food answers both. One open question is a gap of its own kind; a line
    /// that answers neither, or has no name, is unknown.
    /// </summary>
    public KnowledgeGap GapOf(string canonicalName, string rawText)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return KnowledgeGapRule.Combine(ReadingsForGap(canonicalName, rawText).Select(GapOf));
    }

    /// <param name="canonicalName">The food.</param>
    /// <param name="rawText">The text its traits are read from.</param>
    /// <param name="line">The whole recipe line, which may say behind the food how it was changed.</param>
    private KnowledgeGap SingleGap(string canonicalName, string rawText, string line)
    {
        if (string.IsNullOrWhiteSpace(canonicalName))
        {
            return KnowledgeGap.Unknown;
        }

        canonicalName = additives.Resolve(canonicalName);
        if (neutral.Contains(canonicalName))
        {
            return KnowledgeGap.None;
        }

        // "Salz und Pfeffer": every food of a joined line must be known (JoinedFoods).
        if (Joined(canonicalName) is { Count: > 0 } parts)
        {
            return KnowledgeGapRule.Combine(parts.Select(p => AlternativesOf(p) is { } either
                ? KnowledgeGapRule.Combine(either.Select(a => SingleGap(a, a, line)))
                : SingleGap(p, p, line)).Append(PicklingGap(canonicalName)));
        }

        var (match, histamine, _) = Lookup(canonicalName, rawText, line);

        // Trait-less entries only guard against a wrong match ("drink", "brotaufstrich"), and a
        // lactose value alone says nothing about allergens: neither counts as checked. Nor does a
        // bake whose filling nobody knows ("Blubberstrudel"), nor what is next to a caviar of no known kind.
        var allergensChecked = !FilledFoods.LeavesFillingOpen(line) && !OtherCaviars.NamesUnknown(canonicalName) && (match.Entries.Any(e => e.States && !(e.Bake && match.OpenFilling) && !WildGameProducts.LeavesOpen(e.Key, canonicalName, line, w => allergenFree.AddsNothingForeign(w, []), IsCheckedForAllergens) && AnswersFor(e, line))
            || (allergenFree.Contains(NutritionalYeasts.Respell(FoodParts.Without(TraitNameOf(canonicalName, rawText))), line) && !SighiProfileRepository.NamesSnackFlavour(TraitMatcher.WithoutExclusions(canonicalName), line)));
        var histamineChecked = histamine is not null && !HasUnratedFoodAtMit(canonicalName, rawText) && !HasUnratedLastFoodOfPowder(canonicalName)
            && !LeavesMeatStateOpen(histamine, canonicalName, line) && !match.Entries.Any(BreadedDishes.LeavesHistamineOpen);
        return (histamineChecked, allergensChecked) switch
        {
            (true, true) => KnowledgeGap.None,
            (true, false) => KnowledgeGap.Allergens,
            (false, true) => KnowledgeGap.Histamine,
            _ => KnowledgeGap.Unknown,
        };
    }

    private bool IsCheckedForAllergens(string food) => GapOf(food, food) is KnowledgeGap.None or KnowledgeGap.Histamine;

    /// <summary>
    /// "Zwiebeln in Öl eingelegt" are pickles, and the lists rate the fresh onion: the histamine
    /// stays open, unless the line has the worst class anyway.
    /// </summary>
    private KnowledgeGap PicklingGap(string canonicalName) =>
        FoodInMedium.IsPickled(canonicalName)
            && Lookup(canonicalName, canonicalName).Histamine is { Class: not ToleranceClass.Avoid }
                ? KnowledgeGap.Histamine
                : KnowledgeGap.None;

    /// <summary>
    /// A bare name that only says what may be in it answers for the plain food. "Filet" stops
    /// answering at a drying, pickling or filling word anywhere in the line; a mixture nobody
    /// named ("Gemüse") at any word that is not known to add nothing, because too many ready
    /// products are called that ("im Teigmantel", "in Panade"). So does a name from another language
    /// ("Salmon"), whose dishes ("Salmon pie") the lists do not know.
    /// </summary>
    private bool AnswersFor(TraitEntry entry, string line) => entry switch
    {
        { Mixture: true } => allergenFree.AddsNothing(line, entry.Key),
        { Foreign: true } => allergenFree.AddsNothingForeign(line, FishNames(traits.Match(line))),
        _ => entry.Mode != TraitMatchMode.Name || entry.Contains != FoodTraits.None || !allergenFree.IsChanged(line),
    };

    /// <summary>
    /// "Cervelat vom Poulet" is as aged as any cervelat: the fresh meat it is made of, the last word of the
    /// name, must not rate it milder. Without a rating of the sausage the meat still warns ("Bratwürste vom
    /// Schwein"), but cannot say that the sausage is well tolerated.
    /// </summary>
    private HistamineProfile? HistamineOfSausageOrDish(TraitMatch match, string canonicalName, string? rawText)
    {
        var whole = HistamineInDish(match, canonicalName, rawText);
        return SausageNames.WithoutAnimalBehind(canonicalName, match.Entries) is not { } name
            ? whole
            : (HistamineInDish(match, name, rawText), whole) switch
            {
                (null, { Class: ToleranceClass.WellTolerated }) => null,
                ({ } sausage, { } meat) when sausage.Class == meat.Class => Worst([sausage, meat]),
                ({ } sausage, { } meat) => sausage.Class < meat.Class ? sausage : meat,
                (var sausage, _) => sausage ?? whole,
            };
    }

    /// <summary>
    /// Histamine of a name, open where the line says more about a foreign name than the lists know ("Trout with
    /// mustard"): the fish alone would rate the dish too mildly. The worst class stands, no matter what else is in it.
    /// </summary>
    private HistamineProfile? HistamineInDish(TraitMatch match, string canonicalName, string? rawText)
    {
        var histamine = HistamineOfName(canonicalName, match.Contains);
        if (histamine is { Class: ToleranceClass.Avoid } || !match.Entries.Any(e => e.Foreign || NamesFish(e)))
        {
            return histamine;
        }

        // A German name with the foreign one behind it ("Lachs (Salmon)") is rated by the German one.
        var named = traits.Match(canonicalName);
        var isForeign = named.Entries.Any(e => e.Foreign);

        // The parser drops what follows a comma, so how the fish is kept may stand in the line only ("salmon, smoked").
        if (named.Contains.HasFlag(FoodTraits.Fish)
            && (KeptForeignFish(canonicalName, match) ?? (isForeign ? KeptForeignFish(rawText ?? string.Empty, match) : null))
                is { Class: ToleranceClass.Avoid } kept)
        {
            return kept;
        }

        if (histamine is null || !isForeign)
        {
            return histamine;
        }

        if (allergenFree.AddsNothingForeign($"{canonicalName} {rawText}", FishNames(match)))
        {
            return WorstOfFish(histamine, match);
        }

        // Without the fish the rest of the name may still be known ("Trout curry").
        return HistamineOfName(canonicalName, match.Contains & ~FoodTraits.Fish) is { Class: ToleranceClass.Avoid } rest ? rest : null;
    }

    private HistamineProfile? KeptForeignFish(string text, TraitMatch match) =>
        ForeignFishStates.KeyOf(text, FishNames(match), allergenFree) is { } key ? sighi.HistamineOf(key) : null;

    /// <summary>
    /// A line that names several fish ("trout or salmon") goes by the strictest, one nobody listed included.
    /// </summary>
    private HistamineProfile? WorstOfFish(HistamineProfile whole, TraitMatch match)
    {
        List<HistamineProfile?> all = [whole, .. match.Entries.Where(NamesFish).Select(e => HistamineOfName(e.Key, e.Contains))];
        var worst = Worst([.. all.OfType<HistamineProfile>()]);
        return all.Contains(null) && worst.Class != ToleranceClass.Avoid ? null : worst;
    }

    /// <summary>
    /// The names a foreign fish may stand next to and still be all there is: the other fish of the line, in any
    /// language ("Lachs (Salmon)", "cod or haddock").
    /// </summary>
    private static IReadOnlyCollection<string> FishNames(TraitMatch match) =>
        [.. match.Entries.Where(e => e.Foreign || NamesFish(e)).Select(e => e.Key)];

    private static bool NamesFish(TraitEntry entry) => entry.Contains.HasFlag(FoodTraits.Fish);

    /// <inheritdoc />
    public bool LeavesFoodOpen(string canonicalName, string rawText)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return ReadingsOf(canonicalName, rawText).Any(reading =>
        {
            var (name, line) = OfferedFreeWords.Drop(reading.Name, reading.Line);
            return Lookup(name, line).Match.Entries.Any(e =>
                e.Mode == TraitMatchMode.Name && e.Contains == FoodTraits.None && e.MayContain != FoodTraits.None);
        });
    }
}
