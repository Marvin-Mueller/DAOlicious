using DAOlicious.Domain;
using DAOlicious.Knowledge;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Tests for SubstitutionRepository against the embedded substitutions.json starter set.
/// Rationale for testing against the real embedded set (not a test fixture JSON):
/// - The starter set IS the spec; testing a separate fixture just duplicates it.
/// - Embedded resource loading is part of what we want to validate.
/// - All required test cases are directly expressible via the spec's entries.
/// The only exception is the invalid-enum-value test, which uses a dedicated
/// test double / invalid JSON string to trigger the fail-fast path.
/// </summary>
public class SubstitutionRepositoryTests
{
    private readonly SubstitutionRepository _sut = new();

    // -----------------------------------------------------------------------
    // Context match: Butter Searing vs. Baking
    // -----------------------------------------------------------------------

    [Fact]
    public void Butter_Searing_Returns_VegetableOil_Equivalent()
    {
        var result = _sut.Find("butter", CookingContext.Searing);

        Assert.NotNull(result);
        Assert.Equal(SubstitutionQuality.Equivalent, result.Quality);
        Assert.Equal(CookingContext.Searing, result.Context);
    }

    [Fact]
    public void Butter_Baking_Returns_Noticeable_Variant()
    {
        var result = _sut.Find("butter", CookingContext.Baking);

        Assert.NotNull(result);
        Assert.Equal(SubstitutionQuality.Noticeable, result.Quality);
        Assert.Equal(CookingContext.Baking, result.Context);
    }

    // -----------------------------------------------------------------------
    // Any fallback + quality preference: Crème fraîche without specific context
    // -----------------------------------------------------------------------

    [Fact]
    public void CremeFraiche_Any_Returns_Equivalent_LactoseFreeVariant()
    {
        // CookingContext.Any => should prefer the Equivalent entry (lactose-free crème fraîche)
        // over the Acceptable Sauce entry (coconut milk).
        var result = _sut.Find("crème fraîche", CookingContext.Any);

        Assert.NotNull(result);
        Assert.Equal(SubstitutionQuality.Equivalent, result.Quality);
        Assert.Equal(CookingContext.Any, result.Context);
    }

    [Fact]
    public void CremeFraiche_Sauce_Returns_Coconut_Acceptable()
    {
        // Sauce context: exact match (coconut milk, Acceptable) preferred over Any/Equivalent
        // because exact context wins, then quality is secondary.
        var result = _sut.Find("crème fraîche", CookingContext.Sauce);

        Assert.NotNull(result);
        Assert.Equal(CookingContext.Sauce, result.Context);
        Assert.Equal(SubstitutionQuality.Acceptable, result.Quality);
    }

    // -----------------------------------------------------------------------
    // Red wine in Sauce context
    // -----------------------------------------------------------------------

    [Fact]
    public void RedWine_Sauce_Returns_GrapeJuice_Noticeable_WithNote()
    {
        var result = _sut.Find("rotwein", CookingContext.Sauce);

        Assert.NotNull(result);
        Assert.Equal(SubstitutionQuality.Noticeable, result.Quality);
        Assert.False(string.IsNullOrWhiteSpace(result.Note),
            "Note must mark the perceptibility.");
    }

    // -----------------------------------------------------------------------
    // Tomato is deliberately NOT in the knowledge base (Red/Shakshuka case)
    // -----------------------------------------------------------------------

    [Fact]
    public void Tomato_Returns_Null()
    {
        var result = _sut.Find("tomate", CookingContext.Any);

        Assert.Null(result);
    }

    // -----------------------------------------------------------------------
    // Unknown ingredient
    // -----------------------------------------------------------------------

    [Fact]
    public void UnknownIngredient_Returns_Null()
    {
        var result = _sut.Find("xyzunknownxyz", CookingContext.Any);

        Assert.Null(result);
    }

