using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FluentFlyoutWPF.Classes.Utils;
using FluentFlyoutWPF.Services;

namespace FluentFlyoutWPF.Classes.Behaviors;

public static class MediaBackdropBehavior
{
    private const double SizeRefreshThreshold = 8.0;

    public static readonly DependencyProperty SourceProperty =
        DependencyProperty.RegisterAttached(
            "Source",
            typeof(ImageSource),
            typeof(MediaBackdropBehavior),
            new PropertyMetadata(null, OnBackdropPropertyChanged));

    public static readonly DependencyProperty PresetProperty =
        DependencyProperty.RegisterAttached(
            "Preset",
            typeof(int),
            typeof(MediaBackdropBehavior),
            new PropertyMetadata(0, OnBackdropPropertyChanged));

    public static readonly DependencyProperty SurfaceProperty =
        DependencyProperty.RegisterAttached(
            "Surface",
            typeof(MediaBackdropSurface),
            typeof(MediaBackdropBehavior),
            new PropertyMetadata(MediaBackdropSurface.Flyout, OnBackdropPropertyChanged));

    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(MediaBackdropBehavior),
            new PropertyMetadata(true, OnBackdropPropertyChanged));

    public static readonly DependencyProperty AdditionalBlurEnabledProperty =
        DependencyProperty.RegisterAttached(
            "AdditionalBlurEnabled",
            typeof(bool),
            typeof(MediaBackdropBehavior),
            new PropertyMetadata(false, OnBackdropPropertyChanged));

    public static readonly DependencyProperty AdditionalBlurRadiusProperty =
        DependencyProperty.RegisterAttached(
            "AdditionalBlurRadius",
            typeof(double),
            typeof(MediaBackdropBehavior),
            new PropertyMetadata(12.0, OnBackdropPropertyChanged));

    private static readonly DependencyProperty LastRenderWidthProperty =
        DependencyProperty.RegisterAttached(
            "LastRenderWidth",
            typeof(double),
            typeof(MediaBackdropBehavior),
            new PropertyMetadata(0.0));

    private static readonly DependencyProperty LastRenderHeightProperty =
        DependencyProperty.RegisterAttached(
            "LastRenderHeight",
            typeof(double),
            typeof(MediaBackdropBehavior),
            new PropertyMetadata(0.0));

    private static readonly DependencyProperty AlchemySpectrumLeaseProperty =
        DependencyProperty.RegisterAttached(
            "AlchemySpectrumLease",
            typeof(IDisposable),
            typeof(MediaBackdropBehavior),
            new PropertyMetadata(null));

    private static readonly DependencyProperty AlchemyRenderingHandlerProperty =
        DependencyProperty.RegisterAttached(
            "AlchemyRenderingHandler",
            typeof(EventHandler),
            typeof(MediaBackdropBehavior),
            new PropertyMetadata(null));

    private static readonly DependencyProperty AlchemyMotionStateProperty =
        DependencyProperty.RegisterAttached(
            "AlchemyMotionState",
            typeof(AlchemyAudioMotionState),
            typeof(MediaBackdropBehavior),
            new PropertyMetadata(null));

    public static ImageSource? GetSource(DependencyObject obj) =>
        (ImageSource?)obj.GetValue(SourceProperty);

    public static void SetSource(DependencyObject obj, ImageSource? value) =>
        obj.SetValue(SourceProperty, value);

    public static int GetPreset(DependencyObject obj) =>
        (int)obj.GetValue(PresetProperty);

    public static void SetPreset(DependencyObject obj, int value) =>
        obj.SetValue(PresetProperty, value);

    public static MediaBackdropSurface GetSurface(DependencyObject obj) =>
        (MediaBackdropSurface)obj.GetValue(SurfaceProperty);

    public static void SetSurface(DependencyObject obj, MediaBackdropSurface value) =>
        obj.SetValue(SurfaceProperty, value);

    public static bool GetIsEnabled(DependencyObject obj) =>
        (bool)obj.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject obj, bool value) =>
        obj.SetValue(IsEnabledProperty, value);

    public static bool GetAdditionalBlurEnabled(DependencyObject obj) =>
        (bool)obj.GetValue(AdditionalBlurEnabledProperty);

    public static void SetAdditionalBlurEnabled(DependencyObject obj, bool value) =>
        obj.SetValue(AdditionalBlurEnabledProperty, value);

    public static double GetAdditionalBlurRadius(DependencyObject obj) =>
        (double)obj.GetValue(AdditionalBlurRadiusProperty);

    public static void SetAdditionalBlurRadius(DependencyObject obj, double value) =>
        obj.SetValue(AdditionalBlurRadiusProperty, value);

    public static void Refresh(Image image)
    {
        Apply(image, force: true);
        UpdateAlchemySubscription(image);
    }

    private static readonly DependencyProperty ActiveDownloadingImageProperty =
        DependencyProperty.RegisterAttached(
            "ActiveDownloadingImage",
            typeof(BitmapImage),
            typeof(MediaBackdropBehavior),
            new PropertyMetadata(null));

    private static readonly DependencyProperty DownloadCompletedHandlerProperty =
        DependencyProperty.RegisterAttached(
            "DownloadCompletedHandler",
            typeof(EventHandler),
            typeof(MediaBackdropBehavior),
            new PropertyMetadata(null));

    private static readonly DependencyProperty DownloadFailedHandlerProperty =
        DependencyProperty.RegisterAttached(
            "DownloadFailedHandler",
            typeof(EventHandler<ExceptionEventArgs>),
            typeof(MediaBackdropBehavior),
            new PropertyMetadata(null));

    private static void OnBackdropPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is Image image)
        {
            EnsureLayoutSubscriptions(image);
            DetachDownloadHandlers(image);

            // Set up new subscription if the new source is downloading
            var newSource = GetSource(image) as BitmapImage;
            if (newSource != null && newSource.IsDownloading)
            {
                // Create handlers capturing the 'image' element
                EventHandler? completedHandler = null;
                EventHandler<ExceptionEventArgs>? failedHandler = null;

                completedHandler = (sender, args) =>
                {
                    var bi = (BitmapImage)sender!;
                    var activeCompleted = (EventHandler?)image.GetValue(DownloadCompletedHandlerProperty);
                    var activeFailed = (EventHandler<ExceptionEventArgs>?)image.GetValue(DownloadFailedHandlerProperty);
                    if (activeCompleted != null) bi.DownloadCompleted -= activeCompleted;
                    if (activeFailed != null) bi.DownloadFailed -= activeFailed;
                    image.ClearValue(ActiveDownloadingImageProperty);
                    image.ClearValue(DownloadCompletedHandlerProperty);
                    image.ClearValue(DownloadFailedHandlerProperty);

                    image.Dispatcher.Invoke(() => Apply(image, force: true));
                };

                failedHandler = (sender, args) =>
                {
                    var bi = (BitmapImage)sender!;
                    var activeCompleted = (EventHandler?)image.GetValue(DownloadCompletedHandlerProperty);
                    var activeFailed = (EventHandler<ExceptionEventArgs>?)image.GetValue(DownloadFailedHandlerProperty);
                    if (activeCompleted != null) bi.DownloadCompleted -= activeCompleted;
                    if (activeFailed != null) bi.DownloadFailed -= activeFailed;
                    image.ClearValue(ActiveDownloadingImageProperty);
                    image.ClearValue(DownloadCompletedHandlerProperty);
                    image.ClearValue(DownloadFailedHandlerProperty);

                    image.Dispatcher.Invoke(() => Apply(image, force: true));
                };

                image.SetValue(ActiveDownloadingImageProperty, newSource);
                image.SetValue(DownloadCompletedHandlerProperty, completedHandler);
                image.SetValue(DownloadFailedHandlerProperty, failedHandler);

                newSource.DownloadCompleted += completedHandler;
                newSource.DownloadFailed += failedHandler;
            }

            Apply(image, force: true);
            UpdateAlchemySubscription(image);
        }
    }

    private static void EnsureLayoutSubscriptions(Image image)
    {
        image.Loaded -= ImageOnLoaded;
        image.Loaded += ImageOnLoaded;
        image.SizeChanged -= ImageOnSizeChanged;
        image.SizeChanged += ImageOnSizeChanged;
        image.Unloaded -= ImageOnUnloaded;
        image.Unloaded += ImageOnUnloaded;
    }

    private static void ImageOnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is Image image)
        {
            Apply(image, force: true);
            UpdateAlchemySubscription(image);
        }
    }

    private static void ImageOnUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is Image image)
        {
            DetachDownloadHandlers(image);
            StopAlchemySubscription(image);
            MediaBackdropStyleService.ReleaseBackdropImageSource(GetSource(image));
            image.Source = null;
        }
    }

    private static void DetachDownloadHandlers(Image image)
    {
        var activeImage =
            (BitmapImage?)image.GetValue(ActiveDownloadingImageProperty);
        if (activeImage != null)
        {
            var completed =
                (EventHandler?)image.GetValue(DownloadCompletedHandlerProperty);
            var failed =
                (EventHandler<ExceptionEventArgs>?)image.GetValue(DownloadFailedHandlerProperty);
            if (completed != null)
            {
                activeImage.DownloadCompleted -= completed;
            }
            if (failed != null)
            {
                activeImage.DownloadFailed -= failed;
            }
        }

        image.ClearValue(ActiveDownloadingImageProperty);
        image.ClearValue(DownloadCompletedHandlerProperty);
        image.ClearValue(DownloadFailedHandlerProperty);
    }

    private static void ImageOnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is Image image)
        {
            Apply(image, force: false);
        }
    }

    private static void Apply(Image image, bool force)
    {
        if (!GetIsEnabled(image))
        {
            MediaBackdropStyleService.ReleaseBackdropImageSource(GetSource(image));
            image.Source = null;
            MediaBackdropStyleService.ApplyPresetToImageStyle(image, 0, GetSurface(image));
            return;
        }

        var preset = GetPreset(image);
        bool isAcrylicEnabled = ResolveIsAcrylicEnabled(image);

        if (preset == 0)
        {
            image.Source = null;
            MediaBackdropStyleService.ApplyPresetToImageStyle(image, preset, GetSurface(image), 0, isAcrylicEnabled);
            return;
        }

        var (targetWidth, targetHeight) = ResolveTargetSize(image);
        if (!force && !HasSignificantSizeChange(image, targetWidth, targetHeight))
        {
            return;
        }

        SetLastRenderSize(image, targetWidth, targetHeight);

        image.Source = MediaBackdropStyleService.CreateBackdropImageSource(
            preset,
            GetSurface(image),
            GetSource(image),
            targetWidth,
            targetHeight);
        MediaBackdropStyleService.ApplyPresetToImageStyle(
            image,
            preset,
            GetSurface(image),
            GetAdditionalBlurEnabled(image)
                ? GetAdditionalBlurRadius(image)
                : 0,
            isAcrylicEnabled);
    }

    private static (double Width, double Height) ResolveTargetSize(Image image)
    {
        double width = image.ActualWidth;
        double height = image.ActualHeight;

        if (width <= 0 || double.IsNaN(width))
        {
            width = image.RenderSize.Width;
        }

        if (height <= 0 || double.IsNaN(height))
        {
            height = image.RenderSize.Height;
        }

        if ((width <= 0 || double.IsNaN(width)) && image.Width > 0 && !double.IsNaN(image.Width))
        {
            width = image.Width;
        }

        if ((height <= 0 || double.IsNaN(height)) && image.Height > 0 && !double.IsNaN(image.Height))
        {
            height = image.Height;
        }

        return (width, height);
    }

    private static bool HasSignificantSizeChange(Image image, double width, double height)
    {
        double previousWidth = (double)image.GetValue(LastRenderWidthProperty);
        double previousHeight = (double)image.GetValue(LastRenderHeightProperty);

        return Math.Abs(previousWidth - width) >= SizeRefreshThreshold ||
               Math.Abs(previousHeight - height) >= SizeRefreshThreshold;
    }

    private static bool ResolveIsAcrylicEnabled(Image image)
    {
        if (GetSurface(image) != MediaBackdropSurface.Flyout)
        {
            return false;
        }

        if (!FluentFlyout.Classes.WindowBlurHelper.IsAcrylicSupported)
        {
            return false;
        }

        if (image.Tag is bool cachedAcrylic)
        {
            return cachedAcrylic;
        }

        var window = Window.GetWindow(image);
        if (window != null && window.DataContext is FluentFlyoutWPF.ViewModels.MainWindowViewModel mainVm)
        {
            bool enabled = mainVm.Settings.MediaFlyoutAcrylicWindowEnabled;
            image.Tag = enabled;
            return enabled;
        }

        return false;
    }

    private static void SetLastRenderSize(Image image, double width, double height)
    {
        image.SetValue(LastRenderWidthProperty, width);
        image.SetValue(LastRenderHeightProperty, height);
    }

    private static void UpdateAlchemySubscription(Image image)
    {
        bool shouldRun =
            image.IsLoaded &&
            GetIsEnabled(image) &&
            GetPreset(image) == 4;
        var currentState =
            (AlchemyAudioMotionState?)image.GetValue(AlchemyMotionStateProperty);

        if (!shouldRun)
        {
            StopAlchemySubscription(image);
            return;
        }

        if (currentState != null)
        {
            return;
        }

        var state = new AlchemyAudioMotionState();
        AudioSpectrumService.Shared.SpectrumUpdated += state.UpdateSpectrum;
        state.UpdateSpectrum(AudioSpectrumService.Shared.Current);
        IDisposable lease = AudioSpectrumService.Shared.AcquireClient();
        EventHandler handler = (_, args) => RenderAudioReactiveAlchemy(image, state, args);

        image.SetValue(AlchemyMotionStateProperty, state);
        image.SetValue(AlchemySpectrumLeaseProperty, lease);
        image.SetValue(AlchemyRenderingHandlerProperty, handler);
        CompositionTarget.Rendering += handler;
    }

    private static void StopAlchemySubscription(Image image)
    {
        var state =
            (AlchemyAudioMotionState?)image.GetValue(AlchemyMotionStateProperty);
        var handler =
            (EventHandler?)image.GetValue(AlchemyRenderingHandlerProperty);
        if (handler != null)
        {
            CompositionTarget.Rendering -= handler;
        }

        if (state != null)
        {
            AudioSpectrumService.Shared.SpectrumUpdated -= state.UpdateSpectrum;
        }

        var lease =
            (IDisposable?)image.GetValue(AlchemySpectrumLeaseProperty);
        lease?.Dispose();

        image.ClearValue(AlchemyRenderingHandlerProperty);
        image.ClearValue(AlchemySpectrumLeaseProperty);
        image.ClearValue(AlchemyMotionStateProperty);
    }

    private static void RenderAudioReactiveAlchemy(
        Image image,
        AlchemyAudioMotionState state,
        EventArgs args)
    {
        if (!image.IsLoaded ||
            !GetIsEnabled(image) ||
            GetPreset(image) != 4)
        {
            StopAlchemySubscription(image);
            return;
        }

        var frame = state.CurrentSpectrum;
        long spectrumAgeTicks = DateTime.UtcNow.Ticks - frame.TimestampUtcTicks;
        bool isFresh =
            frame.TimestampUtcTicks > 0 &&
            spectrumAgeTicks >= 0 &&
            spectrumAgeTicks <=
                TimeSpan.FromMilliseconds(350).Ticks;
        float bass = isFresh ? frame.Bass : 0f;
        float mid = isFresh ? frame.Mid : 0f;
        float treble = isFresh ? frame.Treble : 0f;

        TimeSpan renderingTime = args is RenderingEventArgs renderingArgs
            ? renderingArgs.RenderingTime
            : TimeSpan.Zero;
        var surface = GetSurface(image);
        if (!state.ShouldAnimateFrame(renderingTime))
        {
            return;
        }

        bool renderPixels = state.ShouldRenderFrame(renderingTime, surface);

        bool isAcrylicEnabled = ResolveIsAcrylicEnabled(image);
        var preset = MediaBackdropStyleService.ResolveSurfacePreset(4, surface, 0, 0, isAcrylicEnabled);
        double opacity = state.Advance(
            bass,
            mid,
            treble,
            renderingTime,
            surface == MediaBackdropSurface.Taskbar,
            preset.Scale,
            preset.Opacity,
            image.Source,
            GetSource(image),
            renderPixels);

        if (!ReferenceEquals(image.RenderTransform, state.Transform))
        {
            image.RenderTransformOrigin = new Point(0.5, 0.5);
            image.RenderTransform = state.Transform;
        }

        image.Opacity = opacity;
    }
}

