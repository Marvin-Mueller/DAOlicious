namespace DAOlicious.Web.Import;

/// <summary>
/// Progress of a running import, as reported by the Python pipeline through
/// <c>Progress: &lt;current&gt;/&lt;total&gt; &lt;url&gt;</c> lines on stdout.
/// </summary>
/// <param name="Current">1-based index of the recipe that is being processed.</param>
/// <param name="Total">Number of recipes the run will process.</param>
/// <param name="Url">The recipe URL that is being processed, if known.</param>
/// <param name="Sketch">The recipe as far as it was read (<see cref="ImportSketch.ParseLine"/>).</param>
public sealed record ImportProgress(int Current, int Total, string? Url, ImportSketch? Sketch = null);
