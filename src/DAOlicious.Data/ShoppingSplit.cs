namespace DAOlicious.Data;

/// <summary>
/// One person's part of a shared trip (docs/features/shopping-together.md): the departments they walk in one
/// market (42b), or the markets they go to when the trip spans several (42c).
/// </summary>
/// <param name="PersonId">Id of the person (profile) who shops this part.</param>
/// <param name="Departments">Department keys of this part, in walking order (<see cref="ShoppingDepartments"/>); empty in a split by market.</param>
/// <param name="Markets">Market ids of this part, in trip order; null in a split by department.</param>
public sealed record ShoppingPart(string PersonId, IReadOnlyList<string> Departments, IReadOnlyList<string>? Markets = null);

/// <summary>
/// Splits a trip between the people shopping along (wishes 42b and 42c, docs/features/shopping-together.md).
/// Parts are departments, because the list is grouped by them: each person walks one contiguous
/// stretch of the store in its walking order, balanced by open line count. Pure and
/// deterministic: same input, same split; ties go to the earlier person.
/// </summary>
public static class ShoppingSplit
{
    /// <summary>
    /// The suggested split: the departments with open lines (<paramref name="openByDepartment"/>,
    /// already in walking order, departments without open lines left out by the caller) cut into
    /// one contiguous run per person so that the largest part is as small as possible. Where a
    /// department could go to either of two neighbours without making the largest part larger,
    /// the earlier person takes it. People without anything left get an empty part (more people
    /// than departments). Duplicate or blank person ids count once; no people gives no parts.
    /// </summary>
    /// <param name="people">Person ids in the order they were picked (this device's person first).</param>
    /// <param name="openByDepartment">Department key and its open line count, in walking order.</param>
    public static IReadOnlyList<ShoppingPart> Suggest(
        IReadOnlyList<string> people, IReadOnlyList<(string Department, int Open)> openByDepartment)
    {
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(openByDepartment);
        List<string> shoppers = [.. people.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.Ordinal)];
        if (shoppers.Count == 0)
        {
            return [];
        }

        List<(string Department, int Open)> departments = [.. openByDepartment
            .Where(d => !string.IsNullOrWhiteSpace(d.Department))
            .DistinctBy(d => d.Department, StringComparer.Ordinal)
            .Select(d => (d.Department, Math.Max(0, d.Open)))];
        var limit = SmallestLargestPart([.. departments.Select(d => d.Open)], shoppers.Count);

        List<ShoppingPart> parts = [];
        var next = 0;
        for (var p = 0; p < shoppers.Count; p++)
        {
            var load = 0;
            List<string> taken = [];
            // Take as much as fits under the limit, but leave one department for each person after
            // while there are enough (everyone walks a stretch of their own); the last takes the rest.
            var after = shoppers.Count - p - 1;
            while (next < departments.Count
                && (after == 0 || load + departments[next].Open <= limit)
                && (departments.Count - next - 1 >= after || departments.Count < shoppers.Count || taken.Count == 0))
            {
                load += departments[next].Open;
                taken.Add(departments[next].Department);
                next++;
            }

            parts.Add(new ShoppingPart(shoppers[p], taken));
        }

