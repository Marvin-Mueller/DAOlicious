using System.Text;
using Microsoft.Extensions.FileProviders;

namespace DAOlicious.Web.Appearance;

/// <summary>
/// All stylesheets of <see cref="PageAssets.Styles"/> as one file. They are joined in load
/// order without wrapping, so the cascade stays exactly as with separate links. Served from
/// css/, so the relative <c>url('../fonts/…')</c> in tokens.css still resolves.
/// </summary>
/// <param name="webRoot">wwwroot.</param>
/// <param name="styles">Stylesheets in load order, relative to wwwroot.</param>
public sealed class StyleBundle(IFileProvider webRoot, IReadOnlyList<string> styles)
    : AssetBundle(Join(Read(webRoot, styles)), "css", "text/css")
{
    /// <summary>Joins named stylesheets with a marker line each, so devtools still show where a rule comes from (pure, for tests).</summary>
    public static string Join(IEnumerable<(string Path, string Css)> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var text = new StringBuilder();
        foreach (var (path, css) in files)
        {
            _ = text.Append("/* ").Append(path).Append(" */\n");
            AppendFile(text, css);
        }

        return text.ToString();
    }
}
