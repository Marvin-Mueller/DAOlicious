namespace DAOlicious.Web.Tests;

/// <summary>
/// A data folder of its own for one test, deleted with everything in it afterwards. It is not
/// created up front: several stores have to cope with a folder that is not there yet.
/// Usable wherever a path is expected.
/// </summary>
internal sealed class TestDataDir(string prefix) : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), prefix + Guid.NewGuid().ToString("N"));

    /// <summary>The folder's path.</summary>
    public static implicit operator string(TestDataDir dir)
    {
        return dir._path;
    }

    /// <inheritdoc/>
    public override string ToString() => _path;

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_path))
        {
            Directory.Delete(_path, recursive: true);
        }
    }
}
