using System.Text.RegularExpressions;
using DAOlicious.Web.Import;

namespace DAOlicious.Web.EatingOut;

/// <summary>What a host handed over to be checked.</summary>
internal enum HostPlanKind
{
    /// <summary>Nothing.</summary>
    Empty = 0,

    /// <summary>The name of a food or dish.</summary>
    Name = 1,

    /// <summary>Ingredients, rated line by line.</summary>
    List = 2,

    /// <summary>A recipe page or post.</summary>
    Link = 3,

    /// <summary>A recipe with its steps: its ingredients have to be found first.</summary>
    Whole = 4,

    /// <summary>Photos or a PDF.</summary>
    Photos = 5,
}

/// <summary>Tells apart what a host handed over (docs/features/host-guide.md), without a model.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Text">The words, without a link that only names where they are from.</param>
/// <param name="Link">The address of a <see cref="HostPlanKind.Link"/>.</param>
internal sealed partial record HostPlan(HostPlanKind Kind, string Text, string? Link = null)
{
    /// <summary>Fewer foods or amounts beside a link are its title or a greeting ("Look at this!").</summary>
    private const int MinFoodsBesideLink = 3;

    /// <inheritdoc cref="MinFoodsBesideLink"/>
    private const int MinAmountsBesideLink = 2;

    /// <summary>A food without an amount is rarely longer ("frische glatte Petersilie").</summary>
    private const int MaxFoodWords = 3;

    /// <summary>With as many commas a line is a list, not a sentence.</summary>
    private const int MinListCommas = 4;

    /// <summary>No ingredient is that long.</summary>
    private const int LongLine = 100;

    /// <summary>Sorts words and files.</summary>
    public static HostPlan Of(string? text, IFormFileCollection files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var words = (text ?? "").Trim();
        if (files.Any(static f => f.Length > 0))
        {
            return new HostPlan(HostPlanKind.Photos, words);
        }

        var input = new DraftEndpoints.ShareInput(null, words, files);
        if (input.Link is { } link)
        {
            var beside = input.TextWithoutLink ?? "";
            if (!HasIngredients(beside))
            {
                return new HostPlan(HostPlanKind.Link, words, link);
            }

            words = beside;
        }

        return new HostPlan(true switch
        {
            _ when words.Length == 0 => HostPlanKind.Empty,
            _ when HostCheck.IsName(words) => HostPlanKind.Name,
            _ when IsWhole(words) => HostPlanKind.Whole,
            _ => HostPlanKind.List,
        }, words);
    }

    /// <summary>Whether the text also tells how to cook: rated line by line, its steps would count as food.</summary>
    private static bool IsWhole(string text) =>
        HostCheck.IsTooLong(text)
        || StepsHeading().IsMatch(text)
        || Step().IsMatch(text)
        || ShortSentence().Count(text) > 1
        || text.Split('\n').Any(static line => line.Length > LongLine && SentenceEnd().IsMatch(line));

    /// <summary>Whether the words beside a link are ingredients: they are rated then, not the page.</summary>
    private static bool HasIngredients(string beside)
    {
        var lines = beside.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .SelectMany(static line => line.Count(c => c == ',') >= MinListCommas ? line.Split(',', StringSplitOptions.RemoveEmptyEntries) : [line])
            .ToList();
        return lines.Count(static line => Amount().IsMatch(line)) >= MinAmountsBesideLink
            || lines.Count(static line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= MaxFoodWords) >= MinFoodsBesideLink;
    }

    [GeneratedRegex(@"^\W*[\d\u00bc-\u00be\u2150-\u215e]", RegexOptions.CultureInvariant)]
    private static partial Regex Amount();

    /// <summary>A step without a heading: numbered ("1. Cook the rice."), or ending in a German verb ("Reis kochen.").</summary>
    [GeneratedRegex(@"^\W*\d{1,2}[.)][^\S\n]+\p{L}[^\n]*[^\S\n](?:[^\n]*\p{L}{2}[.!]|\p{Ll}{3,}n)\s*$|[^,\s][^\S\n]+\p{Ll}{3,}n[.!](?=\s|$)", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex Step();

    /// <summary>"Cook the rice." One alone can also end a list ("Salt and pepper.").</summary>
    [GeneratedRegex(@"^\W*\p{L}+(?:[^\S\n]+\p{L}+){2,}[.!]\s*$", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex ShortSentence();

    [GeneratedRegex(@"^\W*(?:zubereitung|anleitung|so geht'?s|schritte?|method|instructions|directions|preparation|steps?|preparaci[o\u00f3]n|elaboraci[o\u00f3]n|pasos?)\b(?:[^\n]{0,20}$|[^\S\n]*\d{0,2}[^\S\n]*:)", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex StepsHeading();

    [GeneratedRegex(@"\p{L}[.!]\s+\p{Lu}", RegexOptions.CultureInvariant)]
    private static partial Regex SentenceEnd();
}
