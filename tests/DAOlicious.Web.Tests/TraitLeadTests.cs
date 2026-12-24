using System.Globalization;
using DAOlicious.Domain;
using DAOlicious.Web.Components.UI;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Tests;

public sealed class TraitLeadTests
{
    [Fact]
    public void EveryLead_PointsToChoicesOfThePicker() =>
        Assert.All(TraitLeads.All.SelectMany(l => l.Traits), t => Assert.Contains(t, TraitText.Choices));

    [Fact]
    public void EveryLead_HasWordsTheSearchCanMeet_InEveryLanguage()
    {
        foreach (var lang in UiLanguage.All)
        {
            var t = Texts.For(lang);
            var words = TraitLeads.All
                .SelectMany(l => t.Text(l.Words).Split(',', StringSplitOptions.TrimEntries)).ToList();

            // Shorter words mean too much; a word in two leads would show both lines. An entry that
            // starts with "allergy" would show its line to everybody who types that word.
            Assert.All(words, w => Assert.True(w.Length >= 3, $"{lang.Code}: '{w}'"));
            Assert.All(words, w => Assert.False(
                w.StartsWith("allerg", StringComparison.OrdinalIgnoreCase) ||
                w.StartsWith("alerg", StringComparison.OrdinalIgnoreCase), $"{lang.Code}: '{w}'"));
            Assert.Equal(words.Count, words.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }
    }

    [Fact]
    public void CrossReactions_NameTheirSource()
    {
        // Shellfish is a plain word for two choices; every other lead is a medical claim.
        var claims = TraitLeads.All.Where(l => l.Why.Key != "People.Allergies.Lead.Shellfish").ToList();

        Assert.Equal(TraitLeads.All.Count - 1, claims.Count);
        Assert.All(claims, l =>
        {
            Assert.False(string.IsNullOrWhiteSpace(l.Source));
            Assert.Equal("https", l.SourceUrl?.Scheme);
        });
    }

    [Fact]
    public void Source_OpensInGerman_ForGermanAndDialects()
    {
        var mites = TraitLeads.All[0];

        Assert.All(UiLanguage.All, lang => Assert.Equal(
            lang.BaseLanguage == "de", mites.LinkFor(lang)!.Query.Contains("lang=de", StringComparison.Ordinal)));
    }

    [Fact]
    public void Latex_NeedsNoLead_BecauseItsChipIsFoundByName()
    {
        foreach (var lang in UiLanguage.All)
        {
            var name = Texts.For(lang).TraitName(FoodTraits.LatexFruits);

            Assert.True(CultureInfo.InvariantCulture.CompareInfo.IndexOf(
                name, "latex", CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0, $"{lang.Code}: {name}");
        }
    }
}
