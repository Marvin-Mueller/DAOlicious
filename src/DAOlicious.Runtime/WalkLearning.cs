using System.Globalization;

namespace DAOlicious.Data;

/// <summary>One line ticked off during a trip (ADR 0079).</summary>
/// <param name="MarketId">Market the line was bought at; empty when no market was chosen.</param>
/// <param name="Item">Merge key of the line (<see cref="ShoppingList.KeyOf"/>).</param>
/// <param name="Department">The line's department key when it was ticked.</param>
/// <param name="At">When it was ticked, on the server's clock (the device sends how long ago).</param>
public sealed record WalkTick(string MarketId, string Item, string Department, DateTimeOffset At);

/// <summary>What the household's trips through one market taught (ADR 0079).</summary>
/// <param name="Trips">Trips that counted (enough lines, long enough).</param>
/// <param name="Items">Item key -> position in the walk, 0 = at the entrance, 1 = at the checkout.</param>
/// <param name="Departments">Learned department order (complete), or null while too few trips say anything.</param>
public sealed record LearnedWalk(int Trips, IReadOnlyDictionary<string, double> Items, IReadOnlyList<string>? Departments)
{
    /// <summary>Nothing learned yet.</summary>
    public static LearnedWalk None { get; } = new(0, new Dictionary<string, double>(StringComparer.Ordinal), null);
}

/// <summary>
/// How lines are ordered inside a department: learned positions first, then the aisle the
/// household wrote down, then as they were (ADR 0079).
/// </summary>
/// <param name="Positions">Item key -> position in the walk (0..1).</param>
/// <param name="Aisles">Item key -> aisle written down for the market ("4", "Kühlregal").</param>
public sealed record WalkSort(IReadOnlyDictionary<string, double> Positions, IReadOnlyDictionary<string, string> Aisles)
{
    /// <summary>No positions, no aisles: the lines keep their order.</summary>
    public static WalkSort None { get; } = new(
        new Dictionary<string, double>(StringComparer.Ordinal), new Dictionary<string, string>(StringComparer.Ordinal));

    /// <summary>Sort key of an item inside its department: position (unknown last), then aisle number.</summary>
    internal (double Position, int Aisle) KeyOf(string item) =>
        (Positions.TryGetValue(item, out var p) ? p : double.MaxValue,
         Aisles.TryGetValue(item, out var a) ? WalkLearning.AisleNumber(a) : int.MaxValue);
}

/// <summary>
/// Learns a market's walking order from the order and timing of ticks (ADR 0079). Pure and
/// cheap: a few hundred stored ticks are read per page render, nothing is guessed from names.
/// </summary>
public static class WalkLearning
{
    /// <summary>A pause longer than this starts a new trip.</summary>
    public static readonly TimeSpan Gap = TimeSpan.FromMinutes(20);

    /// <summary>A trip shorter than this is ticking at home, not walking a store.</summary>
    public static readonly TimeSpan MinSpan = TimeSpan.FromMinutes(2);

    /// <summary>Fewest different lines a trip needs to say anything about an order.</summary>
    public const int MinItems = 3;

    /// <summary>Only the latest trips count; a store that was rebuilt is learnt again.</summary>
    public const int MaxTrips = 8;

    /// <summary>Weight of each older trip relative to the next newer one.</summary>
    public const double Decay = 0.75;

    /// <summary>Trips needed before the departments are reordered (items move after one).</summary>
    public const int MinTripsForDepartments = 2;

    /// <summary>
    /// Splits one market's ticks into trips (a pause longer than <see cref="Gap"/> ends one),
    /// oldest first, keeping the first tick per item and only trips that count.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<WalkTick>> Trips(IEnumerable<WalkTick> ticks)
    {
        ArgumentNullException.ThrowIfNull(ticks);
        List<IReadOnlyList<WalkTick>> trips = [];
        List<WalkTick> current = [];
        foreach (var tick in ticks.OrderBy(t => t.At))
        {
            if (current.Count > 0 && tick.At - current[^1].At > Gap)
            {
                Close(current, trips);
                current = [];
            }

            current.Add(tick);
        }

        Close(current, trips);
        return trips;
    }

