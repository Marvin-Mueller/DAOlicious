using System.Text;
using DAOlicious.Domain;

namespace DAOlicious.Web.EatingOut;

/// <summary>One "leave out" line of the card.</summary>
/// <param name="Text">The reviewed sentence.</param>
/// <param name="Traces">"Not even traces" in the card's language when someone avoids those too, else null.</param>
public sealed record KitchenCardLine(string Text, string? Traces);

/// <summary>One person's part of the card: what to leave out for them.</summary>
/// <param name="Name">Shown above the lines once the card has more than one part, else null.</param>
/// <param name="Avoid">The "leave out" lines for this person.</param>
public sealed record KitchenCardPart(string? Name, IReadOnlyList<KitchenCardLine> Avoid);

/// <summary>A person on the card: the name staff read above their part, and their settings.</summary>
public sealed record CardPerson(string Name, IntoleranceSettings Settings);

/// <summary>
/// The kitchen card for one party in one restaurant language, ready to render: the
/// domain's card items (<see cref="AllergyCard.Compose"/>) turned into the reviewed
/// sentences of <see cref="AllergyCardTemplates"/>. No logic about what to avoid here.
/// Each concerned person gets a part of their own, so staff see who
/// must avoid what; the questions are about the dish and stay one shared list.
/// </summary>
public sealed record KitchenCard(
    CardLanguage Language,
    string Intro,
    IReadOnlyList<KitchenCardPart> Parts,
    IReadOnlyList<string> Ask,
    string Note)
{
    /// <summary>Whether the party has anything the kitchen needs to know.</summary>
    public bool IsEmpty => Parts.Count == 0 && Ask.Count == 0;

    /// <summary>Every "leave out" line of all parts, in card order.</summary>
    public IEnumerable<KitchenCardLine> Avoid => Parts.SelectMany(p => p.Avoid);

    /// <summary>The card for named people: one part per person with something to leave out.</summary>
    public static KitchenCard For(IReadOnlyList<CardPerson> people, CardLanguage language)
    {
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(language);
        var parts = people
            .Select(p => (p.Name, Avoid: AvoidLines([p.Settings], language)))
            .Where(p => p.Avoid.Count > 0)
            .ToList();
        // A name only helps when there is more than one part to tell apart.
        return Build([.. people.Select(p => p.Settings)], language,
            [.. parts.Select(p => new KitchenCardPart(parts.Count > 1 ? p.Name : null, p.Avoid))]);
    }

    /// <summary>The card for the settings of a party without names: one merged part.</summary>
    public static KitchenCard For(IReadOnlyList<IntoleranceSettings> party, CardLanguage language)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(language);
        var avoid = AvoidLines(party, language);
        return Build(party, language, avoid.Count > 0 ? [new KitchenCardPart(null, avoid)] : []);
    }

    private static List<KitchenCardLine> AvoidLines(IReadOnlyList<IntoleranceSettings> party, CardLanguage language) =>
        [.. AllergyCard.Compose(party).Where(i => i.Kind == CardItemKind.Avoid)
            .Select(i => new KitchenCardLine(language[i.Key] + (i.FineKey is { } fine ? language[fine] : ""), i.TracesToo ? language.TracesFor(i.Key) : null))];

    private static KitchenCard Build(IReadOnlyList<IntoleranceSettings> party, CardLanguage language, IReadOnlyList<KitchenCardPart> parts)
    {
        var items = AllergyCard.Compose(party);
        // Intolerance or allergy wording only when someone has one; a card with diets and
        // choices alone says "do not eat" (no medical claim). Count only those it is about.
        var medical = party.Any(AllergyCard.IsMedical);
        var concerned = medical
            ? party.Count(AllergyCard.IsMedical)
            : party.Count(p => AllergyCard.Compose([p]).Count > 0);
        var kind = medical ? "intro" : "intro.choice";
        var intro = concerned > 1
            ? language[$"{kind}.party"].Replace("{0}", concerned.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
            : language[$"{kind}.one"];
        return new KitchenCard(
            language,
            intro,
            parts,
            [.. items.Where(i => i.Kind == CardItemKind.Ask).Select(i => language[i.Key])],
            language[medical ? "note" : "note.choice"]);
    }

    /// <summary>The card as plain text for sharing (messenger, notes).</summary>
    public string ToText()
    {
        var text = new StringBuilder();
        _ = text.AppendLine(Language["title"]).AppendLine().AppendLine(Intro).AppendLine();
        if (Parts.Count > 0)
        {
            _ = text.AppendLine(Language["avoid.heading"]);
            foreach (var part in Parts)
            {
                if (part.Name is { } name)
                {
                    _ = text.AppendLine().AppendLine(name);
                }

                foreach (var line in part.Avoid)
                {
                    _ = text.Append("• ").Append(line.Text).AppendLine(line.Traces is null ? "" : $" – {line.Traces}");
                }
            }

            _ = text.AppendLine();
        }

        if (Ask.Count > 0)
        {
            _ = text.AppendLine(Language["ask.heading"]);
            foreach (var line in Ask)
            {
                _ = text.Append("• ").AppendLine(line);
            }

            _ = text.AppendLine();
        }

        _ = text.AppendLine(Language["thanks"]).Append(Note);
        return text.ToString();
    }
}
