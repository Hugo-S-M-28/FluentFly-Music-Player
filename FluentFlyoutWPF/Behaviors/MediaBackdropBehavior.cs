using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Helpers.Native;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Services;

namespace FluentFlyoutWPF.Behaviors;

public static class MediaBackdropBehavior
{
    private const double SizeRefreshThreshold = 8.0;

    #region Attached Dependency Properties & Accessors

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

    // Spectrum source and frame scheduler are injected per-window via these attached properties.
    public static readonly DependencyProperty SpectrumSourceProperty =
        DependencyProperty.RegisterAttached(
            "SpectrumSource",
            typeof(IAudioSpectrumSource),
            typeof(MediaBackdropBehavior),
            new PropertyMetadata(null));

    public static readonly DependencyProperty FrameSchedulerProperty =
        DependencyProperty.RegisterAttached(
            "FrameScheduler",
            typeof(IAlchemyFrameScheduler),
            typeof(MediaBackdropBehavior),
            new PropertyMetadata(null));

    private static readonly DependencyProperty AlchemyMotionStateProperty =
        DependencyProperty.RegisterAttached(
            "AlchemyMotionState",
            typeof(AlchemyAudioMotionState),
            typeof(MediaBackdropBehavior),
            new PropertyMetadata(null));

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

    public static IAudioSpectrumSource? GetSpectrumSource(DependencyObject obj) =>
        (IAudioSpectrumSource?)obj.GetValue(SpectrumSourceProperty);
    public static void SetSpectrumSource(DependencyObject obj, IAudioSpectrumSource? value) =>
        obj.SetValue(SpectrumSourceProperty, value);

    public static IAlchemyFrameScheduler? GetFrameScheduler(DependencyObject obj) =>
        (IAlchemyFrameScheduler?)obj.GetValue(FrameSchedulerProperty);
    public static void SetFrameScheduler(DependencyObject obj, IAlchemyFrameScheduler? value) =>
        obj.SetValue(FrameSchedulerProperty, value);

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

    #endregion

    #region Property Change Callbacks & Download Lifecycle

