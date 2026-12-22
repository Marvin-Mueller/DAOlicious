#if IOS
using AVFoundation;
using CoreFoundation;
using CoreGraphics;
using DAOlicious.App.Core;
using DAOlicious.Domain;
using DAOlicious.Web.Localization;
using UIKit;

namespace DAOlicious.App.Scanner;

/// <summary>The iPhone's camera with the system's own barcode reader (AVFoundation) and its light.</summary>
/// <param name="texts">Hint and button names in the device's language.</param>
internal sealed class ProductCamera(Texts texts) : IProductCamera
{
    /// <summary>Longer than a sheet takes to slide in.</summary>
    private const int PresentingChecks = 40;

    /// <inheritdoc/>
    public bool IsAvailable => AVCaptureDevice.GetDefaultDevice(AVMediaTypes.Video) is not null;

    /// <inheritdoc/>
    public Task<CameraScan> ReadAsync() => MainThread.InvokeOnMainThreadAsync(async () =>
    {
        if (!await AVCaptureDevice.RequestAccessForMediaTypeAsync(AVAuthorizationMediaType.Video))
        {
            return new CameraScan(null, Refused: true);
        }

        if (CameraView.Open(texts) is not { } camera)
        {
            return new CameraScan(null, Failed: true);
        }

        // The sheet that asks may still be sliding in, and the system presents nothing over it until then.
        var top = Platform.GetCurrentUIViewController();
        for (var i = 0; i < PresentingChecks && top is { IsBeingPresented: true }; i++)
        {
            await Task.Delay(50);
            top = Platform.GetCurrentUIViewController();
        }

        if (top is null or { IsBeingDismissed: true })
        {
            camera.Dispose();
            return new CameraScan(null);
        }

        var screen = new UINavigationController(camera) { ModalPresentationStyle = UIModalPresentationStyle.FullScreen };
        await top.PresentViewControllerAsync(screen, animated: true);
        var code = await camera.Code;
        await top.DismissViewControllerAsync(animated: true);
        return new CameraScan(code);
    });

    /// <summary>The picture edge to edge, with the system's close button and the light on the bar.</summary>
    private sealed class CameraView : UIViewController, IAVCaptureMetadataOutputObjectsDelegate
    {
        private const float HintInset = 24;
        private const float FrameWidth = 320;
        private const string PreviewAngle = "videoRotationAngleForHorizonLevelPreview";

        private static readonly DispatchQueue Queue = new("dev.daolicious.app.scanner");

        private readonly TaskCompletionSource<string?> _code = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly AVCaptureSession _session = new();
        private readonly AVCaptureDevice _device;
        private readonly AVCaptureVideoPreviewLayer _picture;
        private readonly AVCaptureDeviceRotationCoordinator _rotation;
        private readonly Texts _texts;
        private IDisposable? _turning;

        private CameraView(AVCaptureDevice device, Texts texts)
        {
            (_device, _texts) = (device, texts);
            _picture = new AVCaptureVideoPreviewLayer(_session) { VideoGravity = AVLayerVideoGravity.ResizeAspectFill };
            _rotation = new AVCaptureDeviceRotationCoordinator(device, _picture);
        }

        /// <summary>The number that was read, or null once the person closed the camera.</summary>
        public Task<string?> Code => _code.Task;

        /// <summary>Prepares the back camera; null when another app holds it or it reads no barcodes.</summary>
        /// <param name="texts">Hint and button names.</param>
        public static CameraView? Open(Texts texts)
        {
            if (AVCaptureDevice.GetDefaultDevice(AVMediaTypes.Video) is not { } device
                || AVCaptureDeviceInput.FromDevice(device, out _) is not { } input)
            {
                return null;
            }

            var view = new CameraView(device, texts);
            if (view.Connect(input))
            {
                return view;
            }

            view.Dispose();
            return null;
        }

        /// <inheritdoc />
        public override void ViewDidLoad()
        {
            base.ViewDidLoad();
            View!.BackgroundColor = UIColor.Black;
            View.Layer.AddSublayer(_picture);

            // The system's label style, so the hint grows with the phone's text size.
            var hint = new UILabel
            {
                Text = _texts["Scan.Hint"],
                TextColor = UIColor.White,
                TextAlignment = UITextAlignment.Center,
                Font = UIFont.PreferredBody!,
                AdjustsFontForContentSizeCategory = true,
                Lines = 0,
                TranslatesAutoresizingMaskIntoConstraints = false,
            };
            hint.Layer.ShadowOpacity = 1;
            hint.Layer.ShadowOffset = CGSize.Empty;
            View.AddSubview(hint);

            // Wide and low like a barcode itself. The camera reads the whole picture, the frame only shows where to aim.
            var frame = new UIView { TranslatesAutoresizingMaskIntoConstraints = false };
            frame.Layer.BorderColor = UIColor.White.CGColor;
            frame.Layer.BorderWidth = 2;
            frame.Layer.CornerRadius = 12;
            View.AddSubview(frame);
            var wide = frame.WidthAnchor.ConstraintEqualTo(FrameWidth);
            wide.Priority = (float)UILayoutPriority.DefaultHigh;
            NSLayoutConstraint.ActivateConstraints(
            [
                hint.LeadingAnchor.ConstraintEqualTo(View.LayoutMarginsGuide.LeadingAnchor),
                hint.TrailingAnchor.ConstraintEqualTo(View.LayoutMarginsGuide.TrailingAnchor),
                hint.BottomAnchor.ConstraintEqualTo(View.SafeAreaLayoutGuide.BottomAnchor, -HintInset),
                wide,
                frame.WidthAnchor.ConstraintLessThanOrEqualTo(View.LayoutMarginsGuide.WidthAnchor),
                frame.HeightAnchor.ConstraintEqualTo(frame.WidthAnchor, 0.5f),
                frame.CenterXAnchor.ConstraintEqualTo(View.CenterXAnchor),
                frame.CenterYAnchor.ConstraintEqualTo(View.CenterYAnchor),
            ]);

            NavigationItem.LeftBarButtonItem = new UIBarButtonItem(UIBarButtonSystemItem.Close, (_, _) => _code.TrySetResult(null));
            if (_device.HasTorch)
            {
                NavigationItem.RightBarButtonItem = new UIBarButtonItem(LightImage(on: false), UIBarButtonItemStyle.Plain, (_, _) => SwitchLight())
                {
                    AccessibilityLabel = _texts["Scan.Torch"],
                };
            }
        }

