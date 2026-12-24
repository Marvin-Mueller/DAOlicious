using DAOlicious.Domain;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Components.UI;

/// <summary>
/// What the search of the allergy picker finds besides the names of its choices: words for an
/// allergy the picker does not offer itself (dust mites, cats, a tick bite), each leading to the
/// choices whose foods it can cross-react with. A lead only suggests, the person picks. Latex and
/// pollen need no lead, they are choices of their own.
/// </summary>
public static class TraitLeads
{
    private const string Aha = "aha! Allergiezentrum Schweiz";

    private static readonly Uri AhaUrl =
        new("https://www.aha.ch/swiss-allergy-centre/allergies-intolerances/food-allergies/cross-reactions");

    private static readonly Uri AhaUrlGerman =
        new("https://www.aha.ch/allergiezentrum-schweiz/allergien-intoleranzen/nahrungsmittelallergien/kreuzreaktion?lang=de");

    /// <summary>All leads, in the order they show when a search meets several.</summary>
    public static readonly IReadOnlyList<TraitLead> All =
    [
        new([FoodTraits.Crustaceans, FoodTraits.Molluscs],
            new TextRef("People.Allergies.Lead.Mites.Words"), new TextRef("People.Allergies.Lead.Mites"), Aha, AhaUrl, AhaUrlGerman),
        new([FoodTraits.Egg],
            new TextRef("People.Allergies.Lead.Feathers.Words"), new TextRef("People.Allergies.Lead.Feathers"), Aha, AhaUrl, AhaUrlGerman),
        new([FoodTraits.Pork],
            new TextRef("People.Allergies.Lead.Cat.Words"), new TextRef("People.Allergies.Lead.Cat"), Aha, AhaUrl, AhaUrlGerman),
        new([FoodTraits.MammalMeat],
            new TextRef("People.Allergies.Lead.Tick.Words"), new TextRef("People.Allergies.Lead.Tick"),
            "Der Hautarzt 2022", new Uri("https://doi.org/10.1007/s00105-022-04943-4")),

        // No cross-reaction but an everyday word for two choices, so it needs no source.
        new([FoodTraits.Crustaceans, FoodTraits.Molluscs],
            new TextRef("People.Allergies.Lead.Shellfish.Words"), new TextRef("People.Allergies.Lead.Shellfish")),
    ];
}

/// <summary>One lead of the picker's search (<see cref="TraitLeads"/>).</summary>
/// <param name="Traits">The choices it leads to.</param>
/// <param name="Words">What people type for it, comma separated, in the language of the app. The search
/// (js/trait-picker.js) understands "cat allergy" from "cat"; an entry with the word for allergy itself
/// ("Feder Allergie") meets a whole word only together with it, so that "Federkohl" (kale) or
/// "leche en polvo" does not lead there.</param>
/// <param name="Why">One line on why these choices show.</param>
/// <param name="Source">Name of the source behind a cross-reaction.</param>
/// <param name="SourceUrl">Its address.</param>
/// <param name="SourceUrlGerman">The same page in German, where there is one.</param>
public sealed record TraitLead(
    IReadOnlyList<FoodTraits> Traits, TextRef Words, TextRef Why, string? Source = null, Uri? SourceUrl = null,
    Uri? SourceUrlGerman = null)
{
    /// <summary>The source's page for a reader of this language.</summary>
    public Uri? LinkFor(UiLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);
        return language.BaseLanguage == "de" ? SourceUrlGerman ?? SourceUrl : SourceUrl;
    }
}