internal sealed class AlchemyAudioMotionState
{
    private const int NodeCount = 16;
    private const int TrailDepth = 5;
    internal static readonly TimeSpan HomeFrameInterval =
        TimeSpan.FromSeconds(1.0 / 30.0);
    internal static readonly TimeSpan TaskbarFrameInterval =
        TimeSpan.FromSeconds(1.0 / 24.0);
    private static readonly TimeSpan AnimationFrameInterval =
        TimeSpan.FromSeconds(1.0 / 60.0);

    private TimeSpan _lastRenderingTime;
    private TimeSpan _lastAnimatedFrameTime;
    private TimeSpan _lastProcessedFrameTime;
    private bool _hasAnimatedFrame;
    private bool _hasProcessedFrame;
    private float _bass;
    private float _mid;
    private float _treble;
    private double _rotationAngle;
    private double _time;
    private readonly Point[][] _nodeTrails;
    private readonly ScaleTransform _scaleTransform = new();
    private readonly StreamGeometry _ribbonPath = new();
    private readonly SolidColorBrush _shockBrush = new();
    private readonly SolidColorBrush _ribbonBrush = new();
    private readonly SolidColorBrush[] _particleBrushes =
        new SolidColorBrush[TrailDepth];
    private readonly Pen _shockPen;
    private readonly Pen _ribbonPen;
    private int _targetBassBits;
    private int _targetMidBits;
    private int _targetTrebleBits;
    private long _targetSequence;
    private long _targetTimestampUtcTicks;