        return parts;
    }

    /// <summary>
    /// The suggested split when the trip spans several markets (wish 42c): parts are markets,
    /// cut in trip order into one contiguous run per person, balanced by open line count, exactly
    /// as <see cref="Suggest"/> cuts departments. The first person (who started) gets the current
    /// market, so lines bought anywhere, which join it, stay with them.
    /// </summary>
    /// <param name="people">Person ids in the order they were picked (this device's person first).</param>
    /// <param name="openByMarket">Market id and its open line count, in trip order, markets without open lines left out.</param>
    public static IReadOnlyList<ShoppingPart> SuggestMarkets(
        IReadOnlyList<string> people, IReadOnlyList<(string Market, int Open)> openByMarket) =>
        [.. Suggest(people, openByMarket).Select(p => new ShoppingPart(p.PersonId, [], p.Departments))];

    /// <summary>
    /// Whether a trip splits by market (wish 42c): at least two of its markets have open lines.
    /// With one market, or all open lines in one of them, the split is by department in that market.
    /// </summary>
    public static bool ByMarket(IReadOnlyList<(string Market, int Open)> openByMarket)
    {
        ArgumentNullException.ThrowIfNull(openByMarket);
        return openByMarket.Where(m => m.Open > 0).Select(m => m.Market).Distinct(StringComparer.Ordinal).Count() >= 2;
    }

    /// <summary>
    /// Moves <paramref name="market"/> to the next person in a split by market, as a tap on its
    /// chip does; the receiving part keeps trip order (<paramref name="trip"/>). Same rules as
    /// <see cref="Move"/>.
    /// </summary>
    public static IReadOnlyList<ShoppingPart> MoveMarket(IReadOnlyList<ShoppingPart> parts, string? market, IReadOnlyList<string> trip)
    {
        ArgumentNullException.ThrowIfNull(trip);
        return MoveKey(parts, market, p => p.Markets ?? [], (p, keys) => p with
        {
            Markets = [.. keys.Distinct(StringComparer.Ordinal).OrderBy(k => TripRank(k, trip)).ThenBy(k => k, StringComparer.Ordinal)],
        });
    }

    /// <summary>
    /// Who goes to <paramref name="market"/> in a split by market. A market nobody has (added to
    /// the trip after the start) belongs to the first person, who started; null without parts.
    /// </summary>
    public static string? MarketOwner(IReadOnlyList<ShoppingPart> parts, string? market)
    {
        ArgumentNullException.ThrowIfNull(parts);
        return parts.FirstOrDefault(p => market is not null && (p.Markets ?? []).Contains(market, StringComparer.Ordinal))?.PersonId
            ?? (parts.Count > 0 ? parts[0].PersonId : null);
    }

    /// <summary>
    /// The markets the part at <paramref name="index"/> shows on the trip card: its markets that
    /// are still on the trip, in trip order; the first part also takes the trip's markets nobody has.
    /// </summary>
    public static IReadOnlyList<string> MarketsOf(IReadOnlyList<ShoppingPart> parts, int index, IReadOnlyList<string> trip)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(trip);
        return index < 0 || index >= parts.Count ? []
            : [.. trip.Where(m => MarketOwner(parts, m) == parts[index].PersonId)];
    }

    private static int TripRank(string market, IReadOnlyList<string> trip)
    {
        for (var i = 0; i < trip.Count; i++)
        {
            if (string.Equals(trip[i], market, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return int.MaxValue;
    }

    /// <summary>
    /// Moves <paramref name="department"/> to the next person (the last person's goes to the
    /// first), as a tap on its chip in the sheet does. The receiving part keeps walking order
    /// (<paramref name="walkingOrder"/>, null: the default order). A department nobody has goes
    /// to the first person; an unknown or blank key or no parts changes nothing.
    /// </summary>
    public static IReadOnlyList<ShoppingPart> Move(
        IReadOnlyList<ShoppingPart> parts, string? department, IReadOnlyList<string>? walkingOrder = null) =>
        MoveKey(parts, department, p => p.Departments, (p, keys) => p with { Departments = InOrder(keys, walkingOrder) });

    /// <summary>The move of one key (department or market) to the next part, shared by <see cref="Move"/> and <see cref="MoveMarket"/>.</summary>
    private static IReadOnlyList<ShoppingPart> MoveKey(
        IReadOnlyList<ShoppingPart> parts,
        string? key,
        Func<ShoppingPart, IReadOnlyList<string>> keysOf,
        Func<ShoppingPart, List<string>, ShoppingPart> withKeys)
    {
        ArgumentNullException.ThrowIfNull(parts);
        if (parts.Count == 0 || string.IsNullOrWhiteSpace(key))
        {
            return parts;
        }

        var from = -1;
        for (var i = 0; i < parts.Count; i++)
        {
            if (keysOf(parts[i]).Contains(key, StringComparer.Ordinal))
            {
                from = i;
                break;
            }
        }

        var to = from < 0 ? 0 : (from + 1) % parts.Count;
        return to == from ? parts : [.. parts.Select((part, i) => i switch
        {
            _ when i == from => withKeys(part, [.. keysOf(part).Where(k => k != key)]),
            _ when i == to => withKeys(part, [.. keysOf(part), key]),
            _ => part,
        })];
    }

    /// <summary>The person whose part holds <paramref name="department"/>; null when nobody has it.</summary>
    public static string? OwnerOf(IReadOnlyList<ShoppingPart> parts, string? department)
    {
        ArgumentNullException.ThrowIfNull(parts);
        return department is null ? null
            : parts.FirstOrDefault(p => p.Departments.Contains(department, StringComparer.Ordinal))?.PersonId;
    }

    private static List<string> InOrder(IEnumerable<string> departments, IReadOnlyList<string>? walkingOrder) =>
        [.. departments.Distinct(StringComparer.Ordinal).OrderBy(d => ShoppingDepartments.Rank(d, walkingOrder)).ThenBy(d => d, StringComparer.Ordinal)];

    /// <summary>
    /// The smallest possible largest part when <paramref name="loads"/> are cut into at most
    /// <paramref name="people"/> contiguous runs (binary search over the answer; a handful of
    /// departments, so this is cheap).
    /// </summary>
    private static int SmallestLargestPart(List<int> loads, int people)
    {
        if (loads.Count == 0)
        {
            return 0;
        }

        int low = loads.Max(), high = loads.Sum();
        while (low < high)
        {
            var mid = low + ((high - low) / 2);
            if (RunsNeeded(loads, 0, mid) <= people)
            {
                high = mid;
            }
            else
            {
                low = mid + 1;
            }
        }

        return low;
    }

    /// <summary>How many contiguous runs of at most <paramref name="limit"/> the loads need, greedily.</summary>
    private static int RunsNeeded(List<int> loads, int from, int limit)
    {
        var runs = 1;
        var load = 0;
        for (var i = from; i < loads.Count; i++)
        {
            if (load + loads[i] > limit)
            {
                runs++;
                load = 0;
            }

            load += loads[i];
        }

        return runs;
    }
}
