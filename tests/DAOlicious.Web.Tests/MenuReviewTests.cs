using DAOlicious.Web.EatingOut;
using DAOlicious.Web.Import;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace DAOlicious.Web.Tests;

/// <summary>The household's corrections of a read menu (wish 14c).</summary>
public sealed class MenuReviewTests
{
    private static readonly MenuDraft Read = new(1, "it", [
        new("Spaghetti", "pasta", [new("peperoni", "Peperoni", Main: true), new("aglio", "Knoblauch", Main: false)]),
    ]);

    private static MenuDraft Apply(string lines) =>
        MenuReview.Apply(Read, new FormCollection(new Dictionary<string, StringValues>
        {
            ["name-0"] = "Spaghetti",
            ["lines-0"] = lines,
            ["language"] = "it",
        }));

    [Fact]
    public void CorrectedMainLine_KeepsTheMainMark()
    {
        var lines = Apply("Tomate\nKnoblauch").Dishes[0].Lines;

        Assert.Equal([new("Tomate", "Tomate", true), new("aglio", "Knoblauch", false)], lines);
    }

    [Fact]
    public void KeptMainLineMoved_NewLineAtItsPlaceIsNotMain()
    {
        var lines = Apply("Zwiebel\nPeperoni").Dishes[0].Lines;

        Assert.Equal([new("Zwiebel", "Zwiebel", false), new("peperoni", "Peperoni", true)], lines);
    }

    [Fact]
    public void RenamedDish_DropsTheReadType_SameNameKeepsIt()
    {
        static MenuDraft Named(string name)
        {
            return MenuReview.Apply(Read, new FormCollection(new Dictionary<string, StringValues> { ["name-0"] = name }));
        }

        Assert.Null(Named("Panna cotta").Dishes[0].Type);
        Assert.Equal("pasta", Named("spaghetti").Dishes[0].Type);
    }
}
