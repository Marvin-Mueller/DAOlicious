using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>What the line says about how a meat is kept in words <see cref="In"/> does not read.</summary>
internal static partial class MeatStates
{
    /// <summary>What a word of the line names.</summary>
    internal enum Named
    {
        /// <summary>No food: "irisch", "küchenfertig".</summary>
        Nothing = 0,

        /// <summary>The meat the line is about, or a cut of it.</summary>
        ThisMeat = 1,

        /// <summary>Another meat.</summary>
        OtherMeat = 2,

        /// <summary>A food without meat.</summary>
        OtherFood = 3,
    }

    /// <summary>
    /// Whether a word for aging, smoking, marinating or a can is left over that may be said of the meat
    /// ("Rindersteak, irisch, dry aged", "Rinderragout (400-g-Dose)"). There are too many wordings to list, so it
    /// counts unless it is negated or stands with another food ("gereifter Käse", "Lachs, geräuchert", "1 Dose Tomaten").
    /// </summary>
    /// <param name="line">The recipe line.</param>
    /// <param name="meat">The canonical name of the meat.</param>
    /// <param name="read">The ranges of the line that are understood.</param>
    /// <param name="named">Whether a single word is a meat, another food or nothing to eat.</param>
    public static bool LeavesOpen(string line, string meat, IReadOnlyList<Range> read, Func<string, Named> named)
    {
        var name = OrganicWord().Replace(LastWord(meat).TrimStart('-'), string.Empty);
        var parts = PartsOf(line, 0)
            .Select(p => new Part(p.At, p.Text, [.. Word().Matches(p.Text).Select(w => new Token(p.At + w.Index, w.Value, NamedBy(w.Value)))]))
            .ToList();
        return parts.Index().Any(part => part.Item.Words.Index().Any(word =>
            KeptStem().IsMatch(word.Item.Text)
            && !read.Any(r => r.Start.Value <= word.Item.At && word.Item.At < r.End.Value)
            && !Negated().IsMatch(line[part.Item.At..word.Item.At])
            && !(DriedStem().IsMatch(word.Item.Text) && WipedDry().IsMatch(part.Item.Text))
            && !IsSaidOfAnother(line, parts, part.Index, word.Index)));

        // A cut is no second food ("Rindersteak (Entrecôte, dry aged)"), nor is the same animal once more.
        Named NamedBy(string word)
        {
            var one = OrganicWord().Replace(word, string.Empty);
            if (one.Equals(name, StringComparison.OrdinalIgnoreCase) || Cut().IsMatch(one))
            {
                return Named.ThisMeat;
            }

            var food = PackPart().Replace(one, string.Empty);
            var names = food.Length == 0 ? Named.Nothing : named(food);
            return names == Named.OtherMeat && SameAnimal(one, name) ? Named.ThisMeat : names;
        }
    }

    /// <summary>"Rinder-", "Rinds-" and "Rindfleisch" share their first letters, no two animals do.</summary>
    private static bool SameAnimal(string word, string meat) =>
        meat.Length >= AnimalLetters && word.StartsWith(meat[..AnimalLetters], StringComparison.OrdinalIgnoreCase);

    private const int AnimalLetters = 4;

    private static bool IsSaidOfAnother(string line, List<Part> parts, int at, int position)
    {
        var words = parts[at].Words;
        var state = words[position];
        var isPack = PackStem().IsMatch(state.Text);

        // "Dosentomaten"
        if (state.Names == Named.OtherFood)
        {
            return true;
        }

        // "gereifter Käse", "1 Dose Tomaten", but not "mariniert mit Kräutern". An ending waits for its food over a comma
        // ("gereifter, würziger Käse"), a pack over its size ("1 Dose (400 g) Tomaten").
        var behind = words.Skip(position + 1).TakeWhile(w => !Joiner().IsMatch(w.Text)).ToList();
        if (behind.Count == words.Count - position - 1 && !behind.Exists(w => w.Names != Named.Nothing))
        {
            if (Inflected().IsMatch(state.Text))
            {
                behind = [.. parts.Skip(at + 1).SelectMany(p => p.Words)];
            }
            else if (isPack && PackSize().Match(line[(state.At + state.Text.Length)..]) is { Success: true } size)
            {
                var next = state.At + state.Text.Length + size.Length;
                behind = [.. parts.Where(p => p.At == next).SelectMany(p => p.Words)];
            }
        }

        if (behind.Find(w => w.Names != Named.Nothing) is { } food)
        {
            return food.Names != Named.ThisMeat;
        }

        // Else the food in front. What is only added ("mit Kräutern mariniert", "ohne Fett, dry aged") is none, but
        // may be what lies in the can. No vegetable hangs or is dry aged.
        var inFront = words.Take(position).ToList();
        var owner = (isPack || !IsAside(inFront) ? NearestFood(inFront) : null)
            ?? parts.Take(at).Reverse().Where(p => !IsAside(p.Words)).Select(p => NearestFood(p.Words)).FirstOrDefault(w => w is not null);
        return owner is not null && (owner.Names == Named.OtherMeat || (owner.Names == Named.OtherFood && !OnlyMeatStem().IsMatch(state.Text)));
    }

