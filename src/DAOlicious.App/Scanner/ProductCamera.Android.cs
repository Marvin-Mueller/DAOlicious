#if ANDROID
using Android.Gms.Tasks;
using DAOlicious.App.Core;
using DAOlicious.Domain;
using Xamarin.Google.MLKit.Vision.Barcode.Common;
using Xamarin.Google.MLKit.Vision.CodeScanner;

namespace DAOlicious.App.Scanner;

/// <summary>Google's scan screen (Play services). It asks for no camera permission: only the number reaches the app.</summary>
internal sealed class ProductCamera : IProductCamera
{
    /// <inheritdoc/>
    public bool IsAvailable => true;

    /// <inheritdoc/>
    public Task<CameraScan> ReadAsync() => MainThread.InvokeOnMainThreadAsync(async () =>
    {
        if (Platform.CurrentActivity is not { } activity)
        {
            return new CameraScan(null, Failed: true);
        }

        using var options = new GmsBarcodeScannerOptions.Builder()
            .SetBarcodeFormats(Barcode.FormatEan13, Barcode.FormatEan8, Barcode.FormatUpcA, Barcode.FormatUpcE)
            .EnableAutoZoom()
            .Build();
        using var scanner = GmsBarcodeScanning.GetClient(activity, options);
        using var answer = new Answer();
        _ = scanner.StartScan().AddOnCompleteListener(answer);
        return await answer.Scan;
    });

    /// <summary>Hands over what the screen read; closing it cancels the task, Play services that are missing or still load the screen fail it.</summary>
    private sealed class Answer : Java.Lang.Object, IOnCompleteListener
    {
        private readonly TaskCompletionSource<CameraScan> _scan = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<CameraScan> Scan => _scan.Task;

        public void OnComplete(Android.Gms.Tasks.Task task)
        {
            var read = task.IsSuccessful ? task.Result as Barcode : null;
            var code = read?.RawValue is { } raw && read.Format == Barcode.FormatUpcE ? Gtin.ExpandUpcE(raw) : read?.RawValue;
            _ = _scan.TrySetResult(new CameraScan(code, Failed: !task.IsSuccessful && !task.IsCanceled));
        }
    }
}
#endif
