using DAOlicious.Web.Import;

namespace DAOlicious.Web.EatingOut;

/// <summary>
/// Applies the household's corrections from the menu review form to a menu draft. Per dish
/// <c>name-{i}</c>, <c>lines-{i}</c> (German food names, one per line) and <c>remove-{i}</c>;
/// for the menu <c>language</c>. Pure: no I/O.
/// </summary>
public static class MenuReview
{
    /// <summary>Longest dish name and line kept.</summary>
    public const int MaxText = 120;

    /// <summary>The draft as corrected: removed dishes dropped, names and lines as typed.</summary>
    /// <remarks>
    /// A typed line that matches a read one (same German name, case ignored) keeps the menu's
    /// wording and the "main" mark. A changed line is the typed name itself; it keeps the "main"
    /// mark of the read line at the same position when that one was not kept, so correcting a
    /// misread main ingredient ("Peperoni" → "Tomate") does not lose what the dish is built on.
    /// A renamed dish loses the read dish type, so its likely ingredients follow the new name.
    /// </remarks>
    public static MenuDraft Apply(MenuDraft menu, IFormCollection form)
    {
        ArgumentNullException.ThrowIfNull(menu);
        ArgumentNullException.ThrowIfNull(form);
        var dishes = new List<MenuDraftDish>();
        for (var i = 0; i < menu.Dishes.Count; i++)
        {
            var dish = menu.Dishes[i];
            if (form.ContainsKey($"remove-{i}"))
            {
                continue;
            }

            var name = Clean(form[$"name-{i}"].ToString());
            if (name.Length == 0)
            {
                continue;
            }

            var lines = form.ContainsKey($"lines-{i}")
                ? Lines(dish, form[$"lines-{i}"].ToString())
                : dish.Lines;
            // A renamed dish was misread: its read type no longer holds, the name's keywords decide.
            var type = string.Equals(name, dish.Name, StringComparison.OrdinalIgnoreCase) ? dish.Type : null;
            dishes.Add(dish with { Name = name, Type = type, Lines = lines });
        }

        var language = form["language"].ToString();
        return menu with
        {
            Language = AllergyCardTemplates.Shared.Languages.Any(l => l.Code == language) ? language : menu.Language,
            Dishes = dishes,
        };
    }

    /// <summary>The German names of a dish's lines, one per line, for the review textarea.</summary>
    public static string LinesText(MenuDraftDish dish)
    {
        ArgumentNullException.ThrowIfNull(dish);
        return string.Join('\n', dish.Lines.Select(l => l.German));
    }

    private static List<MenuDraftLine> Lines(MenuDraftDish dish, string typed)
    {
        List<string> names = [.. typed.Split('\n')
            .Select(Clean)
            .Where(l => l.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
        return [.. names.Select((german, index) => Read(dish, german) is { } read
            ? read with { German = german }
            : new MenuDraftLine(german, german, Main: index < dish.Lines.Count && dish.Lines[index].Main && !Kept(names, dish.Lines[index])))];
    }

    private static MenuDraftLine? Read(MenuDraftDish dish, string german) =>
        dish.Lines.FirstOrDefault(l => string.Equals(l.German, german, StringComparison.OrdinalIgnoreCase));

    private static bool Kept(List<string> names, MenuDraftLine read) =>
        names.Exists(n => string.Equals(n, read.German, StringComparison.OrdinalIgnoreCase));

    private static string Clean(string text)
    {
        var clean = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return clean.Length > MaxText ? clean[..MaxText] : clean;
    }
}