    internal AlchemyAudioMotionState()
    {
        Transform = new TransformGroup();
        Transform.Children.Add(_scaleTransform);
        _shockPen = new Pen(_shockBrush, 1.0);
        _ribbonPen = new Pen(_ribbonBrush, 1.2);

        for (int trailIndex = 0; trailIndex < TrailDepth; trailIndex++)
        {
            _particleBrushes[trailIndex] = new SolidColorBrush();
        }

        _nodeTrails = new Point[NodeCount][];
        for (int i = 0; i < NodeCount; i++)
        {
            _nodeTrails[i] = new Point[TrailDepth];
        }
    }

    internal TransformGroup Transform { get; }

    internal float Bass => _bass;

    internal float Mid => _mid;

    internal float Treble => _treble;

    internal double RotationAngle => _rotationAngle;

    internal double Time => _time;

    internal AudioSpectrumFrame CurrentSpectrum => new(
        BitConverter.Int32BitsToSingle(Volatile.Read(ref _targetBassBits)),
        BitConverter.Int32BitsToSingle(Volatile.Read(ref _targetMidBits)),
        BitConverter.Int32BitsToSingle(Volatile.Read(ref _targetTrebleBits)),
        Volatile.Read(ref _targetSequence),
        Volatile.Read(ref _targetTimestampUtcTicks));

