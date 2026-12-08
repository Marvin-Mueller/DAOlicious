using System.Globalization;
using DAOlicious.Domain;
using DAOlicious.Web.News;

namespace DAOlicious.Web.Articles;

/// <summary>
/// Reads one path file (ADR 0058) in the articles' layout (<see cref="SectionedFile"/>): front
/// matter <c>id</c>, optional <c>for</c> (an <see cref="EliminationDiet"/> value),
/// <c>reviewed</c> (<c>yyyy-MM</c>) and one line per step, <c>step1: read: dao</c> or
/// <c>step2: cook: green category:hauptgericht</c>; then per language a <c># Title</c>, a
/// <c>short:</c> line, the intro and one numbered why line per step (<c>1. …</c>).
/// </summary>
public static class CoursePathFile
{
    /// <summary>Fewest and most steps of a path.</summary>
    public const int MinSteps = 3, MaxSteps = 7;

    /// <summary>Most words of the intro and of one why line per language.</summary>
    public const int MaxIntroWords = 60, MaxWhyWords = 40;

    /// <summary>Parses <paramref name="text"/>; throws <see cref="FormatException"/> naming the file.</summary>
    public static CoursePath Parse(string name, string text)
    {
        var file = SectionedFile.Read(text);
        if (file.Meta.GetValueOrDefault("id", "") != name)
        {
            throw Error(name, "id must equal the file name");
        }

        if (!DateOnly.TryParseExact(file.Meta.GetValueOrDefault("reviewed", ""), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var reviewed))
        {
            throw Error(name, "reviewed must be a month (yyyy-MM)");
        }

        EliminationDiet? diet = null;
        if (file.Meta.TryGetValue("for", out var forValue))
        {
            if (!Enum.TryParse<EliminationDiet>(forValue, ignoreCase: false, out var d) || !Enum.IsDefined(d) || int.TryParse(forValue, out _))
            {
                throw Error(name, $"unknown diet \"{forValue}\"");
            }

            diet = d;
        }

        var steps = new List<CourseStep>();
        for (var i = 1; file.Meta.TryGetValue($"step{i}", out var value); i++)
        {
            steps.Add(Step(value) ?? throw new FormatException($"Articles/Paths/{name}.md: step{i} \"{value}\" is neither \"read: <article>\" nor \"cook: <known words>\""));
        }

        if (steps.Count is < MinSteps or > MaxSteps)
        {
            throw Error(name, $"needs {MinSteps} to {MaxSteps} steps (step1, step2, …)");
        }

        var texts = new Dictionary<string, CoursePathText>(StringComparer.OrdinalIgnoreCase);
        foreach (var code in ArticleFile.Languages)
        {
            var section = file.Sections.TryGetValue(code, out var lines) ? Section(lines) : null;
            if (section is null || section.Why.Count != steps.Count)
            {
                throw Error(name, $"{code} needs a \"# \" title, a \"short:\" line, an intro and one numbered why line per step");
            }

            texts[code] = section;
        }

        return new CoursePath(name, diet, reviewed, steps, texts);
    }

    private static FormatException Error(string name, string what) => new($"Articles/Paths/{name}.md: {what}");

    private static CourseStep? Step(string value)
    {
        var colon = value.IndexOf(':', StringComparison.Ordinal);
        if (colon < 0)
        {
            return null;
        }

        var words = value[(colon + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return value[..colon].Trim() switch
        {
            "read" when words.Length == 1 => new CourseStep(words[0], []),
            "cook" when words.Length > 0 && words.All(CourseStep.IsKnown) => new CourseStep(null, words),
            _ => null,
        };
    }

    private static CoursePathText? Section(IReadOnlyList<string> lines)
    {
        string? title = null, shortTitle = null;
        var intro = new List<string>();
        var why = new List<string>();
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (title is null && line.StartsWith("# ", StringComparison.Ordinal))
            {
                title = line[2..].Trim();
            }
            else if (shortTitle is null && line.StartsWith("short:", StringComparison.Ordinal))
            {
                shortTitle = line[6..].Trim();
            }
            else if (title is not null && line.StartsWith($"{why.Count + 1}. ", StringComparison.Ordinal))
            {
                why.Add(line[(line.IndexOf(' ', StringComparison.Ordinal) + 1)..].Trim());
            }
            else if (title is not null && why.Count == 0 && line.Length > 0)
            {
                intro.Add(line);
            }
        }

        return title is { Length: > 0 } && shortTitle is { Length: > 0 } && intro.Count > 0
            ? new CoursePathText(title, shortTitle, intro, why)
            : null;
    }
}
