using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Import;

namespace DAOlicious.Web.Profiles.Words;

/// <summary>
/// What the review page shows: the app's own reading, with the answer of the ingest on top once there is
/// one. The two check each other: what only one of them found is proposed with "please check", and
/// what neither could place is listed, never dropped silently.
/// </summary>
internal static class PersonReview
{
    /// <summary>The proposals and what stayed open.</summary>
    public static PersonReading Of(PersonReader reader, string text, PersonWordsAnswer? answer)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var own = reader.Statements(text);
        if (answer is null)
        {
            return Result(own.SelectMany(s => s.Proposals), PersonStatement.Unclear(own));
        }

        // Words are only sent on request: until then the open ones stay as they are next to a read photo.
        var typed = own.Where(s => answer.Asked && !s.Clear).ToList();
        var card = (answer.Lines ?? []).SelectMany(reader.Statements).ToList();
        var read = typed.Concat(card).ToList();
        var kept = own.Except(typed).ToList();
        var sources = read.ConvertAll(s => PersonVocabulary.Key(s.Text));
        var left = (answer.Left ?? []).Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.Trim()).ToList();
        var found = new List<PersonProposal>();
        foreach (var item in answer.Items ?? [])
        {
            var quote = item.Quote?.Trim() ?? "";
            var known = PersonVocabulary.Key(quote) is { Length: > 0 } key && sources.Exists(s => Contains(s, key));
            if (KeyOf(item) is not { } setting)
            {
                left.Add(quote.Length > 0 ? quote : item.Food ?? "");
                continue;
            }

            var proposal = new PersonProposal(setting, known ? quote : "", Check: !known || !item.Sure);
            found.Add(proposal);
            if (item.Traces && PersonChoice.TraitOf(setting) is { } trait && TraitText.Traceable.Contains(trait))
            {
                found.Add(proposal with { Key = PersonChoice.Traces + trait });
            }
        }

        var settled = left.Concat(found.Select(f => f.Quote)).Select(PersonVocabulary.Key).Where(q => q.Length > 0).ToList();
        // A line of a card may be a negative test result; what someone typed is proposed whatever the answer says.
        var second = typed.SelectMany(s => s.Proposals).Where(p => !IsCovered(p, found, []))
            .Concat(card.SelectMany(s => s.Proposals).Where(p => !IsCovered(p, found, left))).Select(p => p with { Check = true });
        var untouched = read.Where(s => !s.Clear && !IsSettled(s, settled));
        return Result(
            kept.SelectMany(s => s.Proposals).Concat(found).Concat(second),
            kept.Where(s => !s.Clear).Select(s => s.Text).Concat(left).Concat(untouched.Select(s => s.Text)));
    }

    /// <summary>The open parts of the words nobody else has read yet: all that is ever sent.</summary>
    public static IReadOnlyList<string> Unread(PersonReader reader, string text, PersonWordsAnswer? answer)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return answer is { Asked: true } ? [] : PersonStatement.Unclear(reader.Statements(text));
    }

    /// <summary>
    /// Whether the answer placed everything the app did not know in a statement. One found food does not
    /// settle the words next to it.
    /// </summary>
    private static bool IsSettled(PersonStatement statement, List<string> quotes)
    {
        var text = PersonVocabulary.Key(statement.Text);
        var here = quotes.FindAll(q => Contains(text, q) || Contains(q, text));
        return here.Count > 0 && statement.Unknown.All(word => here.Exists(q => Contains(q, word)));
    }

    /// <summary>
    /// The model named the same setting, read the same words as something else, or says that they name none.
    /// Being only disliked, or named without its traces, is less than the app read: that stays to be checked.
    /// </summary>
    private static bool IsCovered(PersonProposal own, List<PersonProposal> found, List<string> left)
    {
        var quote = PersonVocabulary.Key(own.Quote);
        var traces = own.Key.StartsWith(PersonChoice.Traces, StringComparison.Ordinal);
        return found.Exists(f => string.Equals(f.Key, own.Key, StringComparison.OrdinalIgnoreCase)
                || (!traces && !f.Key.StartsWith(PersonChoice.Taste, StringComparison.Ordinal) && PersonVocabulary.Key(f.Quote) == quote))
            || left.Exists(l => Contains(PersonVocabulary.Key(l), quote));
    }

    /// <summary>The setting an item stands for; null when the app has none, or the food is not one plain name.</summary>
    private static string? KeyOf(PersonWordsItem item) => item.Choice switch
    {
        "avoid_food" => Food(item.Food) is { } food ? PersonChoice.Own + food : null,
        "dislike_food" => Food(item.Food) is { } food ? PersonChoice.Taste + food : null,
        { } choice when PersonChoice.Fixed.Contains(choice) => choice,
        _ => null,
    };

    private static string? Food(string? name) => TasteRule.Clean(name) is [var food] ? food : null;

    /// <summary>Whole words only: "Ei" is not in "Reis".</summary>
    private static bool Contains(string text, string part) => $" {text} ".Contains($" {part} ", StringComparison.Ordinal);

    private static PersonReading Result(IEnumerable<PersonProposal> proposals, IEnumerable<string> open) =>
        new(PersonReading.Once(proposals), [.. open.Where(o => o.Length > 0).DistinctBy(PersonVocabulary.Key)]);
}
