using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Names of the Chefkoch audit of 2026-12-20 (docs/knowledge-base/accuracy-audits.md): each one
/// takes the histamine rating of the list entry whose wording covers it. The rest stays a gap
/// on purpose, so a later list pass can rate it. A fixture with only the target entries keeps the
/// test independent of the full list.
/// </summary>
public class AuditThreeNamesTests
{
    private const string TargetFixture = """
        [
          { "name": "Rapsöl", "canonical_name": "rapsöl", "category": "FatsOils", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Küchenkräuter", "canonical_name": "küchenkräuter", "category": "Spices", "class": "WellTolerated", "mechanisms": [], "freshness_dependent": false },
          { "name": "Scharfe Gewürze", "canonical_name": "scharfe gewürze", "category": "Spices", "class": "Avoid", "mechanisms": ["GutPermeability"], "freshness_dependent": false },
          { "name": "Schokolade", "canonical_name": "schokoladenstreusel", "category": "Other", "class": "Avoid", "mechanisms": ["OtherBiogenicAmines"], "freshness_dependent": false },
          { "name": "Vanilleextrakt", "canonical_name": "vanillearoma", "category": "Spices", "class": "Uncertain", "mechanisms": [], "freshness_dependent": false }
        ]
        """;

    private static readonly SighiProfileRepository Sighi = SighiProfileRepository.LoadFromJsonStrings(TargetFixture, "[]");

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(Sighi);

    [Theory]
    [InlineData("rapskernöl", "rapsöl")]
    [InlineData("koriandergrün", "küchenkräuter")]
    [InlineData("peperoncini", "scharfe gewürze")]
    [InlineData("schokostreusel", "schokoladenstreusel")]
    [InlineData("vanillepuddingpulver", "vanillearoma")]
    public void AuditName_TakesTheListEntryThatCoversIt(string canonical, string key)
    {
        Assert.Equal(key, Sighi.CommonNameKey(canonical));
        Assert.Equal(KnowledgeGap.None, Kb.GapOf(canonical, canonical));
    }

    [Theory]
    [InlineData("rapskernöl", ToleranceClass.WellTolerated)]
    [InlineData("peperoncini", ToleranceClass.Avoid)]
    [InlineData("schokostreusel", ToleranceClass.Avoid)]
    [InlineData("vanillepuddingpulver", ToleranceClass.Uncertain)]
    public void AuditName_TakesTheEntrysClass(string canonical, ToleranceClass expected) =>
        Assert.Equal(expected, Kb.LookupProfile(canonical, canonical)?.Histamine.Class);

    [Theory]
    [InlineData("austernsauce")]
    [InlineData("saucenbinder")]
    [InlineData("safran")]
    public void NoListEntryCoversIt_StaysAHistamineGap(string canonical) =>
        Assert.Equal(KnowledgeGap.Histamine, Kb.GapOf(canonical, canonical));
}
