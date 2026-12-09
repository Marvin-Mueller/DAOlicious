using System.Text.Json;
using System.Text.RegularExpressions;

namespace DAOlicious.Data;

/// <summary>
/// A kitchen technique tagged at ingest on a stored German step (<c>techniques_json</c>,
/// docs/features/techniques.md, wish 34b). The runtime only maps the id to a how-to article and places it on a
/// screen of the step; it never matches words itself.
/// </summary>
/// <param name="Step">0-based index into the recipe's steps (holds for translations too: same step count).</param>
/// <param name="At">Character offset of the match in the German step.</param>
/// <param name="Id">Technique id from <c>techniques.json</c> ("sweat", "fold-in").</param>
public sealed partial record StepTechnique(int Step, int At, string Id)
{
    /// <summary>Most tags read per recipe (a recipe has a handful); the rest is ignored.</summary>
    public const int MaxTags = 60;

    private sealed record Json(int? Step, int? At, string? Id);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Reads a <c>techniques_json</c> value; empty for NULL (older row), an unreadable value or
    /// malformed entries, which are skipped one by one.
    /// </summary>
    public static IReadOnlyList<StepTechnique> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            var raw = JsonSerializer.Deserialize<Json[]>(json, Options) ?? [];
            return [.. raw
                .Where(t => t is { Step: >= 0, At: >= 0, Id.Length: > 0 and <= 40 } && IdPattern().IsMatch(t.Id!))
                .Take(MaxTags)
                .Select(t => new StepTechnique(t.Step!.Value, t.At!.Value, t.Id!))];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    [GeneratedRegex("^[a-z][a-z-]*$")]
    private static partial Regex IdPattern();
}
