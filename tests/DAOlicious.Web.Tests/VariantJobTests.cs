using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Tests;

/// <summary>Writing an adapted version on request runs as a background job (wish 15c stage 2).</summary>
public sealed class VariantJobTests
{
    [Fact]
    public void Enqueue_KeepsOneJobPerRecipeAndSwaps()
    {
        var jobs = new ImportJobScheduler(TimeProvider.System);

        var first = jobs.EnqueueVariant("gratin", "2=Hafersahne");
        var again = jobs.EnqueueVariant("gratin", "2=Hafersahne");
        var other = jobs.EnqueueVariant("gratin", "2=Laktosefreie Sahne");

        Assert.Equal(first.Id, again.Id);
        Assert.NotEqual(first.Id, other.Id);
        Assert.Equal((ImportJobKind.Variant, "gratin", "2=Hafersahne"), (first.Kind, first.RecipeId, first.Swaps));
    }

    [Fact]
    public void Arguments_OneSwapEach_RejectMalformedKeysAndIds()
    {
        Assert.Equal(["--swap", "1=Hafersahne", "--swap", "4=Reismehl"], PythonRecipeImporter.VariantArguments("gratin", "1=Hafersahne|4=Reismehl"));
        Assert.Null(PythonRecipeImporter.VariantArguments("gratin", "x=Hafersahne"));
        Assert.Null(PythonRecipeImporter.VariantArguments("gratin", "1="));
        Assert.Null(PythonRecipeImporter.VariantArguments("--db", "1=Hafersahne"));
        Assert.Null(PythonRecipeImporter.VariantArguments("gratin", ""));
    }

    [Fact]
    public void Outcome_OnlyWrittenIsASuccess()
    {
        var written = PythonRecipeImporter.VariantOutcome(ImportOutcome.Success(TextRef.Raw("written\n")), "gratin");
        Assert.True(written.IsSuccess);
        Assert.Equal("gratin", written.RecipeId);

        foreach (var answer in new[] { "off", "failed", "missing" })
        {
            Assert.False(PythonRecipeImporter.VariantOutcome(ImportOutcome.Success(TextRef.Raw(answer)), "gratin").IsSuccess);
        }

        Assert.False(PythonRecipeImporter.VariantOutcome(ImportOutcome.Failed(new TextRef("Import.Error.Timeout", 60)), "gratin").IsSuccess);
    }
}
