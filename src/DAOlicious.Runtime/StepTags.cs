using System.Text.Json;

namespace DAOlicious.Data;

/// <summary>
/// Tags per stored step, set at ingest (<c>step_tags_json</c>, one list per step parallel to
/// <c>instructions_json</c>; docs/features/kids.md point 5). The runtime only reads them; it
/// never matches step words itself.
/// </summary>
public sealed class StepTags(IReadOnlyList<IReadOnlyList<string>> steps)
{
    /// <summary>Children can help with this step (no knife, heat or raw meat; <c>kidssteps.py</c>).</summary>
    public const string Kids = "kids";

    /// <summary>This step needs the oven (<c>step_appliances.py</c>, docs/features/one-field.md).</summary>
    public const string Oven = "oven";

    /// <summary>Most steps read per recipe; the rest is ignored.</summary>
    public const int MaxSteps = 200;

    /// <summary>No tags (NULL column, older row or an unreadable value).</summary>
    public static readonly StepTags None = new([]);

    /// <summary>The tags of each step, in order; public so the device gets them with the recipe (<c>/stored-recipes</c>).</summary>
    public IReadOnlyList<IReadOnlyList<string>> Steps { get; } = steps;

    /// <summary>Whether the recipe needs the oven; null when no step was stored to tell.</summary>
    public bool? NeedsOven() => Steps.Count == 0 ? null : Any(Oven);

    /// <summary>Whether any step carries <paramref name="tag"/>.</summary>
    public bool Any(string tag) => Steps.Any(s => s.Contains(tag));

    /// <summary>Whether the 0-based <paramref name="step"/> carries <paramref name="tag"/>.</summary>
    public bool Has(int step, string tag) => step >= 0 && step < Steps.Count && Steps[step].Contains(tag);

    /// <summary>
    /// Reads a <c>step_tags_json</c> value; <see cref="None"/> for NULL or an unreadable value,
    /// an entry that is not a list of strings counts as no tags for that step.
    /// </summary>
    public static StepTags Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return None;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Array
                ? new([.. doc.RootElement.EnumerateArray().Take(MaxSteps).Select(Tags)])
                : None;
        }
        catch (JsonException)
        {
            return None;
        }
    }

    private static IReadOnlyList<string> Tags(JsonElement step) =>
        step.ValueKind == JsonValueKind.Array
            ? [.. step.EnumerateArray().Where(t => t.ValueKind == JsonValueKind.String).Select(t => t.GetString()!)]
            : [];
}
