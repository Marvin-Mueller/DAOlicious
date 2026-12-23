namespace DAOlicious.Domain.Tests;

/// <summary>
/// Which substitutes a line gets (ADR 0071: raw or heated decides about the cooked form), what a
/// substitute brings along, and the name a flag shows in "why?".
/// </summary>
public sealed class RecipeScorerCandidatesTests
{
    private const FoodTraits Birch = FoodTraits.BirchPollenFoods;

    private sealed class Profiles(Dictionary<string, IntoleranceProfile> profiles, Dictionary<string, string>? names = null)
        : IIntoleranceProfileLookup
    {
        public IntoleranceProfile? LookupProfile(string canonicalName) => profiles.GetValueOrDefault(canonicalName);

        public string DisplayName(string canonicalName) => names?.GetValueOrDefault(canonicalName) ?? canonicalName;
    }

    private sealed class Swaps(Substitution? swap) : ISubstitutionLookup
    {
        public Substitution? Find(string canonicalName, CookingContext context) => swap;
    }

    private sealed class FructoseDoses : ITraitDoseLookup
    {
        public IReadOnlyDictionary<FoodTraits, decimal> Thresholds { get; } =
            new Dictionary<FoodTraits, decimal> { [FoodTraits.Fructose] = 0.15m };

        public DoseContent? Lookup(string canonicalName) =>
            new(new Dictionary<FoodTraits, decimal> { [FoodTraits.Fructose] = 5m }, new Dictionary<string, decimal>());
    }

