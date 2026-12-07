namespace DAOlicious.Data.Tests;

/// <summary>Tolerant search over title and ingredient names (ADR 0012).</summary>
public sealed class RecipeSearchTests
{
    private static readonly string[] GratinIngredients = ["kartoffel", "sahne", "käse"];

    private static int Score(string query, string title, params string[] ingredients) =>
        RecipeSearch.Parse(query).Score(title, ingredients);

    [Theory]
    [InlineData("gratin")]          // word in the title
    [InlineData("Kartof")]          // start of a word, while typing
    [InlineData("KARTOFFELGRATIN")] // case does not matter
    [InlineData("kartofel")]        // one letter missing
    [InlineData("katroffel")]       // two letters swapped
    [InlineData("sahne")]           // ingredient
    [InlineData("kase")]            // umlaut typed without dots
    [InlineData("kaese")]           // umlaut typed as ae
    [InlineData("sahne kartoffel")] // every word has to match, order does not matter
    public void Finds_Gratin(string query) =>
        Assert.True(Score(query, "Kartoffelgratin mit Sahne", GratinIngredients) > 0);

    [Theory]
    [InlineData("tomate")]
    [InlineData("sahne tomate")]   // one word without a match excludes the recipe
    [InlineData("kx")]             // short words only match as a word start, never as a typo
    public void DoesNotFind_Gratin(string query) =>
        Assert.Equal(0, Score(query, "Kartoffelgratin", GratinIngredients));

    [Fact]
    public void Finds_PartOfCompoundWord() =>
        Assert.True(Score("tomate", "Pasta", "kirschtomaten") > 0);

    [Fact]
    public void Accents_AreIgnored() =>
        Assert.True(Score("creme fraiche", "Pasta mit Crème fraîche") > 0);

    [Fact]
    public void TitleHit_RanksAboveIngredientHit() =>
        Assert.True(Score("sahne", "Sahnesauce", "mehl") > Score("sahne", "Gratin", "sahne"));

    [Fact]
    public void ExactWord_RanksAboveTypo() =>
        Assert.True(Score("reis", "Reis", "x") > Score("reiss", "Reis", "x"));

    [Fact]
    public void EmptyQuery_MatchesEverything()
    {
        var search = RecipeSearch.Parse("  ,  ");
        Assert.True(search.IsEmpty);
        Assert.True(search.Score("Irgendwas", null) > 0);
    }

    [Theory]
    [InlineData("Käse", "kase")]
    [InlineData("Kaese", "kase")]
    [InlineData("Soße", "sosse")]
    [InlineData("Crème-Brûlée!", "creme brulee ")]
    public void Normalize_FoldsSpellings(string input, string expected) =>
        Assert.Equal(expected, RecipeSearch.Normalize(input));
}
