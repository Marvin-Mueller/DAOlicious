using DAOlicious.Data;
using DAOlicious.Domain;
using DAOlicious.Web.Api;

namespace DAOlicious.App.Core.Tests;

/// <summary>"Today for" and verdicts on the device, over the household the app API sends.</summary>
public sealed class DeviceHouseholdTests
{
    private static readonly IntoleranceSettings Histamine = new(HistamineActive: true, LactoseActive: false, AssumeFresh: true);
    private static readonly IntoleranceSettings Lactose = new(HistamineActive: false, LactoseActive: true, AssumeFresh: true);
    private static readonly IntoleranceSettings Nothing = new(HistamineActive: false, LactoseActive: false, AssumeFresh: true);

    private static readonly PersonProfile Luca = new("p-luca", "Luca", Histamine);
    private static readonly PersonProfile Robin = new("p-robin", "Robin", Lactose);
    private static readonly PersonProfile Kim = new("p-kim", "Kim", Nothing);
    private static readonly PersonProfile Guest = new("p-gast", "Gast", Lactose) { Guest = new GuestVisit("inv-1", new DateOnly(2026, 12, 24)) };

    private static DeviceHousehold Household(string? me, params CookingGroup[] groups) =>
        new(new AppHouseholdResponse(new AppAccountInfo("a1", "Alex", me), [Luca, Robin, Kim, Guest], groups));

    private static RecipeDetail Tomato(string role) => new(
        "chefkoch-1",
        "Shakshuka",
        "https://www.chefkoch.de/rezepte/1/Shakshuka.html",
        Verdict.Red,
        HasUnfixableCore: true,
        Ingredients: [],
        Flags: [new FlaggedIngredientDto("Tomate", role, "Avoid", [], FreshnessDependent: false, Lactose: "None", SuggestedSubstitution: null)],
        Instructions: []);

    [Fact]
    public void AKnownKeyPicksExactlyThosePeople()
    {
        var household = Household(me: null);

        var party = household.Party("p-robin,p-kim,unbekannt");

        Assert.Equal(["p-robin", "p-kim"], party.People.Select(p => p.Id));
        Assert.Equal("p-robin,p-kim", party.Key);
        Assert.False(party.IsEveryone);
    }

    [Fact]
    public void WithoutAChoiceTheDefaultGroupApplies()
    {
        var couple = new CookingGroup("g-paar", "Paar", ["p-luca", "p-robin"], IsDefault: true);

        var party = Household(me: "p-luca", couple).Party(null);

        Assert.Equal("g-paar", party.Key);
        Assert.Same(couple, party.Group);
        Assert.Equal(2, party.People.Count);
    }

    [Fact]
    public void WithoutAChoiceAndOutsideTheDefaultGroupTheOwnPersonApplies()
    {
        var couple = new CookingGroup("g-paar", "Paar", ["p-luca", "p-robin"], IsDefault: true);

        var party = Household(me: "p-kim", couple).Party("");

        Assert.Equal("p-kim", Assert.Single(party.People).Id);
    }

    [Fact]
    public void EveryoneMeansTheHouseholdWithoutGuests()
    {
        var party = Household(me: null).Party(PartySelection.AllKey);

        Assert.Equal(PartySelection.AllKey, party.Key);
        Assert.True(party.IsEveryone);
        Assert.DoesNotContain(party.People, p => p.Id == "p-gast");
        Assert.Equal(3, party.HouseholdSize);
    }

    [Fact]
    public void EveryoneLeavesVisitorsOut_UnlessNobodyElseIsLeft()
    {
        PersonProfile robin = new("p-robin", "Robin", IntoleranceSettings.Default);
        PersonProfile visitor = new("p-lena", "Lena", IntoleranceSettings.Default) { Visitor = true };

        Assert.Equal([robin], PartySelection.Resolve(null, null, [robin, visitor], []).People);
        Assert.Equal([robin], PartySelection.Resolve(PartySelection.AllKey, null, [robin, visitor], []).People);
        Assert.Equal([visitor], PartySelection.Resolve(null, null, [visitor], []).People);
    }

    [Fact]
    public void AGuestCountsWhereNamed()
    {
        var party = Household(me: null).Party("p-kim,p-gast");

        Assert.Equal(["p-kim", "p-gast"], party.People.Select(p => p.Id));
    }

    [Fact]
    public void TheVerdictFollowsTheParty()
    {
        var household = Household(me: null);

        // Defining tomato: Red for a histamine person, Green for the others (ADR 0001 axes).
        Assert.Equal(Verdict.Red, household.VerdictFor(Tomato("defining"), "p-luca"));
        Assert.Equal(Verdict.Green, household.VerdictFor(Tomato("defining"), "p-robin,p-kim"));
        Assert.Equal(Verdict.Yellow, household.VerdictFor(Tomato("garnish"), PartySelection.AllKey));

        var rated = DeviceHousehold.Rate(Tomato("garnish"), household.Party("p-luca"));
        Assert.Equal("Tomate", Assert.Single(rated.Flags).DisplayName);
        Assert.Empty(DeviceHousehold.Rate(Tomato("garnish"), household.Party("p-kim")).Flags);
    }

    [Fact]
    public void TheCoreReferencesOnlyTheDomainAndTheRuntime()
    {
        // The app's logic must not pull in the server's stores or hosting (ADR 0072 point 4); its own
        // cache is SQLite.
        var own = typeof(DeviceHousehold).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(n => n.StartsWith("DAOlicious.", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);
        Assert.Equal(["DAOlicious.Domain", "DAOlicious.Runtime"], own);

        var foreign = typeof(DeviceHousehold).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(n => n.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
        Assert.Empty(foreign);
    }
}
