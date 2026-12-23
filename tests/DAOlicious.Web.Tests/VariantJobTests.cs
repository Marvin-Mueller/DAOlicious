using DAOlicious.Web.Import;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Tests;

/// <summary>Writing an adapted version on request runs as a background job.</summary>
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
        var onOurs = jobs.EnqueueVariant("gratin", "2=Hafersahne", "own:home");
        Assert.NotEqual(first.Id, onOurs.Id);
        Assert.Equal("own:home", onOurs.VariantBase);
        Assert.Equal(first.Id, jobs.EnqueueVariant("gratin", "2=Hafersahne", "original").Id);
    }

    [Fact]
    public void Arguments_OnOurVersion_NameTheBase_RejectAnUnsafeOne()
    {
        Assert.Equal(["--base", "own:home", "--swap", "1=Hafersahne"], PythonRecipeImporter.VariantArguments("gratin", "1=Hafersahne", "own:home"));
        Assert.Equal(["--swap", "1=Hafersahne"], PythonRecipeImporter.VariantArguments("gratin", "1=Hafersahne", "original"));
        Assert.Null(PythonRecipeImporter.VariantArguments("gratin", "1=Hafersahne", "own:"));
        Assert.Null(PythonRecipeImporter.VariantArguments("gratin", "1=Hafersahne", "own:../x"));
        Assert.Null(PythonRecipeImporter.VariantArguments("gratin", "1=Hafersahne", "--db"));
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

    [Fact]
    public void Outcome_StoppedForMemory_KeepsTheCauseBehindItsOwnText()
    {
        var stopped = PythonRecipeImporter.VariantOutcome(ImportOutcome.OutOfMemory(), "gratin");

        Assert.False(stopped.IsSuccess);
        Assert.True(stopped.StoppedForMemory);
        Assert.Equal("Recipe.Variant.Failed", stopped.Message.Key);
    }
}
