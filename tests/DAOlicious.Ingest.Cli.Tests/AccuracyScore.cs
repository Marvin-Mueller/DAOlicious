using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace DAOlicious.Ingest.Cli.Tests;

/// <summary>Hits, misses and extra flags per judged flag over the gold set.</summary>
internal sealed class AccuracyScore
{
    private readonly Dictionary<string, (int Tp, int Fp, int Fn)> _counts = AccuracyLabels.All.ToDictionary(l => l, _ => (0, 0, 0), StringComparer.Ordinal);

    private readonly List<string> _misses = [];

    public List<string> FalseGreens { get; } = [];

    public void Count(string recipe, string line, string label, bool expected, bool actual)
    {
        var (tp, fp, fn) = _counts[label];
        _counts[label] = (expected, actual) switch
        {
            (true, true) => (tp + 1, fp, fn),
            (false, true) => (tp, fp + 1, fn),
            (true, false) => (tp, fp, fn + 1),
            _ => (tp, fp, fn),
        };
        if (expected != actual)
        {
            _misses.Add($"{(expected ? "missed" : "extra ")} {label,-12} {recipe} / {line}");
        }
    }

    private static decimal Ratio(int part, int whole) => whole == 0 ? 1m : Math.Round((decimal)part / whole, 3);

    private decimal Precision(string label) => Ratio(_counts[label].Tp, _counts[label].Tp + _counts[label].Fp);

    private decimal Recall(string label) => Ratio(_counts[label].Tp, _counts[label].Tp + _counts[label].Fn);

    public JsonObject Baseline() => new(AccuracyLabels.All.Select(l => KeyValuePair.Create(l, (JsonNode?)new JsonObject
    {
        ["precision"] = Precision(l),
        ["recall"] = Recall(l),
    })));

    public List<string> DropsBelow(JsonObject baseline)
    {
        var drops = new List<string>();
        foreach (var label in AccuracyLabels.All)
        {
            var stored = baseline[label];
            var precision = stored?["precision"]?.GetValue<decimal>() ?? 0m;
            var recall = stored?["recall"]?.GetValue<decimal>() ?? 0m;
            if (Precision(label) < precision)
            {
                drops.Add($"{label}: precision {Precision(label)} < baseline {precision}");
            }

            if (Recall(label) < recall)
            {
                drops.Add($"{label}: recall {Recall(label)} < baseline {recall}");
            }
        }

        return drops;
    }

    public string Report()
    {
        var text = new StringBuilder()
            .AppendLine(CultureInfo.InvariantCulture, $"{"Flag",-12} {"TP",5} {"FP",4} {"FN",4} {"Precision",10} {"Recall",7}");
        foreach (var label in AccuracyLabels.All)
        {
            var (tp, fp, fn) = _counts[label];
            _ = text.AppendLine(CultureInfo.InvariantCulture, $"{label,-12} {tp,5} {fp,4} {fn,4} {Precision(label),10:0.000} {Recall(label),7:0.000}");
        }

        _ = text.AppendLine(CultureInfo.InvariantCulture, $"False greens: {FalseGreens.Count}")
            .AppendLine(CultureInfo.InvariantCulture, $"Differences ({_misses.Count}):");
        foreach (var miss in _misses)
        {
            _ = text.AppendLine(miss);
        }

        return text.ToString();
    }
}