        /// <inheritdoc />
        public override void ViewDidLayoutSubviews()
        {
            base.ViewDidLayoutSubviews();
            _picture.Frame = View!.Bounds;
        }

        /// <inheritdoc />
        public override void ViewWillAppear(bool animated)
        {
            base.ViewWillAppear(animated);

            _turning = _rotation.AddObserver(PreviewAngle, Foundation.NSKeyValueObservingOptions.Initial, _ => Turn());

            // Starting blocks until the camera runs, so never on the main thread.
            Queue.DispatchAsync(_session.StartRunning);
        }

        /// <inheritdoc />
        public override void ViewDidDisappear(bool animated)
        {
            base.ViewDidDisappear(animated);
            _turning?.Dispose();

            // Also turns the light off.
            Queue.DispatchAsync(_session.StopRunning);
            _ = _code.TrySetResult(null);

            // The buttons hold this controller; without them both can be collected.
            (NavigationItem.LeftBarButtonItem, NavigationItem.RightBarButtonItem) = (null, null);
        }

        /// <summary>Called by the system for every picture with a barcode in it.</summary>
        /// <param name="captureOutput">The reader.</param>
        /// <param name="metadataObjects">What it read.</param>
        /// <param name="connection">Where the picture came from.</param>
        [Foundation.Export("captureOutput:didOutputMetadataObjects:fromConnection:")]
        public void DidOutputMetadataObjects(AVCaptureMetadataOutput captureOutput, AVMetadataObject[] metadataObjects, AVCaptureConnection connection)
        {
            var code = metadataObjects.OfType<AVMetadataMachineReadableCodeObject>()
                .Select(found => found.Type == AVMetadataObjectType.UPCECode ? Gtin.ExpandUpcE(found.StringValue ?? "") : found.StringValue)
                .FirstOrDefault(value => Gtin.Normalise(value) is not null);
            if (code is not null)
            {
                _ = _code.TrySetResult(code);
            }
        }

        private static UIImage LightImage(bool on) =>
            UIImage.GetSystemImage(on ? "flashlight.on.fill" : "flashlight.off.fill") ?? new UIImage();

        private bool Connect(AVCaptureDeviceInput input)
        {
            var output = new AVCaptureMetadataOutput();
            if (!_session.CanAddInput(input) || !_session.CanAddOutput(output))
            {
                return false;
            }

            _session.AddInput(input);
            _session.AddOutput(output);
            output.SetDelegate(this, DispatchQueue.MainQueue);

            // The system reports a UPC-A as the EAN-13 it is. Asking for a type it cannot read throws.
            output.MetadataObjectTypes = output.AvailableMetadataObjectTypes
                & (AVMetadataObjectType.EAN13Code | AVMetadataObjectType.EAN8Code | AVMetadataObjectType.UPCECode);
            return output.MetadataObjectTypes != AVMetadataObjectType.None;
        }

        /// <summary>Keeps the picture upright when the phone or iPad is turned.</summary>
        private void Turn()
        {
            var angle = _rotation.VideoRotationAngleForHorizonLevelPreview;
            if (_picture.Connection is { } connection && connection.IsVideoRotationAngleSupported(angle))
            {
                connection.VideoRotationAngle = angle;
            }
        }

        private void SwitchLight()
        {
            if (!_device.LockForConfiguration(out _))
            {
                return;
            }

            var on = _device.TorchMode != AVCaptureTorchMode.On;
            _device.TorchMode = on ? AVCaptureTorchMode.On : AVCaptureTorchMode.Off;
            _device.UnlockForConfiguration();
            if (NavigationItem.RightBarButtonItem is { } light)
            {
                light.Image = LightImage(on);
                light.AccessibilityTraits = on ? UIAccessibilityTrait.Button | UIAccessibilityTrait.Selected : UIAccessibilityTrait.Button;
            }
        }
    }
}
#endif