    internal void UpdateSpectrum(AudioSpectrumFrame frame)
    {
        Volatile.Write(
            ref _targetBassBits,
            BitConverter.SingleToInt32Bits(frame.Bass));
        Volatile.Write(
            ref _targetMidBits,
            BitConverter.SingleToInt32Bits(frame.Mid));
        Volatile.Write(
            ref _targetTrebleBits,
            BitConverter.SingleToInt32Bits(frame.Treble));
        Volatile.Write(ref _targetSequence, frame.Sequence);
        Volatile.Write(ref _targetTimestampUtcTicks, frame.TimestampUtcTicks);
    }

    internal bool ShouldRenderFrame(
        TimeSpan renderingTime,
        MediaBackdropSurface surface)
    {
        TimeSpan interval = surface == MediaBackdropSurface.Taskbar
            ? TaskbarFrameInterval
            : HomeFrameInterval;

        if (!_hasProcessedFrame || renderingTime < _lastProcessedFrameTime)
        {
            _hasProcessedFrame = true;
            _lastProcessedFrameTime = renderingTime;
            return true;
        }

        if (renderingTime - _lastProcessedFrameTime < interval)
        {
            return false;
        }

        _lastProcessedFrameTime = renderingTime;
        return true;
    }

    internal bool ShouldAnimateFrame(TimeSpan renderingTime)
    {
        if (!_hasAnimatedFrame || renderingTime < _lastAnimatedFrameTime)
        {
            _hasAnimatedFrame = true;
            _lastAnimatedFrameTime = renderingTime;
            return true;
        }

        if (renderingTime - _lastAnimatedFrameTime < AnimationFrameInterval)
        {
            return false;
        }

        _lastAnimatedFrameTime = renderingTime;
        return true;
    }

