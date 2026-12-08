using System.Text;
using DAOlicious.Domain;

namespace DAOlicious.Web.EatingOut;

/// <summary>
/// The kitchen card for one party in one restaurant language, ready to render: the
/// domain's card items (<see cref="AllergyCard.Compose"/>) turned into the reviewed
/// sentences of <see cref="AllergyCardTemplates"/>. No logic about what to avoid here.
/// </summary>
public sealed record KitchenCard(
    CardLanguage Language,
    string Intro,
    IReadOnlyList<string> Avoid,
    IReadOnlyList<string> Ask,
    string Note)
{
    /// <summary>Whether the party has anything the kitchen needs to know.</summary>
    public bool IsEmpty => Avoid.Count == 0 && Ask.Count == 0;

    /// <summary>Builds the card for the settings of a party (one entry per person).</summary>
    public static KitchenCard For(IReadOnlyList<IntoleranceSettings> party, CardLanguage language)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(language);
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
            [.. items.Where(i => i.Kind == CardItemKind.Avoid).Select(i => language[i.Key])],
            [.. items.Where(i => i.Kind == CardItemKind.Ask).Select(i => language[i.Key])],
            language[medical ? "note" : "note.choice"]);
    }

    /// <summary>The card as plain text for sharing (messenger, notes).</summary>
    public string ToText()
    {
        var text = new StringBuilder();
        _ = text.AppendLine(Language["title"]).AppendLine().AppendLine(Intro).AppendLine();
        if (Avoid.Count > 0)
        {
            _ = text.AppendLine(Language["avoid.heading"]);
            foreach (var line in Avoid)
            {
                _ = text.Append("• ").AppendLine(line);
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
