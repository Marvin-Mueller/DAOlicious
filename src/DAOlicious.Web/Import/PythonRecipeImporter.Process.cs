using System.Diagnostics;

namespace DAOlicious.Web.Import;

public sealed partial class PythonRecipeImporter
{
    /// <summary>
    /// The ingest process of a job. Without the Claude key the ingest falls back to its rules, or says
    /// that reading is not available, so a job under <see cref="ModelAccess.IsOff"/> never makes a paid call.
    /// </summary>
    internal static ProcessStartInfo StartInfoFor(string pythonPath, string workingDir, IReadOnlyList<string> argList)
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

        if (ModelAccess.IsOff)
        {
            _ = psi.Environment.Remove(ModelAccess.KeyName);
        }

        return psi;
    }
}
