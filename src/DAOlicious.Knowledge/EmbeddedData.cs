using System.Reflection;

namespace DAOlicious.Knowledge;

/// <summary>Reads a knowledge file of the <c>data</c> folder that is embedded in this assembly.</summary>
internal static class EmbeddedData
{
    /// <summary>The text of <c>data/{fileName}</c>; throws when it is not registered as EmbeddedResource.</summary>
    public static string Read(string fileName)
    {
        var resourceName = $"DAOlicious.Knowledge.data.{fileName}";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