    private static IntoleranceProfile Food(FoodTraits contains, FoodTraits labile = FoodTraits.None) =>
        new(new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false), new LactoseProfile(LactoseLoad.None))
        { Contains = contains, HeatLabile = labile };

    private static Substitution Swap(FoodTraits fixes = FoodTraits.None, string? key = null) =>
        new("apfel", "Ersatz", CookingContext.Any, SubstitutionQuality.Acceptable, "")
        { Fixes = new SubstitutionFixes(false, false, fixes, key) };

    private static FlaggedIngredient Flag(
        IntoleranceProfile apple,
        Substitution? swap = null,
        HeatState heat = HeatState.Unknown,
        StructuralRole role = StructuralRole.Supporting,
        Dictionary<string, IntoleranceProfile>? more = null)
    {
        var profiles = new Dictionary<string, IntoleranceProfile>(more ?? []) { ["apfel"] = apple };
        return Assert.Single(new RecipeScorer(new Profiles(profiles), new Swaps(swap)).CollectFlags(
            [new RecipeIngredient("2 Äpfel", "apfel", null, role, CookingContext.Any, heat)]));
    }

    private static string NameOf(string rawText, string canonical, string? listed = null)
    {
        var names = listed is null ? null : new Dictionary<string, string> { [canonical] = listed };
        var scorer = new RecipeScorer(new Profiles(new() { [canonical] = Food(FoodTraits.Sesame) }, names), new Swaps(null));
        return Assert.Single(scorer.CollectFlags([new RecipeIngredient(rawText, canonical, null, StructuralRole.Supporting)])).DisplayName;
    }

    [Theory]
    [InlineData(StructuralRole.Defining, 0)]
    [InlineData(StructuralRole.Supporting, 1)]
    public void ASwapThatCannotCarryTheDish_IsOnlyOfferedForOtherLines(StructuralRole role, int offered) =>
        Assert.Equal(offered, Flag(Food(FoodTraits.Egg), Swap(FoodTraits.Egg) with { NotWhenDefining = true }, role: role).Candidates.Count);

    [Theory]
    [InlineData(HeatState.Unknown, Birch, 1)]
    [InlineData(HeatState.Heated, Birch, 0)]          // already cooked
    [InlineData(HeatState.Unknown, FoodTraits.None, 0)] // cooking removes nothing
    [InlineData(HeatState.Heated, FoodTraits.None, 0)]
    public void TheCookedForm_IsOnlyOffered_WhereCookingHelps(HeatState heat, FoodTraits labile, int offered) =>
        Assert.Equal(offered, Flag(Food(Birch, labile), Swap() with { Cooks = true }, heat).Candidates.Count);

    [Theory]
    [InlineData(Birch, HeatState.Heated)]
    [InlineData(FoodTraits.Egg, HeatState.Unknown)]
    public void TheHeatState_IsOnlyKeptForPollenKinds(FoodTraits contains, HeatState stored) =>
        Assert.Equal(stored, Flag(Food(contains), heat: HeatState.Heated).Heat);

    [Fact]
    public void OnARawLine_NothingOfTheSwapIsCookedAway()
    {
        var swap = Assert.Single(Flag(
            Food(FoodTraits.Egg), Swap(FoodTraits.Egg, "mus"), more: new() { ["mus"] = Food(Birch, Birch) }).Candidates);

        Assert.Equal(Birch, swap.Remaining?.Contains);
        Assert.Equal(FoodTraits.None, swap.CookedAway);
    }

    [Fact]
    public void AnotherFood_LeavesThePollenOfTheOriginalBehind_AndCooksItsOwnAway()
    {
        var swap = Assert.Single(Flag(
            Food(FoodTraits.Egg | Birch | FoodTraits.GrassPollenFoods),
            Swap(FoodTraits.Egg, "mus"),
            HeatState.Heated,
            more: new() { ["mus"] = Food(Birch, Birch) }).Candidates);

        Assert.Equal(Birch, swap.Remaining?.Contains);
        Assert.Equal(Birch, swap.CookedAway);
    }

    [Fact]
    public void ASwapTheKnowledgeBaseDoesNotRate_KeepsWhatItDoesNotFix()
    {
        var swap = Assert.Single(Flag(Food(FoodTraits.Egg | FoodTraits.Gluten), Swap(FoodTraits.Egg, "unbekannt")).Candidates);

        Assert.Equal(FoodTraits.Gluten, swap.Remaining?.Contains);
    }

    [Fact]
    public void AnUnknownLineBeforeIt_DoesNotShiftTheAmountOfTheNextLine()
    {
        var scorer = new RecipeScorer(new Profiles(new() { ["honig"] = Food(FoodTraits.Fructose) }), new Swaps(null), new FructoseDoses());

        var flags = scorer.CollectFlags(
            [
                new RecipeIngredient("1 Prise Sumach", "sumach", null, StructuralRole.Garnish),
                new RecipeIngredient("10 g Honig", "honig", new Quantity(10, "g"), StructuralRole.Supporting),
            ],
            servings: 1);

        Assert.Equal(2, flags.Count);
        Assert.Null(flags[0].Doses);
        Assert.Equal(DoseClass.Large, flags[1].Doses?[FoodTraits.Fructose]);
    }

    [Theory]
    [InlineData("3 Tomaten", "tomate", "Tomate (reif)", "Tomate (reif)")]             // the list has its own name
    [InlineData("2 EL Gerösteter Sesam", "gerösteter sesam", null, "Gerösteter Sesam")] // the line's own casing
    [InlineData("gerösteter Sesam", "gerösteter sesam", null, "Gerösteter Sesam")]
    [InlineData("1 Bund THYMIAN", "thymian", null, "thymian")]                       // capitals say nothing about the noun
    [InlineData("Sesamkörner", "gerösteter sesam", null, "gerösteter sesam")]
    [InlineData("Tomaten + 2 EL Kartoffeln", "tomaten und kartoffeln", null, "Tomaten und Kartoffeln")] // "+" is stored as "und"
    [InlineData("Brot ohne Hefe + 100 g Lachs", "brot ohne hefe mit lachs", null, "Brot ohne Hefe mit Lachs")]
    [InlineData("Milch sowie Sahne", "milch und rahm", null, "Milch und rahm")]
    public void DisplayName_ListFirst_ThenTheCasingOfTheLine(string rawText, string canonical, string? listed, string expected) =>
        Assert.Equal(expected, NameOf(rawText, canonical, listed));

    [Fact]
    public void WithoutIngredients_TheCallerIsToldWhichArgumentIsMissing() =>
        Assert.Throws<ArgumentNullException>("ingredients", () => new RecipeScorer(new Profiles([]), new Swaps(null)).CollectFlags(null!));
}