    private static void OnBackdropPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is Image image)
        {
            EnsureLayoutSubscriptions(image);
            DetachDownloadHandlers(image);

            if (!GetIsEnabled(image))
            {
                StopAlchemySubscription(image);
                MediaBackdropStyleService.ReleaseBackdropImageSource(GetSource(image));
                image.Source = null;
                MediaBackdropStyleService.ApplyPresetToImageStyle(image, 0, GetSurface(image));
                return;
            }

            // Set up new subscription if the new source is downloading
            if (GetSource(image) is BitmapImage newSource && newSource.IsDownloading)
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
                    image.Dispatcher.Invoke(() =>
                    {
                        Apply(image, force: true);
                        UpdateAlchemySubscription(image);
                    });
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
                    image.Dispatcher.Invoke(() =>
                    {
                        Apply(image, force: true);
                        UpdateAlchemySubscription(image);
                    });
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

    private static void DetachDownloadHandlers(Image image)
    {
        var activeImage = (BitmapImage?)image.GetValue(ActiveDownloadingImageProperty);
        if (activeImage != null)
        {
            var completed = (EventHandler?)image.GetValue(DownloadCompletedHandlerProperty);
            var failed = (EventHandler<ExceptionEventArgs>?)image.GetValue(DownloadFailedHandlerProperty);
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

    #endregion

    #region Element Lifecycle & Layout Subscriptions

    private static void EnsureLayoutSubscriptions(Image image)
    {
        image.Loaded -= ImageOnLoaded;
        image.Loaded += ImageOnLoaded;
        image.SizeChanged -= ImageOnSizeChanged;
        image.SizeChanged += ImageOnSizeChanged;
        image.Unloaded -= ImageOnUnloaded;
        image.Unloaded += ImageOnUnloaded;
        image.IsVisibleChanged -= ImageOnIsVisibleChanged;
        image.IsVisibleChanged += ImageOnIsVisibleChanged;
    }

    private static bool IsElementEffectivelyActiveAndVisible(Image image)
    {
        if (!image.IsLoaded || !image.IsVisible || !GetIsEnabled(image))
        {
            return false;
        }

        var window = Window.GetWindow(image);
        if (window != null)
        {
            if (!window.IsVisible || window.WindowState == WindowState.Minimized || window.Visibility != Visibility.Visible)
            {
                return false;
            }
        }

        return true;
    }

    private static void ImageOnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is Image image)
        {
            if (GetIsEnabled(image))
            {
                Apply(image, force: true);
                UpdateAlchemySubscription(image);
            }
            else
            {
                StopAlchemySubscription(image);
                image.Source = null;
            }
        }
    }

    private static void ImageOnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is Image image)
        {
            if (IsElementEffectivelyActiveAndVisible(image))
            {
                Apply(image, force: false);
                UpdateAlchemySubscription(image);
            }
            else
            {
                StopAlchemySubscription(image);
            }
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

    private static void ImageOnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is Image image)
        {
            Apply(image, force: false);
        }
    }

    #endregion

    #region Backdrop Application & Target Size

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
        if (!WindowBlurHelper.IsAcrylicSupported)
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

    #endregion

    #region Alchemy Rendering & Composition Target Dispatcher

    private static void UpdateAlchemySubscription(Image image)
    {
        bool shouldRun =
            IsElementEffectivelyActiveAndVisible(image) &&
            GetPreset(image) == 4;
        var currentState = (AlchemyAudioMotionState?)image.GetValue(AlchemyMotionStateProperty);
        if (!shouldRun)
        {
            StopAlchemySubscription(image);
            return;
        }
        if (currentState != null)
        {
            return;
        }
        var spectrumSource = ResolveSpectrumSource(image);
        if (spectrumSource is null)
        {
            return;
        }
        var state = new AlchemyAudioMotionState();
        spectrumSource.SpectrumUpdated += state.UpdateSpectrum;
        state.UpdateSpectrum(spectrumSource.Current);
        IDisposable lease = spectrumSource.AcquireClient();
        EventHandler handler = (_, args) => RenderAudioReactiveAlchemy(image, state, args);
        image.SetValue(AlchemyMotionStateProperty, state);
        image.SetValue(AlchemySpectrumLeaseProperty, lease);
        image.SetValue(AlchemyRenderingHandlerProperty, handler);
        CompositionTarget.Rendering += handler;
    }

    private static void StopAlchemySubscription(Image image)
    {
        var state = (AlchemyAudioMotionState?)image.GetValue(AlchemyMotionStateProperty);
        var handler = (EventHandler?)image.GetValue(AlchemyRenderingHandlerProperty);
        if (handler != null)
        {
            CompositionTarget.Rendering -= handler;
        }
        if (state != null)
        {
            state.ReleaseBuffers();
            var spectrumSource = ResolveSpectrumSource(image);
            spectrumSource?.SpectrumUpdated -= state.UpdateSpectrum;
        }
        var lease = (IDisposable?)image.GetValue(AlchemySpectrumLeaseProperty);
        lease?.Dispose();
        image.ClearValue(AlchemyRenderingHandlerProperty);
        image.ClearValue(AlchemySpectrumLeaseProperty);
        image.ClearValue(AlchemyMotionStateProperty);
    }

    /// <summary>
    /// Walks the WPF visual/logical tree to find an <see cref="IAudioSpectrumSource"/>
    /// stored via <see cref="SpectrumSourceProperty"/> on the nearest parent window or element.
    /// </summary>
    private static IAudioSpectrumSource? ResolveSpectrumSource(DependencyObject element)
    {
        DependencyObject? current = element;
        while (current is not null)
        {
            if (current.GetValue(SpectrumSourceProperty) is IAudioSpectrumSource source)
            {
                return source;
            }
            current = current is System.Windows.FrameworkElement fe
                ? (fe.Parent ?? System.Windows.Media.VisualTreeHelper.GetParent(fe))
                : System.Windows.Media.VisualTreeHelper.GetParent(current);
        }
        return null;
    }

    private static readonly IAlchemyFrameScheduler s_defaultScheduler = new AlchemyFrameScheduler();

    internal static IAlchemyFrameScheduler DefaultScheduler => s_defaultScheduler;

    /// <summary>
    /// Walks the WPF visual/logical tree to find an <see cref="IAlchemyFrameScheduler"/>
    /// stored via <see cref="FrameSchedulerProperty"/> on the nearest parent window or element.
    /// </summary>
    private static IAlchemyFrameScheduler ResolveFrameScheduler(DependencyObject element)
    {
        DependencyObject? current = element;
        while (current is not null)
        {
            if (current.GetValue(FrameSchedulerProperty) is IAlchemyFrameScheduler scheduler)
            {
                return scheduler;
            }
            current = current is System.Windows.FrameworkElement fe
                ? (fe.Parent ?? System.Windows.Media.VisualTreeHelper.GetParent(fe))
                : System.Windows.Media.VisualTreeHelper.GetParent(current);
        }
        return s_defaultScheduler;
    }

    private static void RenderAudioReactiveAlchemy(
        Image image,
        AlchemyAudioMotionState state,
        EventArgs args)
    {
        if (!IsElementEffectivelyActiveAndVisible(image) ||
            GetPreset(image) != 4)
        {
            StopAlchemySubscription(image);
            return;
        }

        if (state.IsRenderingSuspended)
        {
            return;
        }

        var frame = state.CurrentSpectrum;
        long spectrumAgeTicks = DateTime.UtcNow.Ticks - frame.TimestampUtcTicks;
        bool isFresh =
            frame.TimestampUtcTicks > 0 &&
            spectrumAgeTicks >= 0 &&
            spectrumAgeTicks <= TimeSpan.FromMilliseconds(350).Ticks;
        float bass = isFresh ? frame.Bass : 0f;
        float mid = isFresh ? frame.Mid : 0f;
        float treble = isFresh ? frame.Treble : 0f;

        ImageSource? albumArt = GetSource(image);

        // If settled at rest and a settled frame has already been rendered,
        // and no new audio or album art change has arrived, skip all processing.
        if (state.IsSettledAtRest && state.HasSettledFrameRendered && !isFresh &&
            ReferenceEquals(albumArt, state.CachedAlbumArtSource))
        {
            return;
        }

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
        var scheduler = ResolveFrameScheduler(image);

        double opacity = state.Advance(
            bass,
            mid,
            treble,
            renderingTime,
            surface == MediaBackdropSurface.Taskbar,
            preset.Scale,
            preset.Opacity,
            image.Source,
            albumArt,
            renderPixels,
            scheduler,
            surface);

        if (!ReferenceEquals(image.RenderTransform, state.Transform))
        {
            image.RenderTransformOrigin = new Point(0.5, 0.5);
            image.RenderTransform = state.Transform;
        }
        image.Opacity = opacity;
    }

    #endregion
}

