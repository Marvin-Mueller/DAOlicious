namespace DAOlicious.Domain;

/// <summary>What the ingest could read from a product's label (ADR 0032, item 3).</summary>
public enum ProductState
{
    /// <summary>A German ingredient list was found and every line was rated.</summary>
    Ok = 0,

    /// <summary>The product is known but has no ingredient list.</summary>
    NoIngredients = 1,

    /// <summary>The product has an ingredient list, but not in German.</summary>
    OtherLanguage = 2,

    /// <summary>Open Food Facts does not know the barcode.</summary>
    NotFound = 3,
}

/// <summary>One ingredient of the label, as the ingest split it.</summary>
/// <param name="Raw">The ingredient as printed.</param>
/// <param name="CanonicalName">Its canonical name (knowledge base key).</param>
/// <param name="Nested">True for an ingredient inside the brackets of the line before it.</param>
public sealed record ProductLabelLine(string Raw, string CanonicalName, bool Nested);

/// <summary>The stored facts of one product that the answer is computed from.</summary>
/// <param name="State">What the ingest could read.</param>
/// <param name="Lines">The label's lines in label order.</param>
/// <param name="Flags">Flags of the potentially problematic lines (every line load-bearing).</param>
/// <param name="Unknown">Canonical names the knowledge base does not know.</param>
/// <param name="Traces">Traits of the "may contain" list.</param>
public sealed record ProductFacts(
    ProductState State,
    IReadOnlyList<ProductLabelLine> Lines,
    IReadOnlyList<FlaggedIngredient> Flags,
    IReadOnlyCollection<string> Unknown,
    FoodTraits Traces);

/// <summary>
/// The answer for a scanned product and the people of "Today for" (ADR 0032, item 4 and 6):
/// a traffic light, or "not sure" with what is missing. Pure: compares stored flags with the
/// settings through <see cref="VerdictRule"/>, no knowledge base, no network.
/// </summary>
/// <param name="Verdict">The light; null = not sure (never Green on missing data).</param>
/// <param name="State">What the ingest could read; anything but <see cref="ProductState.Ok"/> is not sure.</param>
/// <param name="Missing">Label lines that were not recognised, as printed.</param>
/// <param name="Problems">Flags that are problematic for at least one person (label order).</param>
/// <param name="AvoidedTraces">"May contain" traits someone avoids; shown as their own line.</param>
/// <param name="Lifted">
/// Flags that would count but are only a small amount per serving by the label order, for someone
/// who marked small amounts as fine (ADR 0032 item 5, stage 13d): they make the answer Yellow.
/// </param>
/// <param name="CountedTraces">
/// "May contain" traits that someone avoids even as traces (<see cref="IntoleranceSettings.TracesToo"/>):
/// they make the answer Red, whatever the list says (ADR 0032 item 6). Empty for everyone else.
/// </param>
/// <param name="GlutenMayBeWheat">
/// The label names traces of gluten without saying wheat, and someone avoids wheat only.
/// </param>
public sealed record ProductAnswer(
    Verdict? Verdict,
    ProductState State,
    IReadOnlyList<string> Missing,
    IReadOnlyList<FlaggedIngredient> Problems,
    FoodTraits AvoidedTraces,
    IReadOnlyList<FlaggedIngredient> Lifted,
    FoodTraits CountedTraces = FoodTraits.None,
    bool GlutenMayBeWheat = false)
{
    /// <summary>True when the answer is a traffic light.</summary>
    public bool IsKnown => Verdict is not null;

    /// <summary>
    /// The answer for the audience. A problem someone has wins over unrecognised lines (one known
    /// problem is enough); otherwise any unrecognised line makes it "not sure". A compound
    /// ingredient ("Gewürze (Pfeffer, Muskat)") whose bracketed lines are all recognised does not
    /// count as missing itself: its contents are known. Without problems and missing lines, a line
    /// that counts only because of a small amount per serving makes it Yellow, not Green: the
    /// amount holds for the producer's serving, so more than one serving can be too much.
    /// A trace that someone avoids even as a trace is a known problem too: the answer is Red,
    /// also when the list is missing or not recognised.
    /// </summary>
    public static ProductAnswer For(ProductFacts facts, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(audience);
        return Rate(facts, audience) with { GlutenMayBeWheat = TraceRule.GlutenMayBeWheat(facts.Traces, audience) };
    }

    private static ProductAnswer Rate(ProductFacts facts, IReadOnlyList<IntoleranceSettings> audience)
    {
        var (traces, counted) = TraceRule.For(facts.Traces, audience);
        if (facts.State != ProductState.Ok || facts.Lines.Count == 0)
        {
            // An "ok" row without lines (broken data) is as unknown as a missing list.
            var state = facts.State == ProductState.Ok ? ProductState.NoIngredients : facts.State;
            Verdict? traceLight = counted != FoodTraits.None ? Domain.Verdict.Red : null;
            return new ProductAnswer(traceLight, state, [], [], traces, [], counted);
        }

        if (counted != FoodTraits.None)
        {
            var listed = facts.Flags.Where(f => VerdictRule.IsProblematicForAny(f, audience)).ToList();
            return new ProductAnswer(Domain.Verdict.Red, ProductState.Ok, MissingLines(facts.Lines, facts.Unknown), listed, traces, [], counted);
        }

        var problems = facts.Flags.Where(f => VerdictRule.IsProblematicForAny(f, audience)).ToList();
        var missing = MissingLines(facts.Lines, facts.Unknown);
        if (problems.Count > 0)
        {
            var verdict = VerdictRule.Evaluate(facts.Flags, audience).Verdict;
            return new ProductAnswer(verdict, ProductState.Ok, missing, problems, traces, []);
        }

        if (missing.Count > 0)
        {
            return new ProductAnswer(null, ProductState.Ok, missing, [], traces, []);
        }

        var lifted = facts.Flags.Where(f => VerdictRule.IsLiftedBySmallAmount(f, audience)).ToList();
        var light = lifted.Count > 0 ? Domain.Verdict.Yellow : Domain.Verdict.Green;
        return new ProductAnswer(light, ProductState.Ok, [], [], traces, lifted);
    }

    /// <summary>Unrecognised lines, without compound parents whose contents are all known.</summary>
    private static List<string> MissingLines(IReadOnlyList<ProductLabelLine> lines, IReadOnlyCollection<string> unknown)
    {
        var unknownNames = unknown.ToHashSet(StringComparer.Ordinal);
        var missing = new List<string>();
        for (var i = 0; i < lines.Count; i++)
        {
            if (!unknownNames.Contains(lines[i].CanonicalName) || HasKnownContents(lines, i, unknownNames))
            {
                continue;
            }

            missing.Add(lines[i].Raw);
        }

        return missing;
    }

    /// <summary>True when the line at <paramref name="index"/> has bracketed lines and all of them are known.</summary>
    private static bool HasKnownContents(IReadOnlyList<ProductLabelLine> lines, int index, HashSet<string> unknown)
    {
        if (lines[index].Nested)
        {
            return false;
        }

        var contents = lines.Skip(index + 1).TakeWhile(l => l.Nested).ToList();
        return contents.Count > 0 && contents.All(l => !unknown.Contains(l.CanonicalName));
    }
}
