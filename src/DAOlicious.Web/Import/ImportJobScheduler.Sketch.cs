namespace DAOlicious.Web.Import;

/// <summary>What is known of a recipe while it is being added.</summary>
public sealed partial class ImportJobScheduler
{
    private const int MaxForeseen = 10;

    /// <summary>What looks at links showed lately, oldest first; each holds a small picture.</summary>
    private readonly List<(string Url, ImportSketch Sketch)> _foreseen = [];

    /// <inheritdoc />
    public void Foresee(string url, ImportSketch sketch)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        ArgumentNullException.ThrowIfNull(sketch);
        lock (_gate)
        {
            _ = _foreseen.RemoveAll(f => f.Url == url.Trim());
            _foreseen.Add((url.Trim(), sketch));
            if (_foreseen.Count > MaxForeseen)
            {
                _foreseen.RemoveAt(0);
            }
        }
    }

    /// <inheritdoc />
    public void Sketch(Guid id, ImportSketch sketch) => _ = Update(id, j => j with { Sketch = j.Sketch?.With(sketch) ?? sketch });
}
