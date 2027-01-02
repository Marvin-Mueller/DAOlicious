namespace DAOlicious.Data;

/// <summary>What a part of a wish asks for.</summary>
public enum WishKind
{
    /// <summary>A wish the stored recipes have no answer to; it narrows nothing and is shown as not understood.</summary>
    Unread = 0,

    /// <summary>Ready within <see cref="WishPart.Minutes"/>.</summary>
    Time = 1,

    /// <summary>Without the oven.</summary>
    NoOven = 2,

    /// <summary>From the oven.</summary>
    Oven = 3,

    /// <summary>A diet; <see cref="WishPart.Word"/> is its value in the list's address.</summary>
    Diet = 4,

    /// <summary>Without the food or substance <see cref="WishPart.Word"/>.</summary>
    Without = 5,

    /// <summary>In season.</summary>
    Season = 6,

    /// <summary>A favourite.</summary>
    Favorite = 7,

    /// <summary>With what is at home.</summary>
    Pantry = 8,

    /// <summary>A category; <see cref="WishPart.Word"/> is its key.</summary>
    Category = 9,
}

/// <summary>One understood part of a typed wish.</summary>
/// <param name="Kind">What it asks for.</param>
/// <param name="Start">Where it starts in the text, so it can be taken out again.</param>
/// <param name="End">Where it ends.</param>
/// <param name="Word">The food, diet, category or the words nobody understood.</param>
/// <param name="Minutes">The time limit.</param>
/// <param name="Lead">What the words behind this part need in front of them once it is gone ("ohne", for the foods that hang on it).</param>
/// <param name="Next">Where those words start; 0 when they go on right behind the part.</param>
/// <param name="Or">Whether it is an alternative to the part before ("vegetarisch oder vegan").</param>
public sealed record WishPart(WishKind Kind, int Start, int End, string Word = "", int Minutes = 0, string Lead = "", int Next = 0, bool Or = false);

/// <summary>
/// Understands what somebody types into the recipe search ("schnell, ohne Ofen, mit Zucchini") by fixed
/// words (<see cref="RecipeWords"/>, docs/features/one-field.md). Pure and the same every time: no model,
/// no network. It only sorts the words; whether a recipe is free of something is decided from its stored rating.
/// </summary>
/// <param name="Parts">What was understood, in the order it was typed.</param>
/// <param name="Words">What is left to search for: every group must be found, one of its words is enough ("Zucchini oder Aubergine").</param>
/// <param name="IsPlain">Nothing but words to search for: the text is an ordinary search.</param>
public sealed record RecipeSentence(IReadOnlyList<WishPart> Parts, IReadOnlyList<IReadOnlyList<string>> Words, bool IsPlain)
{
    /// <summary>What "schnell" means: the first step of the time filter.</summary>
    public const int QuickMinutes = 30;

    /// <summary>Signs that only join two parts.</summary>
    private static readonly char[] Joins = [' ', ',', ';', '&', '/'];

    /// <summary>Reads a text.</summary>
    /// <param name="text">What was typed.</param>
    /// <param name="words">The words of the person's language.</param>
    /// <param name="isFood">Whether the app knows a food or substance by this name, so "ohne" can keep its promise.</param>
    /// <param name="freeOf">What a word like "glutenfrei" is free of; null for any other word.</param>
    public static RecipeSentence Read(string? text, RecipeWords words, Func<string, bool> isFood, Func<string, string?> freeOf)
    {
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(isFood);
        ArgumentNullException.ThrowIfNull(freeOf);
        return new RecipeSentenceReader(new SentenceTokens(text ?? ""), words, isFood, freeOf).Read();
    }

    /// <summary>The text without one of its parts, tidied up.</summary>
    /// <param name="text">What was typed.</param>
    /// <param name="part">The part to take out.</param>
    public static string Without(string text, WishPart part)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(part);
        var before = text[..part.Start].TrimEnd(Joins);
        var after = part.Next > 0 ? $"{part.Lead} {text[part.Next..]}".Trim() : text[part.End..].TrimStart(Joins);
        return before.Length == 0 || after.Length == 0 ? before + after : $"{before}, {after}";
    }
}
