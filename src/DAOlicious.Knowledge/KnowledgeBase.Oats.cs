using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Oats in the name of a food that is more than oats ("Haferflocken-Kekse", "Brot (Haferflocken)", "Haferflocken-Drink").</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>
    /// Gluten-free oats replace the oats only. They are no swap for a line that keeps gluten from another food, nor
    /// for a product that is bought ready. An unknown noun behind the oats counts as such a product: a missing swap
    /// is the strict side.
    /// </summary>
    private bool LeavesGlutenBesideOats(TraitEntry source, TraitAlternative swap, TraitMatch match, string canonicalName, string line)
    {
        if (!IsOats(source))
        {
            return false;
        }

        var offeredInstead = OnlyInAlternative(swap.ToDisplay, canonicalName, line);
        if (match.EntriesInLine.Any(e => !IsOats(e) && !e.Grain.HasFlag(GrainRole.Purpose) && !offeredInstead.Contains(e.Key)
            && (e.Contains.HasFlag(FoodTraits.Gluten) || MayNeedItsOwnSwap(e))))
        {
            return true;
        }

        var text = OatWord().IsMatch(line) ? line : canonicalName;
        return MadeWithOats().IsMatch(text) || OatProduct().IsMatch(NoFurtherFood().Replace(text, string.Empty))
            || OatWord().Matches(text).Any(o => IsNamedOn(text, OatForm().Match(text, o.Index + o.Length) is { Success: true } form ? form.Index + form.Length : o.Index + o.Length));
    }

    /// <summary>The grain in any form and the porridge made of it, but not oat flour or drink, which are products of their own.</summary>
    private static bool IsOats(TraitEntry entry) =>
        FamilyOf(entry) is "hafer" or "haferkorn" or "haferkleie" or "porridge";

    [GeneratedRegex(@"(?:hafer\p{L}*|porridge)(?:[\s-]*(?:mischung|mix)(?<=porridge[\s-]*\p{L}+)(?!\p{L}))?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OatWord();

    /// <summary>"Haferflocken mit <b>Haferdrink</b>": the word goes on with more than a form of the grain, so its gluten stays.</summary>
    [GeneratedRegex(@"hafer(?!(?:vollkorn|zart|fein|kleie)?(?:flocken?|fl(?:ö|oe)ckli|kleie|korns?|k(?:ö|oe)rnern?|kerne?n?|gr(?:ü|ue)tze|schrot|brei|porridge)?(?!\p{L}))\p{L}+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OatProduct();

    /// <summary>What the packet says of the flakes ("Haferflocken <b>Zartblatt</b>", "Haferflocken <b>Kernige</b>").</summary>
    [GeneratedRegex(@"\G(?:[\s-]+(?:typ|(?:zart|fein|gro(?:ss|ß)|klein)(?:blatt|flocken?)?|(?:zart|fein|kernig|grob|gro(?:ss|ß)|klein|bl(?:ü|ue)tenzart)e?[nrs]?|hafer(?:flocken|kleie|korn|k(?:ö|oe)rner)?|porridge|brei)(?!\p{L}))+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OatForm();

    /// <summary>"Bratlinge mit Haferflocken", "Drink aus Hafer": the oats say what the product is made of, those of "Joghurt mit Haferflocken" do not.</summary>
    [GeneratedRegex("""
        (?:
            (?:bratlinge?n?|burger|patt(?:y|ies)|buletten?|frikadellen?|laibchen|küchle|tätschli|bällchen|puffer|taler|nuggets|falafel|riegel|cracker|chips|waffeln?|cr[eê]pes?|galettes?|fladen)
            (?:\s*\(\s*(?:(?:mit|aus)\s+)?|\s+(?:mit|aus|von|auf\s+basis\s+von)\s+)
          | (?:schnitzel|medaillons|drinks?|getränke?|milch|sahne|joghurt|cuisine|crunch|pudding|dessert|teig|boden|böden)
            (?:\s*\(\s*(?:aus\s+)?|\s+(?:aus|von|auf\s+basis\s+von)\s+)
        )[^\d;,)]*?hafer
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex MadeWithOats();
}