    private static Token? NearestFood(IReadOnlyList<Token> words) => words.LastOrDefault(w => w.Names != Named.Nothing);

    /// <summary>"mit Kräutern", "ohne Fett", "gewürzt mit Pfeffer", but not "Ragout mit Tomaten".</summary>
    private static bool IsAside(IReadOnlyList<Token> words) =>
        words.FirstOrDefault(w => w.Names != Named.Nothing || Preposition().IsMatch(w.Text)) is { } first && Preposition().IsMatch(first.Text);

    private sealed record Token(int At, string Text, Named Names);

    private sealed record Part(int At, string Text, IReadOnlyList<Token> Words);

    [GeneratedRegex(@"[\p{L}\d]+(?:-[\p{L}\d]+)*|[+/&]", RegexOptions.CultureInvariant)]
    private static partial Regex Word();

    [GeneratedRegex("^bio-?(?=.)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OrganicWord();

    /// <summary>"abgetrocknet" and "ungeräuchert" say the opposite.</summary>
    [GeneratedRegex("""
        ^(?!un|abgetrocknet)(?:.*(?:gereift|abgehang|ger(?:ä|ae)uchert|geselcht|gepökelt|mariniert|gebeizt|fermentiert|getrocknet|gedörrt
        |aufgewärmt|eingelegt|vortag|büchse|konserv|(?<!\p{L})(?:dose|aged)|dosen?$).*|reife?[mnrs]?|(?:.*-)?gl(?:as|äsern?))$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex KeptStem();

    [GeneratedRegex("getrocknet", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DriedStem();

    /// <summary>"gewaschen und getrocknet", "mit Küchenpapier getrocknet": dry on the outside only.</summary>
    [GeneratedRegex("gewaschen|gespült|tupf|papier|krepp|tuch", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WipedDry();

    [GeneratedRegex("abgehang|aged", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OnlyMeatStem();

    [GeneratedRegex("dose|büchse|konserv|gl(?:as|äser)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PackStem();

    /// <summary>"Dose", "400-g-Dose", "Dosenware", and the front of "Dosentomaten".</summary>
    [GeneratedRegex(@"^(?:.*-)?(?:dosen?|büchsen?|konserven?|gl(?:as|äsern?))-?(?:ware|$)?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PackPart();

    [GeneratedRegex(@"^\s*\([^()]*\)\s*(?=[\p{L}\d])", RegexOptions.CultureInvariant)]
    private static partial Regex PackSize();

    [GeneratedRegex("(?:t|hangen|reif)e[mnrs]?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Inflected();

    [GeneratedRegex("""
        ^(?:(?:filet|(?:rump|hüft|flank|rib-?eye-?)?steak|medaillon|schnitzel|kotelett|roastbeef|rib-?eye|entrec(?:ô|o)te)[es]?|(?:suppen|sied|schmor|brat|muskel)?fleisch(?:es)?
        |(?:schulter|keule|haxe|lende|hüfte|beinscheibe|hochrippe)n?|huft|brust|rücken|hals|nacken|tafelspitz|ragout|gulasch|geschnetzeltes|braten|stücke?n?)$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Cut();

    [GeneratedRegex("^(?:mit|in|im|aus|vom|von|am|zum|zur|für|nach|auf|beim?|ohne|über|als|wie|statt)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Preposition();

    [GeneratedRegex("^(?:mit|in|im|aus|vom|von|am|zum|zur|für|nach|auf|beim?|ohne|über|als|wie|statt|und|oder|sowie|plus|bzw|[+/&])$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Joiner();
}
