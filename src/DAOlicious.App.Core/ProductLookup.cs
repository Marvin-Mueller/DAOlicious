using DAOlicious.Web.Api;

namespace DAOlicious.App.Core;

/// <summary>
/// Gets the product of a scanned barcode. The server looks an unknown one up in the background, so
/// this asks again until it is there. Rating it needs no server: the answer carries the flags.
/// </summary>
/// <param name="api">The server.</param>
/// <param name="time">The clock for the pauses.</param>
public sealed class ProductLookup(AppApiClient api, TimeProvider time)
{
    /// <summary>Pause between two questions, as in the web's scan sheet.</summary>
    public static readonly TimeSpan Pause = TimeSpan.FromSeconds(1.5);

    /// <summary>After this long the lookup counts as failed: nobody stands at the shelf longer.</summary>
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(45);

    /// <summary>The answer once the lookup has ended; never <see cref="AppProductState.Looking"/>.</summary>
    /// <param name="barcode">Normalised barcode.</param>
    /// <param name="cancel">Ends the waiting, e.g. when the sheet closes.</param>
    /// <exception cref="AppApiException">The server could not be asked.</exception>
    public async Task<AppProductResponse> FindAsync(string barcode, CancellationToken cancel = default)
    {
        var started = time.GetTimestamp();
        var answer = await api.CheckProductAsync(barcode, cancel).ConfigureAwait(false);
        while (answer is { State: AppProductState.Looking, Job: { } job })
        {
            if (time.GetElapsedTime(started) >= Limit)
            {
                return new AppProductResponse(AppProductState.Failed);
            }

            await Task.Delay(Pause, time, cancel).ConfigureAwait(false);
            answer = await api.ProductAsync(barcode, job, cancel).ConfigureAwait(false);
        }

        return answer;
    }
}
