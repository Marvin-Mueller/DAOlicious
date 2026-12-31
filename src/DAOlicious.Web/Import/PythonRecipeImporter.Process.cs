using System.Diagnostics;

namespace DAOlicious.Web.Import;

public sealed partial class PythonRecipeImporter
{
    /// <summary>
    /// The ingest process of a job. Without the Claude key the ingest falls back to its rules, or says
    /// that reading is not available, so a job under <see cref="ModelAccess.IsOff"/> never makes a paid call.
    /// </summary>
    /// <param name="pythonPath">The Python to start.</param>
    /// <param name="workingDir">Folder the ingest runs in.</param>
    /// <param name="argList">Its arguments.</param>
    /// <param name="extra">Variables on top of the app's own environment (tests).</param>
    internal static ProcessStartInfo StartInfoFor(
        string pythonPath, string workingDir, IReadOnlyList<string> argList, IReadOnlyDictionary<string, string>? extra = null)
    {
        var psi = new ProcessStartInfo(pythonPath)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = workingDir,
        };

        foreach (var arg in argList)
        {
            psi.ArgumentList.Add(arg);
        }

        foreach (var (name, value) in extra ?? new Dictionary<string, string>())
        {
            psi.Environment[name] = value;
        }

        if (ModelAccess.IsOff)
        {
            _ = psi.Environment.Remove(ModelAccess.KeyName);
        }

        return psi;
    }
}
