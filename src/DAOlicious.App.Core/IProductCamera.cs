namespace DAOlicious.App.Core;

/// <summary>The phone's camera as a barcode reader. The picture never leaves the phone, only the number does.</summary>
public interface IProductCamera
{
    /// <summary>Whether this device can scan at all; without it only the number field shows.</summary>
    bool IsAvailable { get; }

    /// <summary>Shows the camera over the app until a barcode was read or the person closed it.</summary>
    Task<CameraScan> ReadAsync();
}

/// <summary>What came out of <see cref="IProductCamera.ReadAsync"/>.</summary>
/// <param name="Code">The number as read; null when nothing was.</param>
/// <param name="Refused">The person does not allow the camera.</param>
/// <param name="Failed">The camera did not start this time; another try may work.</param>
public sealed record CameraScan(string? Code, bool Refused = false, bool Failed = false);
