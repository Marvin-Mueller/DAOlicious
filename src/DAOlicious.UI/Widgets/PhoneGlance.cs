using System.Text.Json;
using System.Text.Json.Serialization;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Widgets;

/// <summary>The words around the content of the iPhone's widgets.</summary>
/// <param name="Today">The title of the dishes.</param>
/// <param name="Shopping">The title of the shopping lines.</param>
/// <param name="Nothing">No dish is planned today.</param>
/// <param name="NoLines">Why no line is open: all bought, or an empty list.</param>
/// <param name="Open">How many lines are open; empty without any.</param>
/// <param name="OpenApp">Nothing is known until the app was open.</param>
/// <param name="SignIn">Nobody is signed in.</param>
public sealed record GlanceWords(
    string Today, string Shopping, string Nothing, string NoLines, string Open, string OpenApp, string SignIn);

/// <summary>
/// A <see cref="HomeGlance"/> on its way to the iPhone's widget extension. That is Swift and runs without
/// the app, so the words travel along: the extension could not choose the app's language or a plural.
/// </summary>
/// <param name="Home">What the widgets show; null when nothing is known.</param>
/// <param name="Words">The words around it.</param>
public sealed partial record PhoneGlance(HomeGlance? Home, GlanceWords Words)
{
    /// <summary>Adds the words.</summary>
    /// <param name="home">What the widgets show; null when nothing is known.</param>
    /// <param name="texts">The words in the device's language.</param>
    public static PhoneGlance Of(HomeGlance? home, Texts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return new(home, new(
            texts["Today.Title"],
            texts["Nav.Shopping"],
            texts["Today.Nothing"],
            texts[home?.Bought == true ? "Shopping.AllDone" : "Shopping.Empty"],
            home is { Open: > 0 } ? texts.Plural("Shopping.Open", home.Open) : "",
            texts["Widget.OpenApp"],
            texts["SignIn.Title"]));
    }

    /// <summary>Writes it for <c>PhoneGlance.swift</c>.</summary>
    public string Write() => JsonSerializer.Serialize(this, PhoneGlanceJson.Default.PhoneGlance);

    /// <summary>Source generated: the app is trimmed, reflection would find nothing.</summary>
    [JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
    [JsonSerializable(typeof(PhoneGlance))]
    private sealed partial class PhoneGlanceJson : JsonSerializerContext;
}
