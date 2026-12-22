#if MACCATALYST
using DAOlicious.App.Core;

namespace DAOlicious.App.Scanner;

/// <summary>Nobody carries a Mac to the shelf: there the number is typed in.</summary>
internal sealed class ProductCamera : IProductCamera
{
    /// <inheritdoc/>
    public bool IsAvailable => false;

    /// <inheritdoc/>
    public Task<CameraScan> ReadAsync() => Task.FromResult(new CameraScan(null, Refused: true));
}
#endif
