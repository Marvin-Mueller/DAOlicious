using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Tests;

/// <summary>The household's one-time review of a written variant in recipe extras (wish 15c stage 2).</summary>
public sealed class VariantAnswerTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "dao-variant-" + Guid.NewGuid().ToString("N") + ".json");

    /// <inheritdoc/>
    public void Dispose() => File.Delete(_path);

    [Fact]
    public void Answer_IsStoredPerVariant_ReplacedByALaterOne_AndSurvivesAReload()
    {
        var store = new RecipeExtrasStore(_path);

        store.SetVariantAnswer("gratin", "gratin|1=Hafersahne", accepted: false);
        store.SetVariantAnswer("gratin", "gratin|2=Reismehl", accepted: true);
        store.SetVariantAnswer("gratin", "gratin|1=Hafersahne", accepted: true);
        store.SetVariantAnswer("gratin", " ", accepted: true);

        var answers = new RecipeExtrasStore(_path).Get("gratin").Variants;
        Assert.NotNull(answers);
        Assert.Equal(2, answers.Count);
        Assert.True(answers["gratin|1=Hafersahne"]);
        Assert.True(answers["gratin|2=Reismehl"]);
    }
}
