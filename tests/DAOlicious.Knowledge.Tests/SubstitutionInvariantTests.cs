using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Every substitute must really solve what it claims (ADR 0007): its own load, looked up in the
/// real knowledge base, may not bring back a trait, lactose or histamine it declares as fixed.
/// Otherwise the runtime would never choose it ("Sojahack" looked like meat, "Tamari ohne
/// Weizen" like gluten).
/// </summary>
public class SubstitutionInvariantTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    public static TheoryData<string, string> AllSubstitutes()
    {
        var sources = TraitMatcher.LoadEmbedded().Entries.Where(e => e.Alternatives.Count > 0).Select(e => e.Key)
            .Concat(new SubstitutionRepository().Entries.Select(e => e.FromCanonical))
            .Distinct(StringComparer.Ordinal);

        var data = new TheoryData<string, string>();
        foreach (var from in sources)
        {
            foreach (var to in Enum.GetValues<CookingContext>()
                .SelectMany(c => Kb.FindAll(from, from, c))
                .Where(s => !s.LabelCheck)
                .Select(s => s.ToDisplay)
                .Distinct(StringComparer.Ordinal))
            {
                data.Add(from, to);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllSubstitutes))]
    public void Substitute_DoesNotBringBackWhatItFixes(string from, string toDisplay)
    {
        var substitution = Enum.GetValues<CookingContext>()
            .SelectMany(c => Kb.FindAll(from, from, c))
            .First(s => s.ToDisplay == toDisplay);
        var fixes = substitution.Fixes!;
        if (string.IsNullOrWhiteSpace(fixes.SubstituteKey))
        {
            return;
        }

        var own = Kb.LookupProfile(fixes.SubstituteKey, substitution.ToDisplay);
        if (own is null)
        {
            return;
        }

        Assert.Equal(FoodTraits.None, (own.Contains | own.MayContain) & fixes.Traits);
        if (fixes.Lactose)
        {
            Assert.Equal(LactoseLoad.None, own.Lactose.Load);
        }

        if (fixes.Histamine)
        {
            Assert.Equal(ToleranceClass.WellTolerated, own.Histamine.Class);
        }
    }

    [Fact]
    public void AllSubstitutes_AreCovered()
    {
        Assert.True(AllSubstitutes().Count >= 30);
    }
}