    // -----------------------------------------------------------------------
    // Butter in sauces and on bread → lactose-free butter (Any fallback)
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData(CookingContext.Any)]
    [InlineData(CookingContext.Sauce)]
    [InlineData(CookingContext.RawTopping)]
    public void Butter_OutsideSearingAndBaking_Returns_LactoseFreeButter(CookingContext context)
    {
        var result = _sut.Find("butter", context);

        Assert.NotNull(result);
        Assert.Equal("Laktosefreie Butter", result.ToDisplay);
        Assert.Equal(SubstitutionQuality.Equivalent, result.Quality);
        Assert.True(result.Fixes!.Lactose);
        Assert.Equal(FoodTraits.None, result.Fixes.Traits);
    }

    // -----------------------------------------------------------------------
    // Normalisation: case and whitespace are ignored
    // -----------------------------------------------------------------------

    [Fact]
    public void Find_IsCaseAndWhitespaceInsensitive()
    {
        var result = _sut.Find("  Butter  ", CookingContext.Searing);

        Assert.NotNull(result);
        Assert.Equal(SubstitutionQuality.Equivalent, result.Quality);
    }

    // -----------------------------------------------------------------------
    // Cream (Sahne / Rahm)
    // -----------------------------------------------------------------------

    [Fact]
    public void Cream_Any_Returns_Equivalent()
    {
        var result = _sut.Find("sahne", CookingContext.Any);

        Assert.NotNull(result);
        Assert.Equal(SubstitutionQuality.Equivalent, result.Quality);
    }

    // -----------------------------------------------------------------------
    // Mozzarella
    // -----------------------------------------------------------------------

    [Fact]
    public void Mozzarella_Any_Returns_Equivalent()
    {
        var result = _sut.Find("mozzarella", CookingContext.Any);

        Assert.NotNull(result);
        Assert.Equal(SubstitutionQuality.Equivalent, result.Quality);
    }

    // -----------------------------------------------------------------------
    // Lactose-free variants for fresh dairy products (Schmand, Frischkäse, …)
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData("schmand", "Laktosefreier Schmand")]
    [InlineData("frischkäse", "Laktosefreier Frischkäse")]
    [InlineData("frischkaese", "Laktosefreier Frischkäse")]
    [InlineData("quark", "Laktosefreier Quark")]
    [InlineData("mascarpone", "Laktosefreier Mascarpone")]
    [InlineData("milch", "Laktosefreie Milch")]
    public void FreshDairy_Any_Returns_LactoseFreeEquivalent(string canonical, string expectedDisplay)
    {
        var result = _sut.Find(canonical, CookingContext.Any);

        Assert.NotNull(result);
        Assert.Equal(SubstitutionQuality.Equivalent, result.Quality);
        Assert.Equal(expectedDisplay, result.ToDisplay);
    }

    // -----------------------------------------------------------------------
    // Invariant: every fresh product recorded as high lactose MUST have a
    // substitute, otherwise it wrongly ends up red when load-bearing.
    // (exactly the bug pattern that affected Schmand/Frischkaese/H-Milch)
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData("h-milch")]
    [InlineData("pasteurisierte milch")]
    [InlineData("rohmilch")]
    [InlineData("molke")]
    [InlineData("schichtkäse")]
    [InlineData("ziegenfrischkäse")]
    [InlineData("angesäuerte buttermilch")]
    [InlineData("saure sahne")]
    public void NewlyMappedHighLactose_HasSubstitution(string canonical)
    {
        var result = _sut.Find(canonical, CookingContext.Any);

        Assert.NotNull(result);
    }

    // -----------------------------------------------------------------------
    // Fermented products with histamine: a lactose-free substitute exists,
    // but the note must make clear that only the lactose is solved.
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData("joghurt")]
    [InlineData("kefir")]
    [InlineData("sauerrahm")]
    public void FermentedDairy_Substitution_Note_WarnsAboutHistamine(string canonical)
    {
        var result = _sut.Find(canonical, CookingContext.Any);

        Assert.NotNull(result);
        Assert.Contains("Histamin", result.Note, StringComparison.Ordinal);
    }

    // -----------------------------------------------------------------------
    // Invalid enum value in JSON => exception on load (fail fast)
    // -----------------------------------------------------------------------

    [Fact]
    public void InvalidEnumInJson_ThrowsOnLoad()
    {
        const string badJson = """
            [
              {
                "fromCanonical": "testZutat",
                "toDisplay": "Ersatz",
                "context": "INVALID_CONTEXT",
                "quality": "Equivalent",
                "note": ""
              }
            ]
            """;

        _ = Assert.Throws<InvalidOperationException>(() =>
            _ = SubstitutionRepository.LoadFromJson(badJson));
    }
}