internal sealed class AlchemyAudioMotionState
{
    #region Visual Scene Parameters & Animation Buffers

    private const int NodeCount = 16;
    private const int TrailDepth = 5;
    internal static readonly TimeSpan HomeFrameInterval =
        TimeSpan.FromSeconds(1.0 / 24.0);
    internal static readonly TimeSpan TaskbarFrameInterval =
        TimeSpan.FromSeconds(1.0 / 20.0);
    private static readonly TimeSpan HomeFrameIntervalDegraded =
        TimeSpan.FromSeconds(1.0 / 15.0);

    private TimeSpan _lastRenderingTime;
    private TimeSpan _lastAnimatedFrameTime;
    private TimeSpan _lastProcessedFrameTime;
    private bool _hasAnimatedFrame;
    private bool _hasProcessedFrame;

    // Suspension, resting settlement, and adaptive cadence state
    private bool _isRenderingSuspended;
    private bool _isSettledAtRest;
    private bool _hasSettledFrameRendered;
    private int _consecutiveSlowFramesHome;
    private bool _homeIntervalDegraded;

    private float _bass;
    private float _mid;
    private float _treble;
    private double _rotationAngle;
    private double _time;

    private readonly Point[][] _nodeTrails;
    private readonly ScaleTransform _scaleTransform = new();
    private readonly StreamGeometry _ribbonPath = new();
    private readonly StreamGeometry _innerRibbonPath = new();
    private readonly SolidColorBrush _shockBrush = new();
    private readonly SolidColorBrush _ribbonBrush = new();
    private readonly SolidColorBrush _innerRibbonBrush = new();
    private readonly SolidColorBrush[] _particleBrushes =
        new SolidColorBrush[TrailDepth];
    private readonly Pen _shockPen;
    private readonly Pen _ribbonPen;
    private readonly Pen _innerRibbonPen;

