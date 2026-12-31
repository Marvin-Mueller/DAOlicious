using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Tells a note about a food ("Hackfleisch (100 % Rindfleisch)") from a second food of the line.</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>The food a note is about.</summary>
    private sealed record NoteHost(TraitMatch Match, string Name);

    /// <param name="Before">What stands between the food in front and this part.</param>
    /// <param name="Behind">The words behind the part that name no food.</param>
    /// <param name="InBracket">The part stands in a bracket that opened right behind the food.</param>
    /// <param name="BehindNote">The part in front is a note, or ends with the animal of the food.</param>
    private sealed record NotePlace(string Before, string Behind, bool InBracket, bool BehindNote)
    {
        /// <summary>The note in front goes on ("aus Kuhmilch und Rahm").</summary>
        public bool GoesOn => BehindNote && !Before.Contains(')', StringComparison.Ordinal);

        /// <summary>The words right in front of the part: "in" belongs to the pieces of "(in Stücken, Filet)".</summary>
        public string Joiner => BehindLastMark(Before);

        /// <summary>What the food is made of can stand here.</summary>
        public bool IsMade => GoesOn || InBracket || MadeOfInFront().IsMatch(Before);
    }

    /// <param name="NoteOf">The food in front that the part only says more about, null for a food of its own.</param>
    /// <param name="IsFirst">No food stands in front of the part.</param>
    private sealed record WrittenPart(string Name, TraitMatch Match, NoteHost? NoteOf, bool IsFirst);

    /// <summary>The foods of the line as it is written, each a food of its own or a note about the one in front.</summary>
    private List<WrittenPart> PartsAsWritten(string line)
    {
        var parts = new List<WrittenPart>();
        var (host, owner) = (default(NoteHost), default(NoteHost));
        var (behindNote, inBracket) = (false, false);
        foreach (var (name, before, behind) in WrittenParts(OnlyFoodsInTheDish(line)))
        {
            var match = traits.Match(name);
            inBracket = StaysInBracket(before, inBracket);
            owner = inBracket ? owner ?? host : null;
            var place = new NotePlace(before, behind, inBracket, behindNote || EndsWithAnimal(host?.Name ?? string.Empty));
            var noteOf = new[] { owner, host }.FirstOrDefault(h => h is not null && SaysMoreAbout(h, name, match, place));
            parts.Add(new WrittenPart(name, match, noteOf, host is null));
            behindNote = noteOf is not null;
            host = noteOf is null ? new NoteHost(match, name) : host;
        }

        return parts;
    }

    /// <summary>
    /// "Feta (aus Schafmilch)": the milk a milk product is made of lies in no other bowl. Each note stands for one mention, so
    /// the milk of "Feta (aus Schafmilch) und 100 ml Schafmilch" stays a food.
    /// </summary>
    private List<HashSet<string>> MilkItIsMadeOf(string line) =>
        [.. PartsAsWritten(line)
            .Where(p => p.NoteOf is { } host && host.Match.Contains.HasFlag(FoodTraits.Milk) && MilkOrCream().IsMatch(p.Name))
            .Select(p => KeysOf(p.Match))];

    private static HashSet<string> KeysOf(TraitMatch match) => [.. match.Entries.Select(e => e.Key)];

    /// <summary>A joining word in the bracket adds a food ("Schinken (mit Leber gefüllt)"), "aus" and "vom" do not.</summary>
    private static bool StaysInBracket(string before, bool inBracket)
    {
        var closed = before.LastIndexOf(')', StringComparison.Ordinal);
        var opened = before.LastIndexOf('(', StringComparison.Ordinal);
        return (opened > closed || (inBracket && closed < 0)) && !AddsInBracket().IsMatch(BehindLastMark(before));
    }

    private static string BehindLastMark(string text) => text[(text.LastIndexOfAny([',', ';', '(', ')']) + 1)..];

    /// <summary>
    /// Behind a food a part without an amount of its own is a note as long as it brings nothing the food is not already: its plain
    /// meat, cut or bones, the milk of a dairy food, the soy of the soy sauce. What a swap for the food would leave in the dish is
    /// a second food: offal, sausage, ham, bacon and lard.
    /// </summary>
    private bool SaysMoreAbout(NoteHost host, string part, TraitMatch match, NotePlace place)
    {
        if (place.Joiner.Any(char.IsDigit))
        {
            return false;
        }

        var isMeat = host.Match.Contains.HasFlag(FoodTraits.Meat);
        return part switch
        {
            _ when host.Match.Contains.HasFlag(FoodTraits.Milk) && MilkOrCream().IsMatch(part) => place.IsMade,
            _ when host.Match.Contains.HasFlag(FoodTraits.Soy) && SoyBean().IsMatch(part) => place.IsMade,
            // "4 Pouletbrüstchen, das Fleisch in Streifen geschnitten".
            _ when part.Equals("fleisch", StringComparison.OrdinalIgnoreCase) && IsPlainMeat(host.Match) && isMeat && string.IsNullOrWhiteSpace(place.Joiner) => true,
            _ when isMeat && place.IsMade && part.EndsWith("knochen", StringComparison.OrdinalIgnoreCase) => true,
            _ when isMeat && BoneWord().IsMatch(part) => WithInFront().IsMatch(place.Joiner) || Word().IsMatch(place.Behind),
            _ when match.Contains.HasFlag(FoodTraits.Meat) || IsBareCut(part, match) => (isMeat || host.Match.Contains.HasFlag(FoodTraits.Fish)) && NamesItsMeat(host, part, match, place),
            _ => place.IsMade && (TraitsOf(match) & ~SettledElsewhere & ~FlavourTraits & ~TraitsOf(host.Match)) == FoodTraits.None,
        };
    }

    private bool NamesItsMeat(NoteHost host, string part, TraitMatch match, NotePlace place)
    {
        var isList = PutsFoodsTogether().IsMatch(place.Joiner);
        return (place.IsMade && IsPlainMeat(match) && (OnlyNamesAnimal(part, ofMeat: true) || IsOfItsAnimal(part, host.Name)) && !KeptOrOffal().IsMatch(part) && !MadeOfMeat().IsMatch(part))
            || (!isList && OnlyNamesAnimal(part, ofMeat: false))
            // "Speck, durchwachsen, Schweinebauch": bacon is the belly.
            || (!isList && PorkBelly().IsMatch(part) && host.Match.HeadEntries.Any(e => e.Key is "speck" or "bacon" or "pancetta"))
            || (!isList && IsBareCut(part, match)
                && !host.Match.HeadEntries.Any(e => e.Sausage || Sausages.Contains(e.Key) || KeptOrOffal().IsMatch(e.Key)));
    }

    /// <summary>"Speck (Schweinebauch)" and "Rindfleisch (Rinderhüfte)", but no "Lammgigot (Rehrücken)".</summary>
    private static bool IsOfItsAnimal(string part, string food) =>
        AnimalInWord().Match(food) is not { Success: true } animal
        || (KindsOfAnimal(animal.Groups["animal"].Value) is var allowed && AnimalInWord().Matches(part).All(m => allowed.Contains(StemOf(m.Value))));

    /// <summary>Meat as it comes from the animal, minced or cut; not what is made of it and not the parts nobody calls meat.</summary>
    private static bool IsPlainMeat(TraitMatch match) =>
        match.Entries.All(e => !e.Contains.HasFlag(FoodTraits.Meat)
            || ((e.Cut || e.Species || e.ByTitle || PlainMeatWord().IsMatch(e.Key))
                && !e.Sausage && !Sausages.Contains(e.Key) && !MadeOfMeat().IsMatch(e.Key) && !KeptOrOffal().IsMatch(e.Key)));

    private static FoodTraits TraitsOf(TraitMatch match) => match.Contains | match.MayContain;

    /// <summary>"Filet" or "Keule" without the animal.</summary>
    private static bool IsBareCut(string part, TraitMatch match) =>
        !part.Contains(' ', StringComparison.Ordinal)
        && !AnimalInWord().IsMatch(part)
        && match.Entries.All(e => e.Cut || e.Key is "filet" or "filets");

    /// <summary>"Hackfleisch Rind und Schwein" goes on with the second animal.</summary>
    private static bool EndsWithAnimal(string part) => part.Split(' ') is { Length: > 1 } words && AnimalWord().IsMatch(words[^1]);

    [GeneratedRegex(@"(?<!\p{L})(?!(?:aus|vom|von|und)(?!\p{L}))\p{L}{2,}|\+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AddsInBracket();

    [GeneratedRegex("hack(?:fleisch)?$|^(?:schwein|wild)", RegexOptions.CultureInvariant)]
    private static partial Regex PlainMeatWord();

    [GeneratedRegex(@"(?<!\p{L})(?:schweine?s?)?bauch$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PorkBelly();

    [GeneratedRegex(@"(?<!\p{L})(?:aus|vom|von)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MadeOfInFront();

    [GeneratedRegex(@"(?<!\p{L})(?:mit|samt|inkl|inklusive|am|vom)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WithInFront();

    [GeneratedRegex(@"\p{L}{2,}|[&+]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PutsFoodsTogether();

    [GeneratedRegex(@"^(?:\p{Ll}+\s+)*[\p{L}-]*(?:milch|rahm|sahne|obers)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MilkOrCream();

    /// <summary>The bean is a legume, which the soy sauce made of it is not.</summary>
    [GeneratedRegex(@"(?<!\p{L})soja(?:bohnen?)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SoyBean();

    /// <summary>Marrow bones are bought on their own.</summary>
    [GeneratedRegex("^knochen$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BoneWord();
}