    private uint[]? _fractalPixelBuffer;
    private uint[]? _coverJuliaPixelBuffer;
    private ImageSource? _cachedAlbumArtSource;
    private MediaBackdropStyleService.BackdropColors _cachedColors;
    private uint[]? _cachedCoverPixels;
    private int _cachedArtW;
    private int _cachedArtH;

    internal uint[] GetFractalBuffer(int requiredLength)
    {
        if (_fractalPixelBuffer == null || _fractalPixelBuffer.Length < requiredLength)
        {
            _fractalPixelBuffer = new uint[requiredLength];
        }
        return _fractalPixelBuffer;
    }

    internal uint[] GetCoverJuliaBuffer(int requiredLength)
    {
        if (_coverJuliaPixelBuffer == null || _coverJuliaPixelBuffer.Length < requiredLength)
        {
            _coverJuliaPixelBuffer = new uint[requiredLength];
        }
        return _coverJuliaPixelBuffer;
    }

    internal double Advance(
        float bass,
        float mid,
        float treble,
        TimeSpan renderingTime,
        bool isTaskbar,
        double baseScale,
        double baseOpacity,
        ImageSource? backdropSource = null,
        ImageSource? albumArtSource = null,
        bool renderPixels = true)
    {
        double elapsedSeconds = _lastRenderingTime == TimeSpan.Zero
            ? 1.0 / 60.0
            : (renderingTime - _lastRenderingTime).TotalSeconds;
        _lastRenderingTime = renderingTime;
        elapsedSeconds = Math.Clamp(elapsedSeconds, 1.0 / 240.0, 0.1);

        _bass = Smooth(_bass, Math.Clamp(bass, 0f, 1f), elapsedSeconds);
        _mid = Smooth(_mid, Math.Clamp(mid, 0f, 1f), elapsedSeconds);
        _treble = Smooth(_treble, Math.Clamp(treble, 0f, 1f), elapsedSeconds);

        bool isAudioActive = _bass > 0.005f || _mid > 0.005f || _treble > 0.005f;
        double timeStep = isAudioActive
            ? (0.6 + (_bass * 1.8) + (_treble * 1.2))
            : 0.15;
        _time += elapsedSeconds * timeStep;

        if (albumArtSource != _cachedAlbumArtSource || _cachedCoverPixels == null)
        {
            _cachedAlbumArtSource = albumArtSource;
            _cachedColors = MediaBackdropStyleService.ExtractBackdropColors(albumArtSource);
            _cachedCoverPixels = MediaBackdropStyleService.ExtractBitmapPixels(albumArtSource, out _cachedArtW, out _cachedArtH);
        }

        if (backdropSource is DrawingImage drawingImage &&
            drawingImage.Drawing is DrawingGroup root)
        {
            // Layer 0: Update Real-time Julia Set Fractal Bitmap
            if (renderPixels &&
                root.Children.Count >= 1 &&
                root.Children[0] is DrawingGroup fractalLayer &&
                fractalLayer.Children.Count >= 1 &&
                fractalLayer.Children[0] is ImageDrawing imageDrawing &&
                imageDrawing.ImageSource is WriteableBitmap fractalBitmap)
            {
                var colors = _cachedColors;
                var buffer = GetFractalBuffer(fractalBitmap.PixelWidth * fractalBitmap.PixelHeight);
                MediaBackdropStyleService.RenderJuliaFractalFrame(
                    fractalBitmap,
                    colors,
                    _time,
                    _bass,
                    _mid,
                    _treble,
                    buffer);
            }

            // Layer 2: Update Album Cover Art Real-time Julia Set Fractal Star & Mandala Geometry
            if (root.Children.Count >= 3 &&
                root.Children[2] is DrawingGroup animatedPattern)
            {
                if (renderPixels &&
                    animatedPattern.Children.Count >= 1 &&
                    animatedPattern.Children[0] is DrawingGroup coverJuliaLayer &&
                    coverJuliaLayer.Children.Count >= 1 &&
                    coverJuliaLayer.Children[0] is ImageDrawing coverImageDrawing &&
                    coverImageDrawing.ImageSource is WriteableBitmap coverJuliaBitmap)
                {
                    var coverPixels = _cachedCoverPixels;
                    int artW = _cachedArtW;
                    int artH = _cachedArtH;
                    int segmentCount = isTaskbar ? 8 : 12;
                    var coverBuffer = GetCoverJuliaBuffer(coverJuliaBitmap.PixelWidth * coverJuliaBitmap.PixelHeight);
                    MediaBackdropStyleService.RenderCoverArtJuliaFractalFrame(
                        coverJuliaBitmap,
                        coverPixels,
                        artW,
                        artH,
                        _time,
                        _rotationAngle,
                        _bass,
                        _mid,
                        _treble,
                        segmentCount,
                        coverBuffer);

                    if (coverJuliaLayer.Transform is RotateTransform coverJuliaRotate)
                    {
                        coverJuliaRotate.Angle = -_rotationAngle; // Counter-rotate container to keep WriteableBitmap stationary full-bleed
                    }
                }

                if (animatedPattern.Transform is TransformGroup transformGroup &&
                    transformGroup.Children.Count >= 2 &&
                    transformGroup.Children[0] is ScaleTransform patternScale &&
                    transformGroup.Children[1] is RotateTransform patternRotate)
                {
                    if (isAudioActive)
                    {
                        double rotationSpeed = (isTaskbar ? 4.0 : 8.0) +
                                               (_treble * (isTaskbar ? 18.0 : 36.0)) +
                                               (_bass * (isTaskbar ? 10.0 : 22.0));
                        _rotationAngle = (_rotationAngle + (elapsedSeconds * rotationSpeed)) % 360.0;
                        patternRotate.Angle = _rotationAngle;
                    }

                    double bassScaleRange = isTaskbar ? 0.03 : 0.8;
                    double trebleScaleRange = isTaskbar ? 0.01 : 0.02;
                    double innerScale = 1.0 + (_bass * bassScaleRange) + (_treble * trebleScaleRange);
                    patternScale.ScaleX = innerScale;
                    patternScale.ScaleY = innerScale;
                }
            }

            // Layer 3: Render Dynamic Direct3D Attractor Ribbons & Particle System
            if (renderPixels &&
                root.Children.Count >= 4 &&
                root.Children[3] is DrawingGroup ribbonParticleLayer)
            {
                RenderAttractorRibbonLayer(ribbonParticleLayer, root.ClipGeometry?.Bounds ?? Rect.Empty, isTaskbar, isAudioActive);
            }
        }

        double containerScaleRange = isTaskbar ? 0.012 : 0.025;
        double scale = baseScale * (1.0 + (_bass * containerScaleRange));
        _scaleTransform.ScaleX = scale;
        _scaleTransform.ScaleY = scale;

        return Math.Clamp(
            baseOpacity * (0.92 + (_mid * 0.08)),
            0.0,
            1.0);
    }