    private int _targetBassBits;
    private int _targetMidBits;
    private int _targetTrebleBits;
    private long _targetSequence;
    private long _targetTimestampUtcTicks;
    private ImageSource? _cachedAlbumArtSource;
    private uint[]? _cachedCoverPixels;
    private int _cachedArtW;
    private int _cachedArtH;

    private int _isFrameRunning;
    private CancellationTokenSource? _frameCts;
    private long _frameGeneration;

    #endregion

    #region Backdrop Animator Constructor & State Properties

    internal AlchemyAudioMotionState()
    {
        Transform = new TransformGroup();
        Transform.Children.Add(_scaleTransform);

        _shockPen = new Pen(_shockBrush, 1.0);
        _ribbonPen = new Pen(_ribbonBrush, 1.2);
        _innerRibbonPen = new Pen(_innerRibbonBrush, 0.8);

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
    internal bool IsRenderingSuspended => _isRenderingSuspended;
    internal bool IsSettledAtRest => _isSettledAtRest;
    internal bool HasSettledFrameRendered => _hasSettledFrameRendered;
    internal ImageSource? CachedAlbumArtSource => _cachedAlbumArtSource;

    internal AudioSpectrumFrame CurrentSpectrum => new(
        BitConverter.Int32BitsToSingle(Volatile.Read(ref _targetBassBits)),
        BitConverter.Int32BitsToSingle(Volatile.Read(ref _targetMidBits)),
        BitConverter.Int32BitsToSingle(Volatile.Read(ref _targetTrebleBits)),
        Volatile.Read(ref _targetSequence),
        Volatile.Read(ref _targetTimestampUtcTicks));

    internal void SetRenderingSuspended(bool suspended) => _isRenderingSuspended = suspended;
    internal void InvalidateRestFrame() => _hasSettledFrameRendered = false;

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

        if (frame.Bass > 0.002f || frame.Mid > 0.002f || frame.Treble > 0.002f)
        {
            _isSettledAtRest = false;
            _hasSettledFrameRendered = false;
        }
    }

    #endregion

    #region Frame Cadence & Adaptive Degradation

    internal static TimeSpan ResolveAnimationFrameInterval()
    {
        int targetFps = AnimationHelper.GetEffectiveTargetFps();
        return targetFps > 0 ? TimeSpan.FromSeconds(1.0 / targetFps) : TimeSpan.Zero;
    }

    /// <summary>
    /// Returns the effective frame interval for <paramref name="surface"/>.
    /// Home starts at 1/24 s and degrades to 1/15 s after repeated over-budget frames.
    /// Taskbar is always fixed at 1/20 s.
    /// </summary>
    internal TimeSpan ResolveFrameInterval(MediaBackdropSurface surface)
    {
        if (surface == MediaBackdropSurface.Taskbar)
        {
            return TaskbarFrameInterval;
        }

        return _homeIntervalDegraded ? HomeFrameIntervalDegraded : HomeFrameInterval;
    }

    /// <summary>
    /// Records the actual render duration of the last frame and degrades the
    /// Home cadence to 1/15 s after five consecutive over-budget frames.
    /// Taskbar cadence is always fixed; duration recordings are ignored for it.
    /// </summary>
    internal void RecordRenderDuration(TimeSpan duration, MediaBackdropSurface surface)
    {
        if (surface == MediaBackdropSurface.Taskbar)
        {
            return;
        }

        if (duration > HomeFrameInterval)
        {
            _consecutiveSlowFramesHome++;
            if (_consecutiveSlowFramesHome >= 5)
            {
                _homeIntervalDegraded = true;
            }
        }
        else
        {
            _consecutiveSlowFramesHome = 0;
        }
    }

