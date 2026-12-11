namespace DAOlicious.Data;

/// <summary>
/// One market's part of the shopping list (48b, docs/features/multi-market-trip.md point 4).
/// </summary>
/// <param name="MarketId">The market; null for lines bought anywhere when no market is on the trip.</param>
/// <param name="OnTrip">The market is one of the trip's stops; false for lines of a market not on the round.</param>
/// <param name="Lines">The section's lines, open first, in the market's own walking order.</param>
/// <param name="Groups">The same lines grouped by department in that walking order.</param>
public sealed record ShoppingSection(
    string? MarketId,
    bool OnTrip,
    IReadOnlyList<ShoppingLine> Lines,
    IReadOnlyList<(string Department, IReadOnlyList<ShoppingLine> Lines)> Groups)
{
    /// <summary>Lines still to buy in this section.</summary>
    public int Open => Lines.Count(l => !l.Done);
}

/// <summary>
/// Splits the merged list into one section per market (pure, runtime path). With at most one
/// market involved (on the trip or on a line) there is a single section and the list looks as
/// before; otherwise the trip's markets come in trip order, lines bought "anywhere" join the
/// current (first) market, and markets that carry lines but are not on the trip come last.
/// </summary>
public static class ShoppingSections
{
    /// <summary>
    /// Sections for <paramref name="lines"/> on a trip through <paramref name="trip"/> (current
    /// market first). <paramref name="walkingOrder"/> gives a market's own department order
    /// (null: the default). Empty sections are left out, except the current market's when
    /// the list has no other section. With <paramref name="known"/> (the household's markets), a
    /// line whose market is no longer one of them counts as bought anywhere. <paramref name="within"/>
    /// orders a market's lines inside each department (learnt positions and aisles, ADR 0079).
    /// </summary>
    public static IReadOnlyList<ShoppingSection> Build(
        IReadOnlyList<ShoppingLine> lines,
        IReadOnlyList<string> trip,
        Func<string?, IReadOnlyList<string>?> walkingOrder,
        IReadOnlySet<string>? known = null,
        Func<string?, WalkSort>? within = null)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(walkingOrder);
        within ??= _ => WalkSort.None;
        if (known is not null)
        {
            lines = [.. lines.Select(l => l.MarketId is { } m && !known.Contains(m) ? l with { MarketId = null } : l)];
        }

        var stops = trip.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToList();
        var current = stops.FirstOrDefault();
        var offTrip = lines
            .Select(l => l.MarketId)
            .OfType<string>()
            .Where(id => id.Trim().Length > 0 && !stops.Contains(id, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (stops.Count + offTrip.Count <= 1)
        {
            // One market or none: the list as it always was.
            var only = current ?? offTrip.FirstOrDefault();
            return [Section(only, onTrip: current is not null, lines, walkingOrder, within)];
        }

        bool AnywhereOrAt(ShoppingLine line, string? market)
        {
            return string.Equals(line.MarketId, market, StringComparison.Ordinal)
                || (market == current && string.IsNullOrWhiteSpace(line.MarketId));
        }

        List<ShoppingSection> sections = [];
        if (current is null)
        {
            // Lines for other markets but no trip: what can be bought anywhere comes first.
            var anywhere = lines.Where(l => string.IsNullOrWhiteSpace(l.MarketId)).ToList();
            if (anywhere.Count > 0)
            {
                sections.Add(Section(null, onTrip: false, anywhere, walkingOrder, within));
            }
        }

        foreach (var stop in stops)
        {
            var mine = lines.Where(l => AnywhereOrAt(l, stop)).ToList();
            if (mine.Count > 0)
            {
                sections.Add(Section(stop, onTrip: true, mine, walkingOrder, within));
            }
        }

        foreach (var market in offTrip)
        {
            sections.Add(Section(market, onTrip: false, [.. lines.Where(l => l.MarketId == market)], walkingOrder, within));
        }

        return sections;
    }

    private static ShoppingSection Section(
        string? market, bool onTrip, IReadOnlyList<ShoppingLine> lines,
        Func<string?, IReadOnlyList<string>?> walkingOrder, Func<string?, WalkSort> within)
    {
        var order = walkingOrder(market);
        var ordered = ShoppingList.InWalkingOrder(lines, order, within(market));
        return new ShoppingSection(market, onTrip, ordered, ShoppingList.ByDepartment(ordered, order));
    }
}
