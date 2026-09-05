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

    public static readonly DependencyProperty IsForegroundCoverProperty =
        DependencyProperty.RegisterAttached(
            "IsForegroundCover",
            typeof(bool),
            typeof(MediaBackdropBehavior),
            new PropertyMetadata(false, OnBackdropPropertyChanged));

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

    public static bool GetIsForegroundCover(DependencyObject obj) =>
        (bool)obj.GetValue(IsForegroundCoverProperty);
    public static void SetIsForegroundCover(DependencyObject obj, bool value) =>
        obj.SetValue(IsForegroundCoverProperty, value);

    public static void Refresh(Image image)
    {
        Apply(image, force: true);
        if (!GetIsForegroundCover(image))
        {
            UpdateAlchemySubscription(image);
        }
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
                if (!GetIsForegroundCover(image))
                {
                    StopAlchemySubscription(image);
                    MediaBackdropStyleService.ReleaseBackdropImageSource(GetSource(image));
                }
                image.Source = null;
                if (GetIsForegroundCover(image))
                {
                    MediaBackdropStyleService.ApplyForegroundCoverPresetToImageStyle(image, 0, GetSurface(image));
                }
                else
                {
                    MediaBackdropStyleService.ApplyPresetToImageStyle(image, 0, GetSurface(image));
                }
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
                        if (!GetIsForegroundCover(image))
                        {
                            UpdateAlchemySubscription(image);
                        }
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
                        if (!GetIsForegroundCover(image))
                        {
                            UpdateAlchemySubscription(image);
                        }
                    });
                };
                image.SetValue(ActiveDownloadingImageProperty, newSource);
                image.SetValue(DownloadCompletedHandlerProperty, completedHandler);
                image.SetValue(DownloadFailedHandlerProperty, failedHandler);
                newSource.DownloadCompleted += completedHandler;
                newSource.DownloadFailed += failedHandler;
            }
            Apply(image, force: true);
            if (!GetIsForegroundCover(image))
            {
                UpdateAlchemySubscription(image);
            }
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
                if (!GetIsForegroundCover(image))
                {
                    UpdateAlchemySubscription(image);
                }
            }
            else
            {
                if (!GetIsForegroundCover(image))
                {
                    StopAlchemySubscription(image);
                }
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
                if (!GetIsForegroundCover(image))
                {
                    UpdateAlchemySubscription(image);
                }
            }
            else
            {
                if (!GetIsForegroundCover(image))
                {
                    StopAlchemySubscription(image);
                }
            }
        }
    }

    private static void ImageOnUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is Image image)
        {
            DetachDownloadHandlers(image);
            if (!GetIsForegroundCover(image))
            {
                StopAlchemySubscription(image);
                MediaBackdropStyleService.ReleaseBackdropImageSource(GetSource(image));
            }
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
        if (GetIsForegroundCover(image))
        {
            ApplyForegroundCover(image);
            return;
        }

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

    private static void ApplyForegroundCover(Image image)
    {
        if (!GetIsEnabled(image))
        {
            image.Source = null;
            MediaBackdropStyleService.ApplyForegroundCoverPresetToImageStyle(image, 0, GetSurface(image));
            return;
        }

        int preset = GetPreset(image);
        var surface = GetSurface(image);
        var coverPreset = MediaBackdropStyleService.ResolveForegroundCoverPreset(preset, surface);

        if (!coverPreset.IsVisible)
        {
            image.Source = null;
            MediaBackdropStyleService.ApplyForegroundCoverPresetToImageStyle(image, preset, surface);
            return;
        }

        var source = GetSource(image);
        image.Source = source;
        MediaBackdropStyleService.ApplyForegroundCoverPresetToImageStyle(image, preset, surface);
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
            !GetIsForegroundCover(image) &&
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