    internal bool ShouldRenderFrame(
        TimeSpan renderingTime,
        MediaBackdropSurface surface)
    {
        TimeSpan interval = ResolveFrameInterval(surface);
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
        TimeSpan interval = ResolveAnimationFrameInterval();
        if (!_hasAnimatedFrame || renderingTime < _lastAnimatedFrameTime)
        {
            _hasAnimatedFrame = true;
            _lastAnimatedFrameTime = renderingTime;
            return true;
        }

        if (interval > TimeSpan.Zero && renderingTime - _lastAnimatedFrameTime < interval)
        {
            return false;
        }

        _lastAnimatedFrameTime = renderingTime;
        return true;
    }

    #endregion

    #region Buffer Allocation & In-Flight Frame Cancellation

    internal void CancelInFlightFrame()
    {
        var cts = Interlocked.Exchange(ref _frameCts, null);
        cts?.Cancel();
        cts?.Dispose();
        Interlocked.Exchange(ref _isFrameRunning, 0);
    }

    internal void ReleaseBuffers()
    {
        CancelInFlightFrame();
        _cachedCoverPixels = null;
        _cachedAlbumArtSource = null;
    }

    #endregion

    #region Advance & Audio Reactive Scene Processing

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
        bool renderPixels = true,
        IAlchemyFrameScheduler? scheduler = null,
        MediaBackdropSurface surface = MediaBackdropSurface.Home)
    {
        scheduler ??= MediaBackdropBehavior.DefaultScheduler;
        double elapsedSeconds = _lastRenderingTime == TimeSpan.Zero
            ? 1.0 / 60.0
            : (renderingTime - _lastRenderingTime).TotalSeconds;
        _lastRenderingTime = renderingTime;
        elapsedSeconds = Math.Clamp(elapsedSeconds, 1.0 / 240.0, 0.1);

        _bass = Smooth(_bass, Math.Clamp(bass, 0f, 1f), elapsedSeconds);
        _mid = Smooth(_mid, Math.Clamp(mid, 0f, 1f), elapsedSeconds);
        _treble = Smooth(_treble, Math.Clamp(treble, 0f, 1f), elapsedSeconds);

        const float LowThreshold = 0.002f;
        bool hasIncomingAudio = bass > LowThreshold || mid > LowThreshold || treble > LowThreshold;
        bool hasResidualEnergy = _bass > LowThreshold || _mid > LowThreshold || _treble > LowThreshold;
        bool isAudioActive = hasIncomingAudio || hasResidualEnergy;

        if (!isAudioActive)
        {
            _bass = 0f;
            _mid = 0f;
            _treble = 0f;
            _isSettledAtRest = true;
        }
        else
        {
            _isSettledAtRest = false;
            _hasSettledFrameRendered = false;
        }

        double timeStep = isAudioActive
            ? (0.7 + (_bass * 2.0) + (_treble * 1.3))
            : 0.0;

        _time += elapsedSeconds * timeStep;

        // Update global rotation angle for active audio motion
        if (isAudioActive)
        {
            double rotationSpeed = (isTaskbar ? 4.5 : 9.0) +
                (_treble * (isTaskbar ? 19.0 : 38.0)) +
                (_bass * (isTaskbar ? 11.0 : 23.0));
            _rotationAngle = (_rotationAngle + (elapsedSeconds * rotationSpeed)) % 360.0;
        }

        if (albumArtSource != _cachedAlbumArtSource || _cachedCoverPixels == null)
        {
            _cachedAlbumArtSource = albumArtSource;
            _cachedCoverPixels = MediaBackdropStyleService.ExtractBitmapPixels(albumArtSource, out _cachedArtW, out _cachedArtH);
            _hasSettledFrameRendered = false;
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
                var coverPixels = _cachedCoverPixels;
                int artW = _cachedArtW;
                int artH = _cachedArtH;
                int bgSegments = isTaskbar ? 6 : 8;

                if (coverPixels != null && coverPixels.Length > 0 && fractalBitmap.PixelWidth > 0 && fractalBitmap.PixelHeight > 0)
                {
                    if (!(_isSettledAtRest && _hasSettledFrameRendered))
                    {
                        if (Interlocked.CompareExchange(ref _isFrameRunning, 1, 0) == 0)
                        {
                            var cts = new CancellationTokenSource();
                            var oldCts = Interlocked.Exchange(ref _frameCts, cts);
                            oldCts?.Cancel();
                            oldCts?.Dispose();
                            long gen = Interlocked.Increment(ref _frameGeneration);

                            WriteableBitmap? coverJuliaBitmap = null;
                            RotateTransform? coverJuliaRotate = null;
                            int coverSegments = isTaskbar ? 8 : 12;

                            if (root.Children.Count >= 3 &&
                                root.Children[2] is DrawingGroup animatedPatternGroup &&
                                animatedPatternGroup.Children.Count >= 1 &&
                                animatedPatternGroup.Children[0] is DrawingGroup cjl)
                            {
                                if (cjl.Children.Count >= 1 &&
                                    cjl.Children[0] is ImageDrawing cid &&
                                    cid.ImageSource is WriteableBitmap cjb)
                                {
                                    coverJuliaBitmap = cjb;
                                }
                                if (cjl.Transform is RotateTransform cjr)
                                {
                                    coverJuliaRotate = cjr;
                                }
                            }

                            var req = new AlchemyFrameRequest(
                                fractalBitmap.PixelWidth,
                                fractalBitmap.PixelHeight,
                                coverJuliaBitmap?.PixelWidth ?? 0,
                                coverJuliaBitmap?.PixelHeight ?? 0,
                                coverPixels,
                                artW,
                                artH,
                                _time,
                                _rotationAngle,
                                _bass,
                                _mid,
                                _treble,
                                bgSegments,
                                coverJuliaBitmap != null ? coverSegments : 0,
                                gen);

                            var token = cts.Token;
                            _ = scheduler.RenderAsync(req, token).ContinueWith(t =>
                            {
                                bool dispatched = false;
                                try
                                {
                                    if (t.IsCompletedSuccessfully && t.Result is { } result)
                                    {
                                        if (!token.IsCancellationRequested &&
                                            (result.BackgroundPixels != null || result.CoverPixels != null))
                                        {
                                            var app = Application.Current;
                                            if (app != null)
                                            {
                                                dispatched = true;
                                                app.Dispatcher.BeginInvoke(() =>
                                                {
                                                    try
                                                    {
                                                        if (!token.IsCancellationRequested)
                                                        {
                                                            if (result.BackgroundPixels != null)
                                                            {
                                                                int stride = fractalBitmap.PixelWidth * 4;
                                                                fractalBitmap.WritePixels(
                                                                    new Int32Rect(0, 0, fractalBitmap.PixelWidth, fractalBitmap.PixelHeight),
                                                                    result.BackgroundPixels,
                                                                    stride,
                                                                    0);
                                                            }
                                                            if (result.CoverPixels != null && coverJuliaBitmap != null)
                                                            {
                                                                int stride = coverJuliaBitmap.PixelWidth * 4;
                                                                coverJuliaBitmap.WritePixels(
                                                                    new Int32Rect(0, 0, coverJuliaBitmap.PixelWidth, coverJuliaBitmap.PixelHeight),
                                                                    result.CoverPixels,
                                                                    stride,
                                                                    0);
                                                            }
                                                            if (coverJuliaRotate != null)
                                                            {
                                                                coverJuliaRotate.Angle = -_rotationAngle;
                                                            }
                                                            RecordRenderDuration(result.Duration, surface);
                                                        }
                                                    }
                                                    finally
                                                    {
                                                        if (_isSettledAtRest)
                                                        {
                                                            _hasSettledFrameRendered = true;
                                                        }
                                                        result.Dispose();
                                                        Interlocked.Exchange(ref _isFrameRunning, 0);
                                                    }
                                                }, System.Windows.Threading.DispatcherPriority.Render);
                                            }
                                            else
                                            {
                                                result.Dispose();
                                            }
                                        }
                                        else
                                        {
                                            result.Dispose();
                                        }
                                    }
                                }
                                finally
                                {
                                    if (_isSettledAtRest)
                                    {
                                        _hasSettledFrameRendered = true;
                                    }
                                    if (!dispatched)
                                    {
                                        Interlocked.Exchange(ref _isFrameRunning, 0);
                                    }
                                }
                            }, TaskScheduler.Default);
                        }
                    }
                }
                else
                {
                    if (_isSettledAtRest)
                    {
                        _hasSettledFrameRendered = true;
                    }
                }
            }

            // Layer 2: Update Album Cover Art Real-time Julia Set Fractal Star & Mandala Geometry
            if (root.Children.Count >= 3 &&
                root.Children[2] is DrawingGroup animatedPattern)
            {
                if (animatedPattern.Transform is TransformGroup transformGroup &&
                    transformGroup.Children.Count >= 2 &&
                    transformGroup.Children[0] is ScaleTransform patternScale &&
                    transformGroup.Children[1] is RotateTransform patternRotate)
                {
                    patternRotate.Angle = _rotationAngle;
                    double bassScaleRange = isTaskbar ? 0.03 : 0.84;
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
                if (!(_isSettledAtRest && _hasSettledFrameRendered))
                {
                    RenderAttractorRibbonLayer(ribbonParticleLayer, root.ClipGeometry?.Bounds ?? Rect.Empty, isTaskbar, isAudioActive);
                    if (_isSettledAtRest)
                    {
                        _hasSettledFrameRendered = true;
                    }
                }
            }
        }
        else
        {
            if (_isSettledAtRest)
            {
                _hasSettledFrameRendered = true;
            }
        }

        double containerScaleRange = isTaskbar ? 0.013 : 0.026;
        double scale = baseScale * (1.0 + (_bass * containerScaleRange));
        _scaleTransform.ScaleX = scale;
        _scaleTransform.ScaleY = scale;

        return Math.Clamp(
            baseOpacity * (0.92 + (_mid * 0.08)),
            0.0,
            1.0);
    }

    #endregion

    #region Attractor Ribbons & Particle Drawing Context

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

        // --- WMP-style neon color palette: Cyan (0) → Magenta (0.5) → Gold (1.0) ---
        byte rMain, gMain, bMain;
        if (_treble < 0.5f)
        {
            float t = _treble * 2f;
            rMain = (byte)(30 + t * 195); // Cyan → Magenta: 30 → 225
            gMain = (byte)(220 - t * 140); // 220 → 80
            bMain = (byte)(255 - t * 40); // 255 → 215
        }
        else
        {
            float t = (_treble - 0.5f) * 2f;
            rMain = (byte)(225 + t * 30); // Magenta → Gold: 225 → 255
            gMain = (byte)(80 + t * 140); // 80 → 220
            bMain = (byte)(215 - t * 175); // 215 → 40
        }
        // Inner ribbon complementary tint (rotated ~120° in RGB)
        byte rInner = (byte)(gMain * 0.5 + bMain * 0.5);
        byte gInner = (byte)(bMain * 0.5 + rMain * 0.5);
        byte bInner = (byte)(rMain * 0.5 + gMain * 0.5);

        // 1. Calculate 16 Attractor Node positions (Lissajous chaotic orbits)
        double baseRadius = (minDim * (isTaskbar ? 0.16 : 0.24)) + (_bass * minDim * (isTaskbar ? 0.16 : 0.29));
        double twist = 2.0 + (_mid * 3.7);
        for (int i = 0; i < NodeCount; i++)
        {
            double phi = (i * 2.0 * Math.PI) / NodeCount;
            double x = center.X + (baseRadius * Math.Cos(_time * 0.66 + phi)) +
            (baseRadius * 0.32 * Math.Cos(twist * _time + (2.0 * phi)));
            double y = center.Y + (baseRadius * Math.Sin(_time * 0.66 + phi)) +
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
            // Pillar 1: Bass Shockwave — double ring (outer + inner) WMP-style
            if (_bass > 0.04f && isAudioActive)
            {
                double shockRadius = (minDim * 0.12) + (_bass * minDim * 0.4);
                byte shockAlpha = (byte)(180 * _bass);
                _shockBrush.Color = Color.FromArgb(shockAlpha, rMain, gMain, bMain);
                _shockPen.Thickness = Math.Max(1.0, _bass * 3.7);
                dc.DrawEllipse(null, _shockPen, center, shockRadius, shockRadius);
                // Inner echo ring (WMP double-ring effect)
                double innerShockRadius = shockRadius * 0.60;
                byte innerShockAlpha = (byte)(shockAlpha * 0.55);
                _innerRibbonBrush.Color = Color.FromArgb(innerShockAlpha, rMain, gMain, bMain);
                _innerRibbonPen.Thickness = Math.Max(0.6, _bass * 1.7);
                dc.DrawEllipse(null, _innerRibbonPen, center, innerShockRadius, innerShockRadius);
            }
            // Pillar 2: Main Torsion Ribbon — all 16 nodes closed polygon
            using (StreamGeometryContext context = _ribbonPath.Open())
            {
                for (int i = 0; i < NodeCount; i++)
                {
                    Point head = _nodeTrails[i][0];
                    if (i == 0)
                        context.BeginFigure(head, isFilled: false, isClosed: true);
                    else
                        context.LineTo(head, isStroked: true, isSmoothJoin: true);
                }
            }
            byte ribbonAlpha = isAudioActive ? (byte)200 : (byte)95;
            double ribbonThickness = Math.Max(1.2, 1.2 + (_mid * 3.7));
            _ribbonBrush.Color = Color.FromArgb(ribbonAlpha, rMain, gMain, bMain);
            _ribbonPen.Thickness = ribbonThickness;
            dc.DrawGeometry(null, _ribbonPen, _ribbonPath);
            // Pillar 3: Inner Ribbon — alternate nodes (WMP entrelazado, complementary color)
            using (StreamGeometryContext context = _innerRibbonPath.Open())
            {
                bool started = false;
                for (int i = 0; i < NodeCount; i += 2)
                {
                    Point head = _nodeTrails[i][0];
                    if (!started)
                    {
                        context.BeginFigure(head, isFilled: false, isClosed: true);
                        started = true;
                    }
                    else
                    {
                        context.LineTo(head, isStroked: true, isSmoothJoin: true);
                    }
                }
            }
            byte innerRibbonAlpha = isAudioActive ? (byte)155 : (byte)60;
            _innerRibbonBrush.Color = Color.FromArgb(innerRibbonAlpha, rInner, gInner, bInner);
            _innerRibbonPen.Thickness = Math.Max(0.8, ribbonThickness * 0.55);
            dc.DrawGeometry(null, _innerRibbonPen, _innerRibbonPath);
            // Pillar 4 & 5: Particles and Motion-Blur Trail Estelas (Batched by trail brush)
            for (int t = 0; t < TrailDepth; t++)
            {
                double fade = 1.0 - ((double)t / TrailDepth);
                SolidColorBrush particleBrush = _particleBrushes[t];
                particleBrush.Color = Color.FromRgb(rMain, gMain, bMain);
                particleBrush.Opacity = (165.0 / 255.0) * fade * (isAudioActive ? 1.0 : 0.45);
                double dotRadius = Math.Max(1.2, 3.2 * fade * (1.0 + (_treble * 0.85)));

                for (int i = 0; i < NodeCount; i++)
                {
                    Point pt = _nodeTrails[i][t];
                    if (pt.X <= 0 || pt.Y <= 0) continue;
                    dc.DrawEllipse(particleBrush, null, pt, dotRadius, dotRadius);
                }
            }
        }
    }

    #endregion

    #region Math Smoothing Helpers

    private static float Smooth(float current, float target, double elapsedSeconds)
    {
        double response = target > current ? 14.0 : 5.0;
        float amount = (float)(1.0 - Math.Exp(-response * elapsedSeconds));
        return current + ((target - current) * amount);
    }

    #endregion
}