    private void RenderAttractorRibbonLayer(
        DrawingGroup layer,
        Rect bounds,
        bool isTaskbar,
        bool isAudioActive)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        double width = bounds.Width;
        double height = bounds.Height;
        Point center = new Point(width * 0.5, height * 0.5);
        double minDim = Math.Min(width, height);

        // 1. Calculate 16 Attractor Node positions (Lorenz/Lissajous chaotic orbits)
        double baseRadius = (minDim * (isTaskbar ? 0.16 : 0.24)) + (_bass * minDim * (isTaskbar ? 0.15 : 0.28));
        double twist = 2.0 + (_mid * 3.5);

        for (int i = 0; i < NodeCount; i++)
        {
            double phi = (i * 2.0 * Math.PI) / NodeCount;
            double x = center.X + (baseRadius * Math.Cos(_time * 0.6 + phi)) +
                       (baseRadius * 0.32 * Math.Cos(twist * _time + (2.0 * phi)));
            double y = center.Y + (baseRadius * Math.Sin(_time * 0.6 + phi)) +
                       (baseRadius * 0.32 * Math.Sin((twist + 1.0) * _time + (3.0 * phi)));

            // Shift trail positions
            for (int t = TrailDepth - 1; t > 0; t--)
            {
                _nodeTrails[i][t] = _nodeTrails[i][t - 1];
            }
            _nodeTrails[i][0] = new Point(x, y);
        }