    /// <summary>
    /// The walk learnt from one market's ticks. A line's position in a trip blends its place in
    /// the order with the share of the trip's time passed when it was ticked, so a long stop at
    /// the counter does not push everything after it to the end, and two lines ticked seconds
    /// apart stay close. Newer trips weigh more (<see cref="Decay"/>).
    /// </summary>
    public static LearnedWalk Learn(IEnumerable<WalkTick> ticks)
    {
        var trips = Trips(ticks).TakeLast(MaxTrips).ToList();
        if (trips.Count == 0)
        {
            return LearnedWalk.None;
        }

        var items = new Dictionary<string, (double Sum, double Weight)>(StringComparer.Ordinal);
        var departments = new Dictionary<string, (double Sum, double Weight)>(StringComparer.Ordinal);
        for (var age = 0; age < trips.Count; age++)
        {
            var trip = trips[trips.Count - 1 - age];
            var weight = Math.Pow(Decay, age);
            var span = (trip[^1].At - trip[0].At).TotalSeconds;
            for (var i = 0; i < trip.Count; i++)
            {
                var place = (double)i / (trip.Count - 1);
                var time = (trip[i].At - trip[0].At).TotalSeconds / span;
                var position = (place + time) / 2;
                Add(items, trip[i].Item, position, weight);
                var department = ShoppingDepartments.Normalize(trip[i].Department);
                if (department != ShoppingDepartments.Other)
                {
                    Add(departments, department, position, weight);
                }
            }
        }

        return new LearnedWalk(
            trips.Count,
            items.ToDictionary(p => p.Key, p => p.Value.Sum / p.Value.Weight, StringComparer.Ordinal),
            trips.Count >= MinTripsForDepartments && departments.Count >= 2
                ? DepartmentOrder(departments.ToDictionary(p => p.Key, p => p.Value.Sum / p.Value.Weight, StringComparer.Ordinal))
                : null);
    }

    /// <summary>
    /// Positions for sorting: the learnt ones, and for an item never ticked here but written down
    /// for an aisle, the mean position of the learnt items in the same aisle.
    /// </summary>
    public static WalkSort Sort(LearnedWalk learned, IReadOnlyDictionary<string, string> aisles)
    {
        ArgumentNullException.ThrowIfNull(learned);
        ArgumentNullException.ThrowIfNull(aisles);
        var positions = new Dictionary<string, double>(learned.Items, StringComparer.Ordinal);
        var byAisle = aisles
            .Where(a => learned.Items.ContainsKey(a.Key))
            .GroupBy(a => Aisle(a.Value), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Average(a => learned.Items[a.Key]), StringComparer.OrdinalIgnoreCase);
        foreach (var (item, aisle) in aisles)
        {
            if (!positions.ContainsKey(item) && byAisle.TryGetValue(Aisle(aisle), out var mean))
            {
                positions[item] = mean;
            }
        }

        return new WalkSort(positions, aisles);
    }

    /// <summary>An aisle as written down, trimmed to single spaces; empty for nothing.</summary>
    public static string Aisle(string? text) =>
        string.Join(' ', (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    /// <summary>The first number in an aisle ("4", "Gang 12b" -> 12), or int.MaxValue for none.</summary>
    public static int AisleNumber(string? aisle)
    {
        var digits = new string([.. (aisle ?? "").SkipWhile(c => !char.IsAsciiDigit(c)).TakeWhile(char.IsAsciiDigit)]);
        return digits.Length is > 0 and < 6 ? int.Parse(digits, CultureInfo.InvariantCulture) : int.MaxValue;
    }

    /// <summary>
    /// Learnt departments by position; one never seen keeps its place behind the department
    /// before it in the default order; "other" stays last.
    /// </summary>
    private static IReadOnlyList<string> DepartmentOrder(Dictionary<string, double> learned)
    {
        var keys = new List<(string Department, double Key, int Rank)>();
        var previous = -1.0;
        for (var rank = 0; rank < ShoppingDepartments.Order.Count - 1; rank++)
        {
            var department = ShoppingDepartments.Order[rank];
            if (learned.TryGetValue(department, out var position))
            {
                previous = position;
            }

            keys.Add((department, learned.TryGetValue(department, out var p) ? p : previous, rank));
        }

        return [.. keys.OrderBy(k => k.Key).ThenBy(k => k.Rank).Select(k => k.Department), ShoppingDepartments.Other];
    }

    private static void Close(List<WalkTick> ticks, List<IReadOnlyList<WalkTick>> trips)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var firsts = ticks.Where(t => seen.Add(t.Item)).ToList();
        if (firsts.Count >= MinItems && firsts[^1].At - firsts[0].At >= MinSpan)
        {
            trips.Add(firsts);
        }
    }

    private static void Add(Dictionary<string, (double Sum, double Weight)> sums, string key, double position, double weight)
    {
        var (sum, total) = sums.GetValueOrDefault(key);
        sums[key] = (sum + (position * weight), total + weight);
    }
}
