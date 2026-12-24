using DAOlicious.Web.Localization;
using DAOlicious.Web.Recipes;

namespace DAOlicious.Web.Cookbooks;

/// <summary>Texts of the printed cookbook.</summary>
public static class CookbookText
{
    /// <summary>Name of a chapter.</summary>
    public static string Chapter(string? chapter, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return chapter is null ? t["Cookbook.Chapter.Other"] : t.Text(RecipeTags.Label(chapter));
    }

    /// <summary>An address as a reader types it: without scheme, "www." and trailing slash.</summary>
    public static string Typed(string address)
    {
        ArgumentNullException.ThrowIfNull(address);
        var start = address.IndexOf("://", StringComparison.Ordinal);
        var text = start < 0 ? address : address[(start + 3)..];
        return (text.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? text[4..] : text).TrimEnd('/');
    }
}
