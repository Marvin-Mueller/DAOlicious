namespace DAOlicious.Domain.Tests;

// Dictionary-based fakes for IIntoleranceProfileLookup and ISubstitutionLookup.
// No mocking framework needed — the interfaces are narrow enough.

file sealed class FakeProfileLookup(
    Dictionary<string, IntoleranceProfile> profiles,
    Dictionary<string, string>? displayNames = null) : IIntoleranceProfileLookup
{
    public IntoleranceProfile? LookupProfile(string canonicalName) =>
        profiles.TryGetValue(canonicalName, out var p) ? p : null;

    public string DisplayName(string canonicalName) =>
        displayNames is not null && displayNames.TryGetValue(canonicalName, out var d)
            ? d
            : canonicalName;
}

file sealed class FakeSubstitutionLookup(
    Dictionary<string, Substitution> substitutions) : ISubstitutionLookup
{
    public Substitution? Find(string canonicalName, CookingContext context) =>
        substitutions.TryGetValue(canonicalName, out var s) ? s : null;
}

/// <summary>Substitutions keyed by (name, context) — no Any fallback, so the passed context is observable.</summary>
file sealed class ContextSubstitutionLookup(
    Dictionary<(string Name, CookingContext Context), Substitution> substitutions) : ISubstitutionLookup
{
    public Substitution? Find(string canonicalName, CookingContext context) =>
        substitutions.TryGetValue((canonicalName, context), out var s) ? s : null;
}

// --- Helper factory for clean test data ---

file static class Profiles
{
    public static IntoleranceProfile AvoidHistamine(
        HistamineMechanisms mechanisms = HistamineMechanisms.HighHistamineContent,
        bool freshnessDependent = false) =>
        new(new HistamineProfile(ToleranceClass.Avoid, mechanisms, freshnessDependent),
            new LactoseProfile(LactoseLoad.None));

    public static IntoleranceProfile UncertainHistamine() =>
        new(new HistamineProfile(ToleranceClass.Uncertain, HistamineMechanisms.HistamineLiberator, false),
            new LactoseProfile(LactoseLoad.None));

    public static IntoleranceProfile WellTolerated() =>
        new(new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false),
            new LactoseProfile(LactoseLoad.None));

    public static IntoleranceProfile HighLactose() =>
        new(new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false),
            new LactoseProfile(LactoseLoad.High));

    /// <summary>Avoid + FreshnessDependent — freshness does NOT help (semantics: Avoid is always problematic).</summary>
    public static IntoleranceProfile AvoidFreshnessDependent() =>
        new(new HistamineProfile(ToleranceClass.Avoid, HistamineMechanisms.HighHistamineContent, true),
            new LactoseProfile(LactoseLoad.None));

    /// <summary>Uncertain + FreshnessDependent — freshness helps (semantics: Uncertain + fresh = not problematic).</summary>
    public static IntoleranceProfile UncertainFreshnessDependent() =>
        new(new HistamineProfile(ToleranceClass.Uncertain, HistamineMechanisms.HighHistamineContent, true),
            new LactoseProfile(LactoseLoad.None));
}

file static class Subs
{
    public static Substitution Lactose(string from) =>
        new(from, "Laktosefreie Alternative", CookingContext.Any, SubstitutionQuality.Equivalent, "1:1 ersetzbar");

    public static Substitution Histamine(string from) =>
        new(from, "Vertraegliche Alternative", CookingContext.Any, SubstitutionQuality.Acceptable, "Vertraegliche Alternative verwenden");
}

// ============================================================
// Actual tests
// ============================================================

public class RecipeScorerTests
{
    private static RecipeScorer MakeScorer(
        Dictionary<string, IntoleranceProfile>? profileMap = null,
        Dictionary<string, Substitution>? subMap = null)
    {
        var profiles = new FakeProfileLookup(profileMap ?? []);
        var subs = new FakeSubstitutionLookup(subMap ?? []);
        return new RecipeScorer(profiles, subs);
    }