        using (DrawingContext dc = layer.Open())
        {
            // Pillar 1: Bass Shockwave Ring
            if (_bass > 0.04f && isAudioActive)
            {
                double shockRadius = (minDim * 0.12) + (_bass * minDim * 0.38);
                byte shockAlpha = (byte)(180 * _bass);
                _shockBrush.Color = Color.FromArgb(shockAlpha, 120, 210, 255);
                _shockPen.Thickness = Math.Max(1.0, _bass * 3.5);
                dc.DrawEllipse(null, _shockPen, center, shockRadius, shockRadius);
            }

            // Pillar 2 & 3: Torsion Ribbons with Treble Spectrum Color Shift
            using (StreamGeometryContext context = _ribbonPath.Open())
            {
                for (int i = 0; i < NodeCount; i++)
                {
                    Point head = _nodeTrails[i][0];
                    if (i == 0)
                    {
                        context.BeginFigure(head, isFilled: false, isClosed: true);
                    }
                    else
                    {
                        context.LineTo(head, isStroked: true, isSmoothJoin: true);
                    }
                }
            }

            byte ribbonAlpha = isAudioActive ? (byte)210 : (byte)110;
            // Shift color based on treble energy: Blue/Teal -> Magenta/Gold
            byte r = (byte)(60 + (_treble * 185));
            byte g = (byte)(160 - (_treble * 80));
            byte b = (byte)(245 - (_treble * 120));
            double ribbonThickness = Math.Max(1.2, 1.2 + (_mid * 3.5));
            _ribbonBrush.Color = Color.FromArgb(ribbonAlpha, r, g, b);
            _ribbonPen.Thickness = ribbonThickness;
            dc.DrawGeometry(null, _ribbonPen, _ribbonPath);

            // Pillar 4 & 5: Particles and Motion-Blur Trail Estelas
            for (int trailIndex = 0; trailIndex < TrailDepth; trailIndex++)
            {
                double fade = 1.0 - ((double)trailIndex / TrailDepth);
                SolidColorBrush particleBrush = _particleBrushes[trailIndex];
                particleBrush.Color = Color.FromRgb(r, g, b);
                particleBrush.Opacity = (160.0 / 255.0) * fade *
                    (isAudioActive ? 1.0 : 0.5);
            }

            for (int i = 0; i < NodeCount; i++)
            {
                for (int t = 0; t < TrailDepth; t++)
                {
                    Point pt = _nodeTrails[i][t];
                    if (pt.X <= 0 || pt.Y <= 0) continue;

                    double fade = 1.0 - ((double)t / TrailDepth);
                    double dotRadius = Math.Max(1.2, 3.2 * fade * (1.0 + (_treble * 0.8)));
                    dc.DrawEllipse(_particleBrushes[t], null, pt, dotRadius, dotRadius);
                }
            }
        }
    }

    private static float Smooth(float current, float target, double elapsedSeconds)
    {
        double response = target > current ? 14.0 : 5.0;
        float amount = (float)(1.0 - Math.Exp(-response * elapsedSeconds));
        return current + ((target - current) * amount);
    }
}
