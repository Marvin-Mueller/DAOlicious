using System.Text;
using Microsoft.Extensions.FileProviders;

namespace DAOlicious.Web.Appearance;

/// <summary>
/// All scripts of <see cref="PageAssets.Scripts"/> as one file, in load order. Scripts only
/// one page needs live in <c>js/pages/</c> and load on demand (<c>js/page-scripts.js</c>).
/// </summary>
/// <param name="webRoot">wwwroot.</param>
/// <param name="scripts">Scripts in load order, relative to wwwroot.</param>
public sealed class ScriptBundle(IFileProvider webRoot, IReadOnlyList<string> scripts)
    : AssetBundle(Join(Read(webRoot, scripts)), "js", "text/javascript")
{
    /// <summary>
    /// Joins named scripts (pure, for tests). Each runs in its own <c>try</c>: as separate files
    /// one failing script never stopped the others, and the error still reaches the console.
    /// </summary>
    public static string Join(IEnumerable<(string Path, string Js)> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var text = new StringBuilder();
        foreach (var (path, js) in files)
        {
            _ = text.Append("/* ").Append(path).Append(" */\ntry {\n");
            AppendFile(text, js);
            _ = text.Append("} catch (e) { setTimeout(() => { throw e; }); }\n");
        }

        return text.ToString();
    }
}