    private static RecipeIngredient Ing(string name, StructuralRole role) =>
        new(RawText: name, CanonicalName: name, Amount: null, Role: role);

    /// <summary>A name with two meanings is looked up as the food the recipe makes of it; the flag keeps the name.</summary>
    [Theory]
    [InlineData("nudel", LactoseLoad.High)]
    [InlineData(null, LactoseLoad.Low)]
    [InlineData(" ", LactoseLoad.Low)]
    public void RatedAs_IsLookedUp_AndTheFlagKeepsTheName(string? ratedAs, LactoseLoad expected)
    {
        var low = new IntoleranceProfile(new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false), new LactoseProfile(LactoseLoad.Low));
        var scorer = MakeScorer(
            profileMap: new() { ["hörnchen"] = low, ["nudel"] = Profiles.HighLactose() },
            subMap: new() { ["nudel"] = Subs.Lactose("nudel") });

        var flag = Assert.Single(scorer.CollectFlags([Ing("hörnchen", StructuralRole.Supporting) with { RatedAs = ratedAs }]));

        Assert.Equal((expected, "hörnchen"), (flag.Lactose, flag.CanonicalName));
        Assert.Equal(ratedAs == "nudel", flag.SuggestedSubstitution is not null);
    }

    /// <summary>No relevant load => Green, HasUnfixableCore=false, no flags.</summary>
    [Fact]
    public void NoRelevantLoad_ReturnsGreen()
    {
        var scorer = MakeScorer(
            profileMap: new() { ["kartoffel"] = Profiles.WellTolerated() });

        var ingredients = new[]
        {
            Ing("kartoffel", StructuralRole.Defining),
        };

        var result = scorer.Score(ingredients, IntoleranceSettings.Default);

        Assert.Equal(Verdict.Green, result.Verdict);
        Assert.False(result.HasUnfixableCore);
        Assert.Empty(result.Flags);
    }

    /// <summary>Unknown ingredient => Green.</summary>
    [Fact]
    public void UnknownIngredient_ReturnsGreen()
    {
        var scorer = MakeScorer();
        var ingredients = new[] { Ing("unbekannte-zutat", StructuralRole.Defining) };

        var result = scorer.Score(ingredients, IntoleranceSettings.Default);

        Assert.Equal(Verdict.Green, result.Verdict);
        Assert.False(result.HasUnfixableCore);
        Assert.Empty(result.Flags);
    }

    /// <summary>Lactose High + Supporting + substitution available => Yellow, flag carries substitution.</summary>
    [Fact]
    public void LactoseHighSupportingWithSubstitution_ReturnsYellowWithFlag()
    {
        var scorer = MakeScorer(
            profileMap: new() { ["creme-fraiche"] = Profiles.HighLactose() },
            subMap: new() { ["creme-fraiche"] = Subs.Lactose("creme-fraiche") });

        var ingredients = new[] { Ing("creme-fraiche", StructuralRole.Supporting) };

        var result = scorer.Score(ingredients, IntoleranceSettings.Default);

        Assert.Equal(Verdict.Yellow, result.Verdict);
        Assert.False(result.HasUnfixableCore);
        _ = Assert.Single(result.Flags);
        var flag = result.Flags[0];
        Assert.Equal(LactoseLoad.High, flag.Lactose);
        Assert.NotNull(flag.SuggestedSubstitution);
        Assert.Equal(StructuralRole.Supporting, flag.Role);
    }

    /// <summary>Shakshuka: tomato Histamine Avoid + Liberator, Role=Defining, NO substitution => Red, HasUnfixableCore=true.</summary>
    [Fact]
    public void Shakshuka_TomatoDefiningNoSubstitution_ReturnsRed()
    {
        var scorer = MakeScorer(
            profileMap: new()
            {
                ["tomate"] = new IntoleranceProfile(
                    new HistamineProfile(
                        ToleranceClass.Avoid,
                        HistamineMechanisms.HighHistamineContent | HistamineMechanisms.HistamineLiberator,
                        false),
                    new LactoseProfile(LactoseLoad.None))
            });
        // Deliberately no substitution for tomato

        var ingredients = new[] { Ing("tomate", StructuralRole.Defining) };

        var result = scorer.Score(ingredients, IntoleranceSettings.Default);

        Assert.Equal(Verdict.Red, result.Verdict);
        Assert.True(result.HasUnfixableCore);
        _ = Assert.Single(result.Flags);
        var flag = result.Flags[0];
        Assert.Equal(StructuralRole.Defining, flag.Role);
        Assert.Equal(ToleranceClass.Avoid, flag.HistamineClass);
        Assert.True(flag.Mechanisms.HasFlag(HistamineMechanisms.HistamineLiberator));
        Assert.Null(flag.SuggestedSubstitution);
    }

    /// <summary>Problematic + Defining + substitution available => Yellow (fixable).</summary>
    [Fact]
    public void ProblematicDefiningWithSubstitution_ReturnsYellow()
    {
        var scorer = MakeScorer(
            profileMap: new() { ["problematische-zutat"] = Profiles.AvoidHistamine() },
            subMap: new() { ["problematische-zutat"] = Subs.Histamine("problematische-zutat") });

        var ingredients = new[] { Ing("problematische-zutat", StructuralRole.Defining) };

        var result = scorer.Score(ingredients, IntoleranceSettings.Default);

        Assert.Equal(Verdict.Yellow, result.Verdict);
        Assert.False(result.HasUnfixableCore);
        _ = Assert.Single(result.Flags);
        Assert.NotNull(result.Flags[0].SuggestedSubstitution);
    }

    /// <summary>Problematic + Supporting + no substitution => Yellow (can be omitted).</summary>
    [Fact]
    public void ProblematicSupportingNoSubstitution_ReturnsYellow()
    {
        var scorer = MakeScorer(
            profileMap: new() { ["problematische-zutat"] = Profiles.AvoidHistamine() });

        var ingredients = new[] { Ing("problematische-zutat", StructuralRole.Supporting) };

        var result = scorer.Score(ingredients, IntoleranceSettings.Default);

        Assert.Equal(Verdict.Yellow, result.Verdict);
        Assert.False(result.HasUnfixableCore);
        _ = Assert.Single(result.Flags);
        Assert.Null(result.Flags[0].SuggestedSubstitution);
    }

    /// <summary>Multiple Yellow ingredients, all replaceable => Yellow.</summary>
    [Fact]
    public void MultipleProblematicAllReplaceable_ReturnsYellow()
    {
        var scorer = MakeScorer(
            profileMap: new()
            {
                ["zutat-a"] = Profiles.HighLactose(),
                ["zutat-b"] = Profiles.AvoidHistamine()
            },
            subMap: new()
            {
                ["zutat-a"] = Subs.Lactose("zutat-a"),
                ["zutat-b"] = Subs.Histamine("zutat-b")
            });

        var ingredients = new[]
        {
            Ing("zutat-a", StructuralRole.Supporting),
            Ing("zutat-b", StructuralRole.Garnish)
        };

        var result = scorer.Score(ingredients, IntoleranceSettings.Default);

        Assert.Equal(Verdict.Yellow, result.Verdict);
        Assert.False(result.HasUnfixableCore);
        Assert.Equal(2, result.Flags.Count);
    }

    /// <summary>One Red ingredient + multiple Green => Red dominates.</summary>
    [Fact]
    public void OneRedIngredientWithGreenOthers_ReturnsRed()
    {
        var scorer = MakeScorer(
            profileMap: new()
            {
                ["tomate"] = Profiles.AvoidHistamine(),
                ["kartoffel"] = Profiles.WellTolerated()
            });
        // No substitution for tomato

        var ingredients = new[]
        {
            Ing("tomate", StructuralRole.Defining),
            Ing("kartoffel", StructuralRole.Supporting),
            Ing("unbekannt", StructuralRole.Garnish)
        };

        var result = scorer.Score(ingredients, IntoleranceSettings.Default);

        Assert.Equal(Verdict.Red, result.Verdict);
        Assert.True(result.HasUnfixableCore);
        _ = Assert.Single(result.Flags); // Only tomato is problematic
    }

    // --- Freshness tests (semantics: freshness only mitigates Uncertain, NOT Avoid) ---

    /// <summary>
    /// Avoid + FreshnessDependent + AssumeFresh=true => ALWAYS problematic (freshness does NOT rescue Avoid).
    /// Scombroid fish: even fresh they are Avoid => Red (Defining, no substitution).
    /// </summary>
    [Fact]
    public void Avoid_FreshnessDependent_AssumeFreshTrue_Defining_IsStillRed()
    {
        var scorer = MakeScorer(
            profileMap: new() { ["thunfisch"] = Profiles.AvoidFreshnessDependent() });

        var ingredients = new[] { Ing("thunfisch", StructuralRole.Defining) };
        var settings = IntoleranceSettings.Default; // AssumeFresh = true

        var result = scorer.Score(ingredients, settings);

        // Avoid is not neutralised => Red (Defining, no substitution)
        Assert.Equal(Verdict.Red, result.Verdict);
        Assert.True(result.HasUnfixableCore);
        _ = Assert.Single(result.Flags);
        Assert.True(result.Flags[0].FreshnessDependent);
    }

    /// <summary>Avoid + FreshnessDependent + AssumeFresh=true => ALWAYS problematic => Supporting => Yellow.</summary>
    [Fact]
    public void Avoid_FreshnessDependent_AssumeFreshTrue_Supporting_IsYellow()
    {
        var scorer = MakeScorer(
            profileMap: new() { ["thunfisch"] = Profiles.AvoidFreshnessDependent() });

        var ingredients = new[] { Ing("thunfisch", StructuralRole.Supporting) };
        var settings = IntoleranceSettings.Default; // AssumeFresh = true

        var result = scorer.Score(ingredients, settings);

        // Avoid not neutralised, Supporting can be omitted => Yellow
        Assert.Equal(Verdict.Yellow, result.Verdict);
        Assert.False(result.HasUnfixableCore);
        _ = Assert.Single(result.Flags);
        Assert.True(result.Flags[0].FreshnessDependent);
    }

    /// <summary>Uncertain + FreshnessDependent + AssumeFresh=true => NOT problematic => Green.</summary>
    [Fact]
    public void Uncertain_FreshnessDependent_AssumeFreshTrue_ReturnsGreen()
    {
        var scorer = MakeScorer(
            profileMap: new() { ["frischer-fisch"] = Profiles.UncertainFreshnessDependent() });

        var ingredients = new[] { Ing("frischer-fisch", StructuralRole.Defining) };
        var settings = IntoleranceSettings.Default; // AssumeFresh = true

        var result = scorer.Score(ingredients, settings);

        // Uncertain + fresh => neutralised => Green, no flag
        Assert.Equal(Verdict.Green, result.Verdict);
        Assert.False(result.HasUnfixableCore);
        Assert.Empty(result.Flags);
    }

    /// <summary>Uncertain + FreshnessDependent + AssumeFresh=false => problematic.</summary>
    [Fact]
    public void Uncertain_FreshnessDependent_AssumeFreshFalse_IsProblematic()
    {
        var scorer = MakeScorer(
            profileMap: new() { ["frischer-fisch"] = Profiles.UncertainFreshnessDependent() });

        var ingredients = new[] { Ing("frischer-fisch", StructuralRole.Defining) };
        var settings = new IntoleranceSettings(HistamineActive: true, LactoseActive: true, AssumeFresh: false);

        var result = scorer.Score(ingredients, settings);

        // No substitution + Defining => Red
        Assert.Equal(Verdict.Red, result.Verdict);
        Assert.True(result.HasUnfixableCore);
        _ = Assert.Single(result.Flags);
        Assert.True(result.Flags[0].FreshnessDependent);
    }

    /// <summary>
    /// Uncertain + FreshnessDependent=false + AssumeFresh=true => problematic
    /// (freshness only mitigates when freshness_dependent=true).
    /// </summary>
    [Fact]
    public void Uncertain_NotFreshnessDependent_AssumeFreshTrue_IsProblematic()
    {
        // UncertainHistamine() has FreshnessDependent=false
        var scorer = MakeScorer(
            profileMap: new() { ["erdbeere"] = Profiles.UncertainHistamine() });

        var ingredients = new[] { Ing("erdbeere", StructuralRole.Supporting) };
        var settings = IntoleranceSettings.Default; // AssumeFresh = true

        var result = scorer.Score(ingredients, settings);

        // FreshnessDependent=false => freshness mitigation does not apply => problematic
        Assert.Equal(Verdict.Yellow, result.Verdict);
        _ = Assert.Single(result.Flags);
        Assert.Equal(ToleranceClass.Uncertain, result.Flags[0].HistamineClass);
        Assert.False(result.Flags[0].FreshnessDependent);
    }

    /// <summary>WellTolerated + FreshnessDependent=true => NEVER problematic (both AssumeFresh directions).</summary>
    [Fact]
    public void WellTolerated_FreshnessDependent_NeverProblematic_AssumeFreshTrue()
    {
        var profile = new IntoleranceProfile(
            new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, true),
            new LactoseProfile(LactoseLoad.None));
        var scorer = MakeScorer(profileMap: new() { ["seelachs"] = profile });

        var result = scorer.Score([Ing("seelachs", StructuralRole.Defining)], IntoleranceSettings.Default);

        Assert.Equal(Verdict.Green, result.Verdict);
        Assert.Empty(result.Flags);
    }

    [Fact]
    public void WellTolerated_FreshnessDependent_NeverProblematic_AssumeFreshFalse()
    {
        var profile = new IntoleranceProfile(
            new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, true),
            new LactoseProfile(LactoseLoad.None));
        var scorer = MakeScorer(profileMap: new() { ["seelachs"] = profile });
        var settings = new IntoleranceSettings(HistamineActive: true, LactoseActive: true, AssumeFresh: false);

        var result = scorer.Score([Ing("seelachs", StructuralRole.Defining)], settings);

        Assert.Equal(Verdict.Green, result.Verdict);
        Assert.Empty(result.Flags);
    }

    /// <summary>Avoid + FreshnessDependent + AssumeFresh=false => also problematic (was already the case before).</summary>
    [Fact]
    public void Avoid_FreshnessDependent_AssumeFreshFalse_IsProblematic()
    {
        var scorer = MakeScorer(
            profileMap: new() { ["thunfisch"] = Profiles.AvoidFreshnessDependent() });

        var ingredients = new[] { Ing("thunfisch", StructuralRole.Defining) };
        var settings = new IntoleranceSettings(HistamineActive: true, LactoseActive: true, AssumeFresh: false);

        var result = scorer.Score(ingredients, settings);

        // No substitution + Defining => Red
        Assert.Equal(Verdict.Red, result.Verdict);
        Assert.True(result.HasUnfixableCore);
        _ = Assert.Single(result.Flags);
        Assert.True(result.Flags[0].FreshnessDependent);
    }

    /// <summary>Histamine inactive: histamine ingredient ignored, only lactose counts.</summary>
    [Fact]
    public void HistamineInactive_HistamineIngredientIgnored()
    {
        var scorer = MakeScorer(
            profileMap: new() { ["rotwein"] = Profiles.AvoidHistamine() });

        var ingredients = new[] { Ing("rotwein", StructuralRole.Defining) };
        var settings = new IntoleranceSettings(HistamineActive: false, LactoseActive: true, AssumeFresh: true);

        var result = scorer.Score(ingredients, settings);

        Assert.Equal(Verdict.Green, result.Verdict);
        Assert.Empty(result.Flags);
    }

    /// <summary>Lactose inactive: lactose ingredient ignored.</summary>
    [Fact]
    public void LactoseInactive_LactoseIngredientIgnored()
    {
        var scorer = MakeScorer(
            profileMap: new() { ["butter"] = Profiles.HighLactose() });

        var ingredients = new[] { Ing("butter", StructuralRole.Supporting) };
        var settings = new IntoleranceSettings(HistamineActive: true, LactoseActive: false, AssumeFresh: true);

        var result = scorer.Score(ingredients, settings);

        Assert.Equal(Verdict.Green, result.Verdict);
        Assert.Empty(result.Flags);
    }

    /// <summary>Uncertain histamine counts as problematic.</summary>
    [Fact]
    public void UncertainHistamine_IsProblematic()
    {
        var scorer = MakeScorer(
            profileMap: new() { ["erdbeere"] = Profiles.UncertainHistamine() });

        var ingredients = new[] { Ing("erdbeere", StructuralRole.Garnish) };

        var result = scorer.Score(ingredients, IntoleranceSettings.Default);

        // No substitution, but Garnish => Yellow
        Assert.Equal(Verdict.Yellow, result.Verdict);
        Assert.False(result.HasUnfixableCore);
        _ = Assert.Single(result.Flags);
        Assert.Equal(ToleranceClass.Uncertain, result.Flags[0].HistamineClass);
    }

    /// <summary>LactoseLoad.Low is NOT problematic (residual lactose in hard cheese/butter — below threshold).</summary>
    [Fact]
    public void LactoseLow_IsNotProblematic()
    {
        var profile = new IntoleranceProfile(
            new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false),
            new LactoseProfile(LactoseLoad.Low));

        var scorer = MakeScorer(profileMap: new() { ["butter"] = profile });
        var result = scorer.Score([Ing("butter", StructuralRole.Supporting)], IntoleranceSettings.Default);

        Assert.Equal(Verdict.Green, result.Verdict);
        Assert.False(result.HasUnfixableCore);
        Assert.Empty(result.Flags);
    }

    /// <summary>Flag carries full justification (mechanisms, FreshnessDependent, lactose).</summary>
    [Fact]
    public void Flag_CarriesFullJustification()
    {
        var profile = new IntoleranceProfile(
            new HistamineProfile(
                ToleranceClass.Avoid,
                HistamineMechanisms.HighHistamineContent | HistamineMechanisms.DaoInhibitor,
                false),
            new LactoseProfile(LactoseLoad.High));

        var sub = new Substitution("kombo", "Alternative", CookingContext.Any, SubstitutionQuality.Acceptable, "Hinweis");

        var scorer = MakeScorer(
            profileMap: new() { ["kombo"] = profile },
            subMap: new() { ["kombo"] = sub });

        var result = scorer.Score(
            [Ing("kombo", StructuralRole.Supporting)],
            IntoleranceSettings.Default);

        Assert.Equal(Verdict.Yellow, result.Verdict);
        _ = Assert.Single(result.Flags);
        var flag = result.Flags[0];
        Assert.Equal(ToleranceClass.Avoid, flag.HistamineClass);
        Assert.True(flag.Mechanisms.HasFlag(HistamineMechanisms.HighHistamineContent));
        Assert.True(flag.Mechanisms.HasFlag(HistamineMechanisms.DaoInhibitor));
        Assert.False(flag.FreshnessDependent);
        Assert.Equal(LactoseLoad.High, flag.Lactose);
        Assert.NotNull(flag.SuggestedSubstitution);
        Assert.Equal(SubstitutionQuality.Acceptable, flag.SuggestedSubstitution.Quality);
    }

    [Fact]
    public void CollectFlags_KeepsEveryPotentiallyProblematicIngredient_ForPerPersonEvaluation()
    {
        var lowLactose = new IntoleranceProfile(
            new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false),
            new LactoseProfile(LactoseLoad.Low));

        var scorer = MakeScorer(profileMap: new()
        {
            ["kabeljau"] = Profiles.UncertainFreshnessDependent(),
            ["butter"] = lowLactose,
            ["reis"] = Profiles.WellTolerated(),
        });

        IReadOnlyList<RecipeIngredient> ingredients =
            [Ing("kabeljau", StructuralRole.Defining), Ing("butter", StructuralRole.Supporting), Ing("reis", StructuralRole.Supporting)];

        // Default settings flag nothing here ...
        Assert.Empty(scorer.Score(ingredients, IntoleranceSettings.Default).Flags);

        // ... but both candidates are persisted so stricter people can be evaluated later.
        var flags = scorer.CollectFlags(ingredients);
        Assert.Equal(["kabeljau", "butter"], flags.Select(f => f.CanonicalName));
    }

    // ------------------------------------------------------------------
    // Cooking context (determined during ingest, steers the substitution)
    // ------------------------------------------------------------------

    private static RecipeScorer MakeContextScorer(
        Dictionary<string, IntoleranceProfile> profileMap,
        Dictionary<(string Name, CookingContext Context), Substitution> subMap) =>
        new(new FakeProfileLookup(profileMap), new ContextSubstitutionLookup(subMap));

    [Fact]
    public void RecipeIngredient_ContextDefaultsToAny()
    {
        var ingredient = new RecipeIngredient("Butter", "butter", null, StructuralRole.Supporting);
        Assert.Equal(CookingContext.Any, ingredient.Context);
    }

    /// <summary>Wine only replaceable in a sauce: defining wine in a sauce => Yellow.</summary>
    [Fact]
    public void Defining_ReplaceableOnlyInItsContext_IsYellow()
    {
        var sub = new Substitution("rotwein", "Traubensaft", CookingContext.Sauce,
            SubstitutionQuality.Noticeable, "Saeure annaehernd ersetzbar");
        var scorer = MakeContextScorer(
            new() { ["rotwein"] = Profiles.AvoidHistamine() },
            new() { [("rotwein", CookingContext.Sauce)] = sub });

        var result = scorer.Score(
            [new RecipeIngredient("Rotwein zum Abloeschen", "rotwein", null, StructuralRole.Defining, CookingContext.Sauce)],
            IntoleranceSettings.Default);

        Assert.Equal(Verdict.Yellow, result.Verdict);
        Assert.False(result.HasUnfixableCore);
        var flag = Assert.Single(result.Flags);
        Assert.Equal(sub, flag.SuggestedSubstitution);
    }

    /// <summary>Same ingredient without a sauce context: no substitution => defining => Red.</summary>
    [Fact]
    public void Defining_SubstitutionForOtherContextOnly_IsRed()
    {
        var sub = new Substitution("rotwein", "Traubensaft", CookingContext.Sauce,
            SubstitutionQuality.Noticeable, "Saeure annaehernd ersetzbar");
        var scorer = MakeContextScorer(
            new() { ["rotwein"] = Profiles.AvoidHistamine() },
            new() { [("rotwein", CookingContext.Sauce)] = sub });

        var result = scorer.Score(
            [new RecipeIngredient("Rotwein", "rotwein", null, StructuralRole.Defining, CookingContext.Any)],
            IntoleranceSettings.Default);

        Assert.Equal(Verdict.Red, result.Verdict);
        Assert.True(result.HasUnfixableCore);
        Assert.Null(Assert.Single(result.Flags).SuggestedSubstitution);
    }

    /// <summary>The context only picks the substitution — it never changes the intrinsic load.</summary>
    [Theory]
    [InlineData(CookingContext.Any)]
    [InlineData(CookingContext.Searing)]
    [InlineData(CookingContext.Baking)]
    [InlineData(CookingContext.RawTopping)]
    [InlineData(CookingContext.Sauce)]
    public void Context_DoesNotChangeLoad(CookingContext context)
    {
        var scorer = MakeContextScorer(
            new() { ["kartoffel"] = Profiles.WellTolerated(), ["sahne"] = Profiles.HighLactose() },
            []);

        var green = scorer.Score(
            [new RecipeIngredient("Kartoffel", "kartoffel", null, StructuralRole.Defining, context)],
            IntoleranceSettings.Default);
        var flagged = scorer.Score(
            [new RecipeIngredient("Sahne", "sahne", null, StructuralRole.Supporting, context)],
            IntoleranceSettings.Default);

        Assert.Equal(Verdict.Green, green.Verdict);
        _ = Assert.Single(flagged.Flags);
    }
}
