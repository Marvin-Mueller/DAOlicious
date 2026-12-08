namespace DAOlicious.Data;

/// <summary>One person's part of a shared trip in one market: the departments they walk (docs/plans/shopping-together.md).</summary>
/// <param name="PersonId">Id of the person (profile) who shops this part.</param>
/// <param name="Departments">Department keys of this part, in walking order (<see cref="ShoppingDepartments"/>).</param>
public sealed record ShoppingPart(string PersonId, IReadOnlyList<string> Departments);

/// <summary>
/// Splits a trip in one market between the people shopping along (wish 42b, docs/plans/shopping-together.md point 2).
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
    /// Moves <paramref name="department"/> to the next person (the last person's goes to the
    /// first), as a tap on its chip in the sheet does. The receiving part keeps walking order
    /// (<paramref name="walkingOrder"/>, null: the default order). A department nobody has goes
    /// to the first person; an unknown or blank key or no parts changes nothing.
    /// </summary>
    public static IReadOnlyList<ShoppingPart> Move(
        IReadOnlyList<ShoppingPart> parts, string? department, IReadOnlyList<string>? walkingOrder = null)
    {
        ArgumentNullException.ThrowIfNull(parts);
        if (parts.Count == 0 || string.IsNullOrWhiteSpace(department))
        {
            return parts;
        }

        var from = -1;
        for (var i = 0; i < parts.Count; i++)
        {
            if (parts[i].Departments.Contains(department, StringComparer.Ordinal))
            {
                from = i;
                break;
            }
        }

        var to = from < 0 ? 0 : (from + 1) % parts.Count;
        return to == from ? parts : [.. parts.Select((part, i) => Moved(part, i, from, to, department, walkingOrder))];
    }

    private static ShoppingPart Moved(ShoppingPart part, int index, int from, int to, string department, IReadOnlyList<string>? walkingOrder) =>
        index switch
        {
            _ when index == from => part with { Departments = [.. part.Departments.Where(d => d != department)] },
            _ when index == to => part with { Departments = InOrder([.. part.Departments, department], walkingOrder) },
            _ => part,
        };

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
