using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using MicaWPF.Core.Enums;

namespace FluentFlyoutWPF.Services;

#region Domain Models & Types

public enum MediaBackdropMaskKind
{
    None,
    CoverGlow,
    RisingGlow
}

public sealed class MediaBackdropStyleDefinition
{
    public MediaBackdropStyleDefinition(
        int id,
        string nameEs,
        string descriptionEs,
        double blurRadius,
        double flyoutOpacity,
        double homeOpacity,
        double scale,
        MediaBackdropMaskKind maskKind)
    {
        Id = id;
        NameEs = nameEs;
        DescriptionEs = descriptionEs;
        BlurRadius = blurRadius;
        FlyoutOpacity = flyoutOpacity;
        HomeOpacity = homeOpacity;
        Scale = scale;
        MaskKind = maskKind;
    }

    public int Id { get; }
    public string NameEs { get; }
    public string DescriptionEs { get; }
    public double BlurRadius { get; }
    public double FlyoutOpacity { get; }
    public double HomeOpacity { get; }
    public double Scale { get; }
    public MediaBackdropMaskKind MaskKind { get; }
}

public enum MediaBackdropSurface
{
    Flyout,
    Home,
    Taskbar
}

public readonly record struct MediaBackdropSurfacePreset(
    double BlurRadius,
    double Opacity,
    double Scale,
    Brush? OpacityMask);

internal readonly record struct BackdropArtworkComposition(
    double FillOpacity,
    double ContainedOpacity,
    double ContainedScale);

#endregion

public static class MediaBackdropStyleService
{
    #region Style Definitions & Presets

    private const int RenderWidth = 720;
    private const int RenderHeight = 420;
    private const int TaskbarRenderWidth = 360;
    private const int TaskbarRenderHeight = 120;
    private const double MinimumTaskbarOpacity = 0.70;
    private const double MaximumTaskbarOpacity = 0.82;
    private const double MaximumTaskbarBlurRadius = 12;

    internal const int ProcessedSourceCacheCapacity = 6;
    private static readonly object ProcessedSourceCacheGate = new();
    private static readonly List<ProcessedSourceCacheEntry> ProcessedSourceCache = [];
    private static readonly Dictionary<Wpf.Ui.Appearance.ApplicationTheme, ImageSource> FallbackImageCache = [];
    private static readonly Brush CoverGlowFlyoutOpacityMask =
        BuildCoverGlowFlyoutOpacityMask();
    private static readonly Brush RisingGlowOpacityMask =
        BuildRisingGlowOpacityMask();
    private static long _processedSourceAccessSequence;

    private readonly record struct ProcessedSourceCacheKey(
        int PresetId,
        MediaBackdropSurface Surface,
        Wpf.Ui.Appearance.ApplicationTheme Theme,
        int Width,
        int Height);

    private sealed class ProcessedSourceCacheEntry
    {
        public required WeakReference<ImageSource> Artwork { get; init; }
        public required WeakReference<ImageSource> ProcessedSource { get; init; }
        public required ProcessedSourceCacheKey Key { get; init; }
        public long LastAccessSequence { get; set; }
    }

    internal readonly record struct BackdropColors(Color Primary, Color Secondary, Color Accent);

    private static readonly IReadOnlyDictionary<int, MediaBackdropStyleDefinition> Definitions =
        new Dictionary<int, MediaBackdropStyleDefinition>
        {
            [0] = new(0, "Ninguno", "Sin fondo blur.", 0, 0.0, 0.0, 1.0, MediaBackdropMaskKind.None),
            [1] = new(1, "Resplandor de Portada", "Destello radial centrado/desplazado que emula la luz trasera de la caratula.", 16, 0.95, 0.82, 1.01, MediaBackdropMaskKind.CoverGlow),
            [2] = new(2, "Resplandor Ascendente", "Degradado de luz suave ascendente desde la parte inferior.", 16, 0.95, 0.82, 1.01, MediaBackdropMaskKind.RisingGlow),
            [3] = new(3, "Desenfoque Suave", "Caratula reconocible con desenfoque moderado y cobertura uniforme.", 16, 0.95, 0.82, 1.01, MediaBackdropMaskKind.None),
            [4] = new(4, "Alquimia", "Patrones fractales y caleidoscopicos basados en la caratula.", 16, 0.95, 0.82, 1.01, MediaBackdropMaskKind.None)
        };

    public static MediaBackdropStyleDefinition GetDefinition(int optionIndex)
    {
        return Definitions.TryGetValue(optionIndex, out var definition)
            ? definition
            : Definitions[0];
    }

    public static MediaBackdropSurfacePreset ResolveSurfacePreset(
        int optionIndex,
        MediaBackdropSurface surface,
        double targetWidth = 0,
        double targetHeight = 0,
        bool isAcrylicEnabled = false)
    {
        var definition = GetDefinition(optionIndex);
        if (definition.Id == 0)
        {
            return new MediaBackdropSurfacePreset(0, 0, 1, null);
        }

        double opacity = surface switch
        {
            MediaBackdropSurface.Home => definition.HomeOpacity,
            MediaBackdropSurface.Taskbar => Math.Clamp(
                definition.Id == 3
                    ? 0.82
                    : Math.Max(definition.HomeOpacity, MinimumTaskbarOpacity),
                MinimumTaskbarOpacity,
                MaximumTaskbarOpacity),
            _ => isAcrylicEnabled
                ? Math.Min(0.50, definition.FlyoutOpacity * 0.52)
                : definition.FlyoutOpacity
        };

        double blurRadius = surface switch
        {
            MediaBackdropSurface.Taskbar => Math.Min(6, definition.BlurRadius * 0.20),
            MediaBackdropSurface.Flyout => Math.Min(18, definition.BlurRadius * 0.55),
            _ => definition.BlurRadius
        };

        double scale = surface switch
        {
            MediaBackdropSurface.Taskbar => 1.02 + ((definition.Scale - 1.0) * 0.25),
            MediaBackdropSurface.Home => 1.0,
            _ => definition.Scale
        };

        return new MediaBackdropSurfacePreset(
            blurRadius,
            opacity,
            scale,
            GetOpacityMask(definition.MaskKind, surface, targetWidth, targetHeight));
    }

    #endregion

    #region Backdrop Image Creation & Composition Pipeline

    public static ImageSource? CreateBackdropImageSource(
        int optionIndex,
        MediaBackdropSurface surface,
        ImageSource? imageSource)
        => CreateBackdropImageSource(optionIndex, surface, imageSource, 0, 0);

    public static ImageSource? CreateBackdropImageSource(
        int optionIndex,
        MediaBackdropSurface surface,
        ImageSource? imageSource,
        double targetWidth,
        double targetHeight)
    {
        var definition = GetDefinition(optionIndex);
        if (definition.Id == 0)
        {
            RemoveProcessedSources(imageSource);
            return null;
        }

        if (imageSource == null)
        {
            return GetFallbackImageSource();
        }

        bool isDownloading = imageSource is BitmapImage bi && bi.IsDownloading;
        if (isDownloading)
        {
            return GetFallbackImageSource();
        }

        var (width, height) = ResolveRenderSize(surface, targetWidth, targetHeight);
        var cacheKey = new ProcessedSourceCacheKey(
            definition.Id,
            surface,
            Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme(),
            width,
            height);
        if (TryGetProcessedSource(imageSource, cacheKey, out var cachedSource))
        {
            return cachedSource;
        }

        var source = definition.Id switch
        {
            1 => CreateCoverGlowImageSource(imageSource, surface, width, height),
            2 => CreateRisingGlowImageSource(imageSource, surface, width, height),
            3 => CreateSoftBlurImageSource(imageSource, surface, width, height),
            4 => CreateAlchemyFractalImageSource(imageSource, surface, width, height),
            _ => imageSource
        };

        StoreProcessedSource(imageSource, cacheKey, source);
        return source;
    }

    internal static BackdropArtworkComposition ResolveArtworkComposition(
        int optionIndex,
        MediaBackdropSurface surface)
    {
        if (surface == MediaBackdropSurface.Taskbar)
        {
            return optionIndex switch
            {
                1 => new BackdropArtworkComposition(0.34, 0, 0),
                2 => new BackdropArtworkComposition(0.30, 0, 0),
                3 => new BackdropArtworkComposition(1.00, 0, 0),
                _ => default
            };
        }

        return (optionIndex, surface) switch
        {
            (1, MediaBackdropSurface.Home) => new BackdropArtworkComposition(0.28, 0.44, 0.82),
            (1, _) => new BackdropArtworkComposition(0.32, 0.40, 0.78),
            (2, MediaBackdropSurface.Home) => new BackdropArtworkComposition(0.24, 0.40, 0.82),
            (2, _) => new BackdropArtworkComposition(0.28, 0.36, 0.78),
            (3, MediaBackdropSurface.Home) => new BackdropArtworkComposition(0.32, 0.74, 0.82),
            (3, _) => new BackdropArtworkComposition(0.36, 0.66, 0.78),
            _ => default
        };
    }

    private static bool TryGetProcessedSource(
        ImageSource artwork,
        ProcessedSourceCacheKey key,
        out ImageSource? processedSource)
    {
        lock (ProcessedSourceCacheGate)
        {
            for (int index = ProcessedSourceCache.Count - 1; index >= 0; index--)
            {
                ProcessedSourceCacheEntry entry = ProcessedSourceCache[index];
                if (!entry.Artwork.TryGetTarget(out ImageSource? cachedArtwork) ||
                    !entry.ProcessedSource.TryGetTarget(out ImageSource? cachedProcessedSource))
                {
                    ProcessedSourceCache.RemoveAt(index);
                    continue;
                }

                if (ReferenceEquals(cachedArtwork, artwork) && entry.Key == key)
                {
                    entry.LastAccessSequence = ++_processedSourceAccessSequence;
                    processedSource = cachedProcessedSource;
                    return true;
                }
            }
        }

        processedSource = null;
        return false;
    }

    private static void StoreProcessedSource(
        ImageSource artwork,
        ProcessedSourceCacheKey key,
        ImageSource processedSource)
    {
        lock (ProcessedSourceCacheGate)
        {
            for (int index = ProcessedSourceCache.Count - 1; index >= 0; index--)
            {
                ProcessedSourceCacheEntry entry = ProcessedSourceCache[index];
                if (!entry.Artwork.TryGetTarget(out ImageSource? cachedArtwork) ||
                    !entry.ProcessedSource.TryGetTarget(out _) ||
                    (ReferenceEquals(cachedArtwork, artwork) && entry.Key.Surface == key.Surface))
                {
                    ProcessedSourceCache.RemoveAt(index);
                }
            }

            if (ProcessedSourceCache.Count >= ProcessedSourceCacheCapacity)
            {
                int oldestIndex = 0;
                long oldestSequence = ProcessedSourceCache[0].LastAccessSequence;
                for (int index = 1; index < ProcessedSourceCache.Count; index++)
                {
                    if (ProcessedSourceCache[index].LastAccessSequence < oldestSequence)
                    {
                        oldestIndex = index;
                        oldestSequence = ProcessedSourceCache[index].LastAccessSequence;
                    }
                }

                ProcessedSourceCache.RemoveAt(oldestIndex);
            }

            ProcessedSourceCache.Add(new ProcessedSourceCacheEntry
            {
                Artwork = new WeakReference<ImageSource>(artwork),
                ProcessedSource = new WeakReference<ImageSource>(processedSource),
                Key = key,
                LastAccessSequence = ++_processedSourceAccessSequence
            });
        }
    }

    private static void RemoveProcessedSources(ImageSource? artwork)
    {
        lock (ProcessedSourceCacheGate)
        {
            for (int index = ProcessedSourceCache.Count - 1; index >= 0; index--)
            {
                ProcessedSourceCacheEntry entry = ProcessedSourceCache[index];
                if (!entry.Artwork.TryGetTarget(out ImageSource? cachedArtwork) ||
                    !entry.ProcessedSource.TryGetTarget(out _) ||
                    artwork == null ||
                    ReferenceEquals(cachedArtwork, artwork))
                {
                    ProcessedSourceCache.RemoveAt(index);
                }
            }
        }
    }

    internal static int GetLiveProcessedSourceCount()
    {
        lock (ProcessedSourceCacheGate)
        {
            for (int index = ProcessedSourceCache.Count - 1; index >= 0; index--)
            {
                if (!ProcessedSourceCache[index].Artwork.TryGetTarget(out _) ||
                    !ProcessedSourceCache[index].ProcessedSource.TryGetTarget(out _))
                {
                    ProcessedSourceCache.RemoveAt(index);
                }
            }

            return ProcessedSourceCache.Count;
        }
    }

    internal static void ClearProcessedSourceCache()
    {
        lock (ProcessedSourceCacheGate)
        {
            ProcessedSourceCache.Clear();
        }
    }

    public static void ReleaseBackdropImageSource(ImageSource? artwork)
    {
        RemoveProcessedSources(artwork);
    }

    public static void ApplyPresetToImageStyle(
        Image? target,
        int optionIndex,
        MediaBackdropSurface surface,
        double additionalBlurRadius = 0,
        bool isAcrylicEnabled = false)
    {
        if (target == null)
        {
            return;
        }

        target.HorizontalAlignment = HorizontalAlignment.Stretch;
        target.VerticalAlignment = VerticalAlignment.Stretch;
        target.RenderTransformOrigin = new Point(0.5, 0.5);

        double targetW = target.ActualWidth > 0 ? target.ActualWidth : target.RenderSize.Width;
        double targetH = target.ActualHeight > 0 ? target.ActualHeight : target.RenderSize.Height;
        var preset = ResolveSurfacePreset(optionIndex, surface, targetW, targetH, isAcrylicEnabled);
        if (optionIndex == 0)
        {
            target.Visibility = Visibility.Collapsed;
            target.Opacity = 0.0;
            target.OpacityMask = null;
            target.RenderTransform = Transform.Identity;
            SetBlurRadius(target, 0);
            return;
        }

        target.Visibility = Visibility.Visible;
        target.Opacity = preset.Opacity;
        target.OpacityMask = preset.OpacityMask;

        // Limpiar animaciones previas en la transformación de forma segura
        if (target.RenderTransform is TransformGroup oldGroup && !oldGroup.IsFrozen)
        {
            foreach (var child in oldGroup.Children)
            {
                if (child is ScaleTransform st && !st.IsFrozen)
                {
                    st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                    st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                }
                else if (child is RotateTransform rt && !rt.IsFrozen)
                {
                    rt.BeginAnimation(RotateTransform.AngleProperty, null);
                }
            }
        }
        else if (target.RenderTransform is ScaleTransform oldScale && !oldScale.IsFrozen)
        {
            oldScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            oldScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        }
        else if (target.RenderTransform is RotateTransform oldRotate && !oldRotate.IsFrozen)
        {
            oldRotate.BeginAnimation(RotateTransform.AngleProperty, null);
        }

        if (optionIndex != 4 || target.RenderTransform is not TransformGroup)
        {
            if (target.RenderTransform is ScaleTransform reusableScale &&
                !reusableScale.IsFrozen)
            {
                reusableScale.ScaleX = preset.Scale;
                reusableScale.ScaleY = preset.Scale;
            }
            else
            {
                target.RenderTransform = new ScaleTransform(
                    preset.Scale,
                    preset.Scale);
            }
        }

        SetBlurRadius(
            target,
            ResolveEffectiveBlurRadius(
                optionIndex,
                surface,
                additionalBlurRadius));
    }

    public static double ResolveEffectiveBlurRadius(
        int optionIndex,
        MediaBackdropSurface surface,
        double additionalBlurRadius = 0)
    {
        if (GetDefinition(optionIndex).Id == 0)
        {
            return 0;
        }

        var preset = ResolveSurfacePreset(optionIndex, surface);
        double effectiveRadius = preset.BlurRadius + Math.Max(0, additionalBlurRadius);

        // Excessive blur on a 40 px taskbar surface collapses the artwork into
        // an almost transparent strip. The widget option still adds blur, but
        // stays inside a usable visual range.
        return surface == MediaBackdropSurface.Taskbar
            ? Math.Min(MaximumTaskbarBlurRadius, effectiveRadius)
            : effectiveRadius;
    }

    private static ImageBrush CreateImageBrush(ImageSource source, Stretch stretch = Stretch.UniformToFill)
    {
        var brush = new ImageBrush(source)
        {
            Stretch = stretch,
            AlignmentX = AlignmentX.Center,
            AlignmentY = AlignmentY.Center
        };
        RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality);
        RenderOptions.SetEdgeMode(brush, EdgeMode.Unspecified);
        brush.Freeze();
        return brush;
    }

    #endregion

    #region Glow & Soft Blur Renderers

    private static ImageSource CreateCoverGlowImageSource(ImageSource? imageSource, MediaBackdropSurface surface, int width, int height)
    {
        var colors = ExtractBackdropColors(imageSource);
        bool isCompactHome = surface == MediaBackdropSurface.Home && PageBackdropPositionService.IsCompactLayout(width);
        Point normCenter = surface == MediaBackdropSurface.Home
            ? PageBackdropPositionService.GetNormalizedGlowCenter(width)
            : new Point(surface == MediaBackdropSurface.Taskbar ? 0.50 : 0.18, 0.52);
        var center = new Point(width * normCenter.X, height * normCenter.Y);

        var drawingVisual = new DrawingVisual();
        using (var dc = drawingVisual.RenderOpen())
        {
            DrawBackdropBase(dc, imageSource, colors, surface, width, height, 1);
            DrawRadialGlow(dc, center, width * (isCompactHome ? 0.90 : 0.85), height * 0.75, colors.Primary, 195, 110);
            if (isCompactHome)
            {
                DrawRadialGlow(dc, new Point(center.X + width * 0.18, center.Y - height * 0.08), width * 0.50, height * 0.45, colors.Secondary, 130, 60);
                DrawRadialGlow(dc, new Point(center.X - width * 0.18, center.Y - height * 0.08), width * 0.50, height * 0.45, colors.Accent, 110, 50);
            }
            else
            {
                DrawRadialGlow(dc, new Point(center.X + width * 0.20, center.Y - height * 0.08), width * 0.55, height * 0.45, colors.Secondary, 135, 65);
                DrawRadialGlow(dc, new Point(center.X - width * 0.05, center.Y + height * 0.14), width * 0.42, height * 0.35, colors.Accent, 105, 50);
            }
        }

        return RenderVisual(drawingVisual, width, height);
    }

    private static ImageSource CreateRisingGlowImageSource(ImageSource? imageSource, MediaBackdropSurface surface, int width, int height)
    {
        var colors = ExtractBackdropColors(imageSource);
        var drawingVisual = new DrawingVisual();

        using (var dc = drawingVisual.RenderOpen())
        {
            DrawBackdropBase(dc, imageSource, colors, surface, width, height, 2);

            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0.5, 1.0),
                EndPoint = new Point(0.5, 0.0)
            };
            brush.GradientStops.Add(new GradientStop(WithAlpha(colors.Primary, 195), 0.0));
            brush.GradientStops.Add(new GradientStop(WithAlpha(colors.Secondary, 138), 0.26));
            brush.GradientStops.Add(new GradientStop(WithAlpha(colors.Accent, 74), 0.56));
            brush.GradientStops.Add(new GradientStop(WithAlpha(colors.Accent, 0), 1.0));
            brush.Freeze();

            dc.DrawRectangle(brush, null, new Rect(0, 0, width, height));
            DrawRadialGlow(dc, new Point(width * 0.5, height * 0.98), width * 0.65, height * 0.46, colors.Primary, 120, 0);
        }

        return RenderVisual(drawingVisual, width, height);
    }

    private static ImageSource CreateSoftBlurImageSource(
        ImageSource imageSource,
        MediaBackdropSurface surface,
        int width,
        int height)
    {
        var colors = ExtractBackdropColors(imageSource);
        var drawingVisual = new DrawingVisual();

        using (var dc = drawingVisual.RenderOpen())
        {
            DrawArtworkComposition(
                dc,
                imageSource,
                surface,
                new Rect(0, 0, width, height),
                ResolveArtworkComposition(3, surface));

            var theme = Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme();
            var readabilityOverlay = new SolidColorBrush(
                theme == Wpf.Ui.Appearance.ApplicationTheme.Dark
                    ? Color.FromArgb(42, 8, 8, 11)
                    : Color.FromArgb(38, 255, 255, 255));
            readabilityOverlay.Freeze();
            dc.DrawRectangle(
                readabilityOverlay,
                null,
                new Rect(0, 0, width, height));

            var tint = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            tint.GradientStops.Add(
                new GradientStop(WithAlpha(colors.Primary, 34), 0));
            tint.GradientStops.Add(
                new GradientStop(WithAlpha(colors.Secondary, 18), 0.55));
            tint.GradientStops.Add(
                new GradientStop(WithAlpha(colors.Accent, 28), 1));
            tint.Freeze();
            dc.DrawRectangle(tint, null, new Rect(0, 0, width, height));
        }

        return RenderVisual(drawingVisual, width, height);
    }

    #endregion

    #region Alchemy Kaleidoscope & Fractal Algorithms

    private static ImageSource CreateAlchemyFractalImageSource(
        ImageSource imageSource,
        MediaBackdropSurface surface,
        int width,
        int height)
    {
        var colors = ExtractBackdropColors(imageSource);
        var theme = Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme();
        var center = new Point(width * 0.5, height * 0.5);
        double radius = Math.Sqrt(
            Math.Pow(width * 0.5, 2) +
            Math.Pow(height * 0.5, 2)) * 1.08;

        int segmentCount = surface == MediaBackdropSurface.Taskbar ? 8 : 12;
        double segmentAngle = 360.0 / segmentCount;
        double artworkOpacity = surface == MediaBackdropSurface.Taskbar ? 0.45 : 0.52;

        var bounds = new Rect(0, 0, width, height);
        var clip = new RectangleGeometry(bounds);
        clip.Freeze();

        var root = new DrawingGroup
        {
            ClipGeometry = clip
        };

        // Layer 0: Cover-Art Julia Set Background
        double aspect = (width > 0 && height > 0) ? (double)width / height : 1.7777777;
        int targetW, targetH;
        if (surface == MediaBackdropSurface.Taskbar)
        {
            // Taskbar keeps a small proportional size to stay performant (rendered every frame).
            targetW = Math.Clamp(width, 180, 480);
            targetH = Math.Clamp(height, 40, 160);
        }
        else
        {
            // Scale the per-frame fractal bitmap to the actual container size, capped at
            // Adaptive rendering starts at the balanced quality tier. Cadence can
            // later rise or fall without allocating a second full-size surface.
            const int MaxFractalDim = 540;
            if (width >= height)
            {
                targetW = Math.Min(width, MaxFractalDim);
                targetH = Math.Clamp((int)Math.Round(targetW / aspect), 120, MaxFractalDim);
            }
            else
            {
                targetH = Math.Min(height, MaxFractalDim);
                targetW = Math.Clamp((int)Math.Round(targetH * aspect), 120, MaxFractalDim);
            }
        }

        var bgBitmap = new WriteableBitmap(
            targetW,
            targetH,
            96,
            96,
            PixelFormats.Bgra32,
            null);

        var coverPixels = ExtractBitmapPixels(imageSource, out int artW, out int artH);
        int bgSegments = surface == MediaBackdropSurface.Taskbar ? 6 : 8;
        if (coverPixels.Length > 0 && targetW > 0 && targetH > 0)
        {
            RenderCoverArtJuliaFractalTunnelFrame(
                bgBitmap,
                coverPixels,
                artW,
                artH,
                0.0,
                0.0,
                0f,
                0f,
                0f,
                bgSegments);
        }

        var fractalLayer = new DrawingGroup();
        using (DrawingContext dc = fractalLayer.Open())
        {
            dc.DrawImage(bgBitmap, bounds);
        }
        root.Children.Add(fractalLayer);

        // Layer 1: Radial Ambient Glow Overlay
        var ambientLayer = new DrawingGroup();
        using (DrawingContext dc = ambientLayer.Open())
        {
            DrawRadialGlow(
                dc,
                center,
                width * 0.58,
                height * 0.68,
                colors.Primary,
                95,
                32);
        }
        ambientLayer.Freeze();
        root.Children.Add(ambientLayer);

        // Layer 2: Album Cover Art Real-time Julia Set Fractal Star & Mandala Geometry Layer
        var patternTransform = new TransformGroup();
        var patternScale = new ScaleTransform(1.0, 1.0, center.X, center.Y);
        var patternRotate = new RotateTransform(0.0, center.X, center.Y);
        patternTransform.Children.Add(patternScale);
        patternTransform.Children.Add(patternRotate);

        var animatedPattern = new DrawingGroup
        {
            Transform = patternTransform
        };

        var coverJuliaBitmap = new WriteableBitmap(
            targetW,
            targetH,
            96,
            96,
            PixelFormats.Bgra32,
            null);

        var coverJuliaRotate = new RotateTransform(0.0, center.X, center.Y);
        var coverJuliaLayer = new DrawingGroup
        {
            Transform = coverJuliaRotate
        };
        using (DrawingContext dc = coverJuliaLayer.Open())
        {
            dc.DrawImage(coverJuliaBitmap, bounds);
        }
        animatedPattern.Children.Add(coverJuliaLayer);

        var geometryLayer = new DrawingGroup();
        using (DrawingContext dc = geometryLayer.Open())
        {
            DrawAlchemyGeometry(
                dc,
                center,
                radius,
                segmentCount,
                colors,
                surface);
        }
        geometryLayer.Freeze();
        animatedPattern.Children.Add(geometryLayer);
        root.Children.Add(animatedPattern);

        // Layer 3: Dynamic Direct3D Attractor Ribbons & Particle System Layer
        var ribbonParticleLayer = new DrawingGroup();
        root.Children.Add(ribbonParticleLayer);
        return new DrawingImage(root);
    }

    #region Cover Art Pixel Extraction & Caching

    private static readonly uint[] FallbackCoverPixels = [0xFF406090u];
    private static (
        WeakReference<ImageSource>? SourceRef,
        uint[]? Pixels,
        int Width,
        int Height) _extractedPixelsCache;

    internal static uint[] ExtractBitmapPixels(ImageSource? imageSource, out int width, out int height)
    {
        width = 1;
        height = 1;
        if (imageSource is not BitmapSource bitmapSource)
        {
            return FallbackCoverPixels;
        }

        if (_extractedPixelsCache.SourceRef != null &&
            _extractedPixelsCache.SourceRef.TryGetTarget(out var cachedSource) &&
            ReferenceEquals(cachedSource, imageSource) &&
            _extractedPixelsCache.Pixels != null)
        {
            width = _extractedPixelsCache.Width;
            height = _extractedPixelsCache.Height;
            return _extractedPixelsCache.Pixels;
        }

        try
        {
            // 512×512 gives 4× more colour detail than the old 256×256 while
            // still being extracted once per song (no per-frame cost).
            const int TextureSize = 512;
            var resized = new TransformedBitmap(bitmapSource, new ScaleTransform(
                (double)TextureSize / bitmapSource.PixelWidth,
                (double)TextureSize / bitmapSource.PixelHeight));

            int stride = TextureSize * 4;
            var formatConverted = new FormatConvertedBitmap(resized, PixelFormats.Bgra32, null, 0);
            uint[] pixels = new uint[TextureSize * TextureSize];
            formatConverted.CopyPixels(pixels, stride, 0);

            _extractedPixelsCache = (
                new WeakReference<ImageSource>(imageSource),
                pixels,
                TextureSize,
                TextureSize);
            width = TextureSize;
            height = TextureSize;
            return pixels;
        }
        catch
        {
            return FallbackCoverPixels;
        }
    }

    #endregion

    #region Cover Art Julia Fractal Frame Computation

    /// <summary>
    /// Renderiza un fractal caleidoscópico de tipo Julia Set/Mandala animado para la Capa 2 de Alquimia.
    /// Usa muestreo bilineal, pliegue caleidoscópico con multiply+floor y fade radial branch-free.
    /// </summary>
    internal static void RenderCoverArtJuliaFractalFrame(
        WriteableBitmap targetBitmap,
        uint[] coverPixels,
        int artW,
        int artH,
        double time,
        double rotationAngle,
        float bass,
        float mid,
        float treble,
        int segmentCount,
        uint[]? reusablePixelBuffer = null)
    {
        if (coverPixels == null || coverPixels.Length == 0) return;

        int width = targetBitmap.PixelWidth;
        int height = targetBitmap.PixelHeight;
        if (width <= 0 || height <= 0) return;

        int stride = width * 4;
        int requiredLength = width * height;
        uint[] pixels = (reusablePixelBuffer != null && reusablePixelBuffer.Length >= requiredLength)
            ? reusablePixelBuffer
            : new uint[requiredLength];

        ComputeCoverArtJuliaFractalFrame(
            width, height, coverPixels, artW, artH, time, rotationAngle,
            bass, mid, treble, segmentCount, pixels);
        targetBitmap.WritePixels(new Int32Rect(0, 0, width, height), pixels, stride, 0);
    }

    internal static void ComputeCoverArtJuliaFractalFrame(
        int width,
        int height,
        uint[] coverPixels,
        int artW,
        int artH,
        double time,
        double rotationAngle,
        float bass,
        float mid,
        float treble,
        int segmentCount,
        uint[] pixels,
        CancellationToken cancellationToken = default)
    {
        if (coverPixels.Length == 0 || width <= 0 || height <= 0 ||
            pixels.Length < width * height)
        {
            return;
        }

        float timeF = (float)time;
        float wave1 = MathF.Cos(0.50f * timeF + bass * 1.6f);
        float wave2 = MathF.Sin(0.83f * timeF + mid * 2.1f);
        float wave3 = MathF.Cos(1.21f * timeF + treble * 2.6f);

        float cr   = -0.745f + 0.045f * wave1 + (mid   * 0.04f) * wave2;
        float ci   =  0.186f + 0.045f * wave2 + (treble * 0.04f) * wave3;
        float zoom = 1.25f / (1.0f + (bass * 0.23f));
        float aspect = (float)width / height;
        float segmentAngle = (2.0f * MathF.PI) / segmentCount;
        float rotRad  = (float)(-rotationAngle * Math.PI / 180.0);
        float invHalfW = 1.0f / (width  * 0.5f);
        float invHalfH = 1.0f / (height * 0.5f);

        // Distortion capped so kaleidoscope symmetry stays readable at high audio levels
        float distortionStrength = 0.13f + (bass * 0.11f) + (mid * 0.06f);
        float vibrance    = 1.15f + (mid * 0.21f) + (treble * 0.16f);
        float alphaFactor = 0.58f * (0.85f + bass * 0.26f);

        // --- Frame-level constants hoisted out of the inner loop ---
        float invSegmentAngle = 1.0f / segmentAngle;          // multiply+floor replaces float %
        float halfSegCount    = segmentCount * 0.5f;           // V ring modulation
        float spiralBase      = 0.24f * timeF;                 // +10% speed
        float spiralAmp       = 0.10f * (1.0f + mid * 0.53f);  // +5% audio sensitivity
        float uScroll         = timeF * 0.06f;                 // +10% speed

        // Bilinear sampling boundary helpers (computed once per frame)
        int artWm1 = artW - 1;
        int artHm1 = artH - 1;

        System.Threading.Tasks.Parallel.For(0, height, (y, loopState) =>
        {
            if (cancellationToken.IsCancellationRequested)
            {
                loopState.Stop();
                return;
            }

            float ny = (y - height * 0.5f) * invHalfH;
            int rowOffset = y * width;

            for (int x = 0; x < width; x++)
            {
                if ((x & 63) == 0 && cancellationToken.IsCancellationRequested)
                {
                    loopState.Stop();
                    return;
                }

                float nx = (x - width * 0.5f) * invHalfW;

                // 1. Polar coords + kaleidoscope fold
                float radius = MathF.Sqrt(nx * nx + ny * ny);
                float angle  = MathF.Atan2(ny, nx * aspect) + rotRad;

                // Smooth spiral morphing (lower amp & freq → fluid continuous rotation)
                float spiralShift = spiralAmp * MathF.Sin(spiralBase + radius * 1.2f);

                // Segment fold — multiply+floor faster than float % on most CPUs
                float rawFold     = (angle + spiralShift) * invSegmentAngle;
                rawFold          -= MathF.Floor(rawFold);                          // → [0, 1)
                float foldedAngle  = MathF.Abs(rawFold - 0.5f) * segmentAngle;    // → [0, halfSeg]

                // 2. Julia space (mandala geometry)
                float zr0 = radius * MathF.Cos(foldedAngle) * zoom;
                float zi0 = radius * MathF.Sin(foldedAngle) * zoom;

                // 3. One-step Julia perturbation: Z1 = Z0² + C
                float zr1 = zr0 * zr0 - zi0 * zi0 + cr;
                float zi1 = 2.0f * zr0 * zi0 + ci;

                // 4. Controlled blend between Z0 and Z1
                float finalZr = zr0 + distortionStrength * (zr1 - zr0);
                float finalZi = zi0 + distortionStrength * (zi1 - zi0);

                // 5. Polar UV — angle for U (star rays), dist for V (concentric rings)
                float distFractal  = MathF.Sqrt(finalZr * finalZr + finalZi * finalZi);
                float angleFractal = MathF.Atan2(finalZi, finalZr);

                float rawU = MathF.Abs(angleFractal / (MathF.PI * 0.5f)) + uScroll;
                // Bitwise ping-pong: check parity of integer part without division
                int   uInt = (int)rawU;
                float u    = (uInt & 1) == 0 ? rawU - uInt : 1.0f - (rawU - uInt);

                float rawV = distFractal * 0.60f + 0.10f * MathF.Sin(angle * halfSegCount);
                float absV = MathF.Abs(rawV);
                int   vInt = (int)absV;
                float v    = (vInt & 1) == 0 ? absV - vInt : 1.0f - (absV - vInt);

                u = Math.Clamp(u, 0.001f, 0.999f);
                v = Math.Clamp(v, 0.001f, 0.999f);

                // 6. Bilinear 4-tap texture sampling → eliminates nearest-neighbour aliasing
                float fx  = u * artW - 0.5f;
                float fy  = v * artH - 0.5f;
                int   tx0 = Math.Clamp((int)MathF.Floor(fx), 0, artWm1);
                int   ty0 = Math.Clamp((int)MathF.Floor(fy), 0, artHm1);
                int   tx1 = Math.Min(tx0 + 1, artWm1);
                int   ty1 = Math.Min(ty0 + 1, artHm1);
                float wx  = fx - tx0;
                float wy  = fy - ty0;

                uint c00 = coverPixels[ty0 * artW + tx0];
                uint c10 = coverPixels[ty0 * artW + tx1];
                uint c01 = coverPixels[ty1 * artW + tx0];
                uint c11 = coverPixels[ty1 * artW + tx1];

                float mWx = 1.0f - wx, mWy = 1.0f - wy;
                float w00 = mWx * mWy, w10 = wx * mWy, w01 = mWx * wy, w11 = wx * wy;

                float sampA = w00 * ((c00 >> 24) & 0xFF) + w10 * ((c10 >> 24) & 0xFF)
                            + w01 * ((c01 >> 24) & 0xFF) + w11 * ((c11 >> 24) & 0xFF);
                float sampR = w00 * ((c00 >> 16) & 0xFF) + w10 * ((c10 >> 16) & 0xFF)
                            + w01 * ((c01 >> 16) & 0xFF) + w11 * ((c11 >> 16) & 0xFF);
                float sampG = w00 * ((c00 >> 8)  & 0xFF) + w10 * ((c10 >> 8)  & 0xFF)
                            + w01 * ((c01 >> 8)  & 0xFF) + w11 * ((c11 >> 8)  & 0xFF);
                float sampB = w00 * (c00 & 0xFF)          + w10 * (c10 & 0xFF)
                            + w01 * (c01 & 0xFF)          + w11 * (c11 & 0xFF);

                // 7. Branch-free smoothstep radial edge fade (avoids branch mispredictions)
                float tFade   = Math.Clamp((0.95f - radius) / 0.30f, 0.0f, 1.0f);
                float edgeFade = tFade * tFade * (3.0f - 2.0f * tFade);

                // 8. Vibrance boost
                float luminance = 0.299f * sampR + 0.587f * sampG + 0.114f * sampB;
                byte a = (byte)Math.Clamp(sampA * alphaFactor * edgeFade,                          0f, 255f);
                byte r = (byte)Math.Clamp((luminance + (sampR - luminance) * vibrance) * 1.05f,    0f, 255f);
                byte g = (byte)Math.Clamp((luminance + (sampG - luminance) * vibrance) * 1.05f,    0f, 255f);
                byte b = (byte)Math.Clamp((luminance + (sampB - luminance) * vibrance) * 1.05f,    0f, 255f);
                pixels[rowOffset + x] = ((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | b;
            }
        });

    }

    #endregion

    #region Cover Art Julia Fractal Tunnel Computation

    /// <summary>
    /// Renderiza un fractal Caleidoscópico en túnel 3D continuo en movimiento para la Capa 0 de Alquimia.
    /// Utiliza coordenadas log-polares inversas (1 / r), simetría caleidoscópica y perturbación Julia.
    /// </summary>
    internal static void RenderCoverArtJuliaFractalTunnelFrame(
        WriteableBitmap targetBitmap,
        uint[] coverPixels,
        int artW,
        int artH,
        double time,
        double rotationAngle,
        float bass,
        float mid,
        float treble,
        int segmentCount,
        uint[]? reusablePixelBuffer = null)
    {
        if (coverPixels == null || coverPixels.Length == 0) return;

        int width = targetBitmap.PixelWidth;
        int height = targetBitmap.PixelHeight;
        if (width <= 0 || height <= 0) return;

        int stride = width * 4;
        int requiredLength = width * height;
        uint[] pixels = (reusablePixelBuffer != null && reusablePixelBuffer.Length >= requiredLength)
            ? reusablePixelBuffer
            : new uint[requiredLength];

        ComputeCoverArtJuliaFractalTunnelFrame(
            width, height, coverPixels, artW, artH, time, rotationAngle,
            bass, mid, treble, segmentCount, pixels);
        targetBitmap.WritePixels(new Int32Rect(0, 0, width, height), pixels, stride, 0);
    }

    internal static void ComputeCoverArtJuliaFractalTunnelFrame(
        int width,
        int height,
        uint[] coverPixels,
        int artW,
        int artH,
        double time,
        double rotationAngle,
        float bass,
        float mid,
        float treble,
        int segmentCount,
        uint[] pixels,
        CancellationToken cancellationToken = default)
    {
        if (coverPixels.Length == 0 || width <= 0 || height <= 0 ||
            pixels.Length < width * height)
        {
            return;
        }

        float timeF = (float)time;
        // Velocidad de movimiento del túnel modulada por la música (bajos) (+10% base, +5% audio sensitivity)
        float tunnelSpeed = 0.46f + bass * 0.37f;
        float tunnelDepthOffset = timeF * tunnelSpeed;

        // Modulación de parámetros Julia
        float wave1 = MathF.Cos(0.39f * timeF + bass * 1.26f);
        float wave2 = MathF.Sin(0.61f * timeF + mid * 1.58f);
        float cr = -0.735f + 0.012f * wave1;
        float ci = 0.210f + 0.012f * wave2;

        float aspect = (float)width / height;
        float segmentAngle = (2.0f * MathF.PI) / Math.Max(2, segmentCount);
        float rotRad = (float)(rotationAngle * Math.PI / 180.0);
        float invHalfW = 1.0f / (width * 0.5f);
        float invHalfH = 1.0f / (height * 0.5f);

        const float distortionStrength = 0.055f;
        float vibrance = 1.10f + mid * 0.16f;
        float alphaFactor = 0.48f * (0.85f + bass * 0.21f);

        System.Threading.Tasks.Parallel.For(0, height, (y, loopState) =>
        {
            if (cancellationToken.IsCancellationRequested)
            {
                loopState.Stop();
                return;
            }

            float ny = (y - height * 0.5f) * invHalfH;
            int rowOffset = y * width;

            for (int x = 0; x < width; x++)
            {
                if ((x & 63) == 0 && cancellationToken.IsCancellationRequested)
                {
                    loopState.Stop();
                    return;
                }

                float nx = (x - width * 0.5f) * invHalfW;

                float radius = MathF.Sqrt(nx * nx + ny * ny);
                float angle = MathF.Atan2(ny, nx * aspect) + rotRad;

                // Sector caleidoscópico
                float foldedAngle = MathF.Abs((angle % segmentAngle) - (segmentAngle * 0.5f));

                // Efecto Túnel: transformación log-polar inversa (1 / r para profundidad infinita)
                float tunnelDepth = 1.0f / (radius + 0.075f) + tunnelDepthOffset;

                // Perturbación fractal Julia en espacio de túnel
                float zr0 = (tunnelDepth * MathF.Cos(foldedAngle)) * 0.30f;
                float zi0 = (tunnelDepth * MathF.Sin(foldedAngle)) * 0.30f;

                float zr1 = zr0 * zr0 - zi0 * zi0 + cr;
                float zi1 = 2.0f * zr0 * zi0 + ci;

                float finalZr = zr0 + distortionStrength * (zr1 - zr0);
                float finalZi = zi0 + distortionStrength * (zi1 - zi0);

                // Muestreo U/V de textura con simetría en espejo (ping-pong)
                float distFractal = MathF.Sqrt(finalZr * finalZr + finalZi * finalZi);
                float angleFractal = MathF.Atan2(finalZi, finalZr);

                float rawU = MathF.Abs((angleFractal / (MathF.PI * 0.5f)) + (timeF * 0.06f));
                float u = (((int)rawU) % 2 == 0) ? rawU % 1.0f : 1.0f - (rawU % 1.0f);

                float rawV = distFractal * 0.35f - tunnelDepthOffset * 0.45f;
                float absV = MathF.Abs(rawV);
                float v = (((int)absV) % 2 == 0) ? absV % 1.0f : 1.0f - (absV % 1.0f);

                u = Math.Clamp(u, 0.001f, 0.999f);
                v = Math.Clamp(v, 0.001f, 0.999f);

                int texX = (int)(u * artW);
                int texY = (int)(v * artH);
                int texIdx = Math.Clamp(texY * artW + texX, 0, coverPixels.Length - 1);

                uint sampledColor = coverPixels[texIdx];

                // Suavizado de bordes exteriores y núcleo central del túnel
                float edgeFade = 1.0f;
                if (radius > 0.60f)
                {
                    float tFade = Math.Clamp((0.95f - radius) / (0.95f - 0.60f), 0.0f, 1.0f);
                    edgeFade = tFade * tFade * (3.0f - 2.0f * tFade);
                }

                float centerFade = Math.Clamp(radius / 0.08f, 0.25f, 1.0f);

                byte origA = (byte)((sampledColor >> 24) & 0xFF);
                byte origR = (byte)((sampledColor >> 16) & 0xFF);
                byte origG = (byte)((sampledColor >> 8) & 0xFF);
                byte origB = (byte)(sampledColor & 0xFF);

                float luminance = 0.299f * origR + 0.587f * origG + 0.114f * origB;
                byte r = (byte)Math.Clamp(luminance + (origR - luminance) * vibrance, 0f, 255f);
                byte g = (byte)Math.Clamp(luminance + (origG - luminance) * vibrance, 0f, 255f);
                byte b = (byte)Math.Clamp(luminance + (origB - luminance) * vibrance, 0f, 255f);

                byte a = (byte)(origA * alphaFactor * edgeFade * centerFade);
                pixels[rowOffset + x] = ((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | b;
            }
        });

    }

    #endregion

    #region Alchemy Mandala Vector Geometry

    private static void DrawAlchemyGeometry(
        DrawingContext dc,
        Point center,
        double radius,
        int segmentCount,
        BackdropColors colors,
        MediaBackdropSurface surface)
    {
        double segmentAngle = 360.0 / segmentCount;
        double minimumDimension = Math.Min(
            Math.Max(1, center.X * 2),
            Math.Max(1, center.Y * 2));
        double rayThickness = Math.Max(
            surface == MediaBackdropSurface.Taskbar ? 0.6 : 0.8,
            minimumDimension / 420.0);
        double ringThickness = Math.Max(0.5, rayThickness * 0.7);

        // Draw main and interstitial fractal rays (50% reduced intensity)
        for (int index = 0; index < segmentCount; index++)
        {
            double mainAngle = -90 + (index * segmentAngle);
            Color startColor = (index & 1) == 0 ? colors.Accent : colors.Secondary;
            Color endColor = (index & 1) == 0 ? colors.Secondary : colors.Accent;

            var rayBrush = new LinearGradientBrush(
                WithAlpha(startColor, 119),
                WithAlpha(endColor, 17),
                mainAngle);
            rayBrush.Freeze();
            var rayPen = new Pen(rayBrush, rayThickness);
            rayPen.Freeze();

            dc.DrawLine(
                rayPen,
                center,
                PointOnCircle(center, radius * 0.96, mainAngle));

            // Interstitial secondary ray for fractal lattice density
            double halfAngle = mainAngle + (segmentAngle * 0.5);
            var subRayBrush = new LinearGradientBrush(
                WithAlpha(colors.Primary, 70),
                WithAlpha(colors.Accent, 9),
                halfAngle);
            subRayBrush.Freeze();
            var subRayPen = new Pen(subRayBrush, rayThickness * 0.65);
            subRayPen.Freeze();

            dc.DrawLine(
                subRayPen,
                PointOnCircle(center, radius * 0.15, halfAngle),
                PointOnCircle(center, radius * 0.88, halfAngle));
        }

        // Draw multi-layered fractal rings and star mandalas (50% reduced intensity)
        double[] ringScales = [0.18, 0.34, 0.56, 0.82];
        for (int ringIndex = 0; ringIndex < ringScales.Length; ringIndex++)
        {
            Color color = (ringIndex & 1) == 0 ? colors.Secondary : colors.Accent;
            var ringBrush = new SolidColorBrush(WithAlpha(
                color,
                (byte)(95 - (ringIndex * 14))));
            ringBrush.Freeze();
            var ringPen = new Pen(ringBrush, ringThickness);
            ringPen.Freeze();

            bool isStarRing = (ringIndex & 1) == 0;
            var polygon = new StreamGeometry();
            using (StreamGeometryContext context = polygon.Open())
            {
                int pointCount = isStarRing ? segmentCount * 2 : segmentCount;
                double stepAngle = 360.0 / pointCount;

                for (int index = 0; index < pointCount; index++)
                {
                    double angularOffset = (ringIndex & 1) == 0 ? 0 : segmentAngle * 0.5;
                    double currentRadius = radius * ringScales[ringIndex];

                    if (isStarRing && (index & 1) == 1)
                    {
                        currentRadius *= 0.68; // Inner star vertex radius
                    }

                    Point point = PointOnCircle(
                        center,
                        currentRadius,
                        -90 + angularOffset + (index * stepAngle));

                    if (index == 0)
                    {
                        context.BeginFigure(
                            point,
                            isFilled: false,
                            isClosed: true);
                    }
                    else
                    {
                        context.LineTo(
                            point,
                            isStroked: true,
                            isSmoothJoin: false);
                    }
                }
            }
            polygon.Freeze();
            dc.DrawGeometry(null, ringPen, polygon);
        }

        DrawRadialGlow(
            dc,
            center,
            minimumDimension * 0.12,
            minimumDimension * 0.12,
            colors.Accent,
            105,
            36);

        var coreBrush = new SolidColorBrush(WithAlpha(colors.Secondary, 115));
        coreBrush.Freeze();
        dc.DrawEllipse(
            coreBrush,
            null,
            center,
            Math.Max(2, minimumDimension * 0.012),
            Math.Max(2, minimumDimension * 0.012));
    }

    #endregion

    #region Geometry & Drawing Math Helpers

    private static Point PointOnCircle(
        Point center,
        double radius,
        double angleDegrees)
    {
        double angleRadians = angleDegrees * Math.PI / 180.0;
        return new Point(
            center.X + (Math.Cos(angleRadians) * radius),
            center.Y + (Math.Sin(angleRadians) * radius));
    }

    private static void DrawBackdropBase(
        DrawingContext dc,
        ImageSource? imageSource,
        BackdropColors colors,
        MediaBackdropSurface surface,
        int width,
        int height,
        int optionIndex)
    {
        var theme = Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme();
        var baseColor = theme == Wpf.Ui.Appearance.ApplicationTheme.Dark
            ? Color.FromRgb(42, 44, 56)
            : Color.FromRgb(238, 238, 244);

        var baseBrush = new SolidColorBrush(baseColor);
        baseBrush.Freeze();
        dc.DrawRectangle(baseBrush, null, new Rect(0, 0, width, height));

        if (imageSource != null)
        {
            DrawArtworkComposition(
                dc,
                imageSource,
                surface,
                new Rect(0, 0, width, height),
                ResolveArtworkComposition(optionIndex, surface));
        }

        var tint = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1)
        };
        tint.GradientStops.Add(new GradientStop(WithAlpha(colors.Primary, theme == Wpf.Ui.Appearance.ApplicationTheme.Dark ? (byte)80 : (byte)54), 0.0));
        tint.GradientStops.Add(new GradientStop(WithAlpha(colors.Secondary, theme == Wpf.Ui.Appearance.ApplicationTheme.Dark ? (byte)62 : (byte)42), 0.52));
        tint.GradientStops.Add(new GradientStop(WithAlpha(colors.Accent, theme == Wpf.Ui.Appearance.ApplicationTheme.Dark ? (byte)48 : (byte)34), 1.0));
        tint.Freeze();

        dc.DrawRectangle(tint, null, new Rect(0, 0, width, height));
    }

    private static void DrawRadialGlow(DrawingContext dc, Point center, double radiusX, double radiusY, Color color, byte centerAlpha, byte midAlpha)
    {
        var brush = new RadialGradientBrush
        {
            Center = new Point(0.5, 0.5),
            GradientOrigin = new Point(0.5, 0.5),
            RadiusX = 0.5,
            RadiusY = 0.5
        };
        brush.GradientStops.Add(new GradientStop(WithAlpha(color, centerAlpha), 0.0));
        brush.GradientStops.Add(new GradientStop(WithAlpha(color, midAlpha), 0.58));
        brush.GradientStops.Add(new GradientStop(WithAlpha(color, 0), 1.0));
        brush.Freeze();

        dc.DrawEllipse(brush, null, center, radiusX, radiusY);
    }

    private static ImageSource RenderVisual(DrawingVisual drawingVisual, int width, int height)
    {
        RenderOptions.SetBitmapScalingMode(drawingVisual, BitmapScalingMode.HighQuality);
        RenderOptions.SetEdgeMode(drawingVisual, EdgeMode.Unspecified);
        RenderOptions.SetClearTypeHint(drawingVisual, ClearTypeHint.Enabled);
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(drawingVisual);
        bitmap.Freeze();
        return bitmap;
    }

    private static (int Width, int Height) ResolveRenderSize(MediaBackdropSurface surface, double targetWidth, double targetHeight)
    {
        int fallbackWidth = surface == MediaBackdropSurface.Taskbar ? TaskbarRenderWidth : RenderWidth;
        int fallbackHeight = surface == MediaBackdropSurface.Taskbar ? TaskbarRenderHeight : RenderHeight;

        if (targetWidth <= 0 || targetHeight <= 0 || double.IsNaN(targetWidth) || double.IsNaN(targetHeight))
        {
            return (fallbackWidth, fallbackHeight);
        }

        int width = Math.Clamp((int)Math.Ceiling(targetWidth), 16, 4096);
        int height = Math.Clamp((int)Math.Ceiling(targetHeight), 16, 4096);

        // Home uses a generated bitmap at its exact final dimensions.  This
        // leaves the centered crop to the internal artwork brush and avoids a
        // second UniformToFill crop by the Image control after a narrow resize.
        return surface == MediaBackdropSurface.Home
            ? (width, height)
            : (QuantizeSize(width), QuantizeSize(height));
    }

    private static int QuantizeSize(int value)
        => Math.Max(16, (int)Math.Ceiling(value / 16.0) * 16);

    private static Dictionary<int, (double Weight, double R, double G, double B)> CollectSwatches(
        byte[] pixels,
        int width,
        int height,
        double centerX,
        double centerY,
        double maxDistance,
        int stepX,
        int stepY,
        bool flexible)
    {
        var swatches = new Dictionary<int, (double Weight, double R, double G, double B)>();

        for (int y = 0; y < height; y += stepY)
        {
            for (int x = 0; x < width; x += stepX)
            {
                int pixelIndex = ((y * width) + x) * 4;
                if (pixelIndex + 3 >= pixels.Length)
                {
                    continue;
                }
                byte b = pixels[pixelIndex];
                byte g = pixels[pixelIndex + 1];
                byte r = pixels[pixelIndex + 2];
                byte a = pixels[pixelIndex + 3];
                if (a < 150)
                {
                    continue;
                }

                var metrics = AnalyzeColor(r, g, b);
                if (flexible)
                {
                    if (metrics.Lightness < 0.015 || metrics.Lightness > 0.99)
                    {
                        continue;
                    }
                }
                else
                {
                    if (metrics.Chroma < 0.06 || metrics.Lightness < 0.06 || metrics.Lightness > 0.96)
                    {
                        continue;
                    }
                }

                int key = Quantize(r, 48) << 16 | Quantize(g, 48) << 8 | Quantize(b, 48);
                double distance = Math.Sqrt(Math.Pow(x - centerX, 2) + Math.Pow(y - centerY, 2));
                double centerWeight = 1.0 - (distance / Math.Max(1.0, maxDistance));
                double weight = 0.55 + (metrics.Chroma * 2.2) + (centerWeight * 0.65);

                if (!swatches.TryGetValue(key, out var existing))
                {
                    existing = default;
                }

                swatches[key] = (
                    existing.Weight + weight,
                    existing.R + (r * weight),
                    existing.G + (g * weight),
                    existing.B + (b * weight));
            }
        }

        return swatches;
    }

    #endregion

    #endregion

    #region Color Extraction & Palette Analysis

    private static (WeakReference<ImageSource>? SourceRef, BackdropColors Colors) _extractedColorsCache;

    internal static BackdropColors ExtractBackdropColors(ImageSource? imageSource)
    {
        if (imageSource is not BitmapSource bitmapSource)
        {
            return GetFallbackColors();
        }

        if (_extractedColorsCache.SourceRef != null &&
            _extractedColorsCache.SourceRef.TryGetTarget(out var cachedSource) &&
            ReferenceEquals(cachedSource, imageSource))
        {
            return _extractedColorsCache.Colors;
        }

        byte[]? rentedPixels = null;
        try
        {
            BitmapSource finalSource = bitmapSource;
            if (bitmapSource.PixelWidth > 64 || bitmapSource.PixelHeight > 64)
            {
                double scaleX = 64.0 / bitmapSource.PixelWidth;
                double scaleY = 64.0 / bitmapSource.PixelHeight;
                var scaleTransform = new ScaleTransform(scaleX, scaleY);
                scaleTransform.Freeze();
                var transformed = new TransformedBitmap(bitmapSource, scaleTransform);
                transformed.Freeze();
                finalSource = transformed;
            }

            var formattedBitmap = new FormatConvertedBitmap();
            formattedBitmap.BeginInit();
            formattedBitmap.Source = finalSource;
            formattedBitmap.DestinationFormat = PixelFormats.Bgra32;
            formattedBitmap.EndInit();

            int width = formattedBitmap.PixelWidth;
            int height = formattedBitmap.PixelHeight;
            int stride = width * 4;
            int pixelLength = Math.Max(0, height * stride);
            byte[] pixels = rentedPixels = ArrayPool<byte>.Shared.Rent(pixelLength);
            formattedBitmap.CopyPixels(pixels, stride, 0);

            int stepX = Math.Max(1, width / 56);
            int stepY = Math.Max(1, height / 56);
            double centerX = Math.Max(1, (width - 1) / 2.0);
            double centerY = Math.Max(1, (height - 1) / 2.0);
            double maxDistance = Math.Sqrt((centerX * centerX) + (centerY * centerY));

            // Primera pasada: Estricta
            var swatches = CollectSwatches(pixels, width, height, centerX, centerY, maxDistance, stepX, stepY, flexible: false);

            var colors = swatches.Values
                .Where(s => s.Weight > 0)
                .OrderByDescending(s => s.Weight)
                .Take(5)
                .Select(s => NormalizeBackdropColor(Color.FromRgb(
                    (byte)Math.Clamp(s.R / s.Weight, 0, 255),
                    (byte)Math.Clamp(s.G / s.Weight, 0, 255),
                    (byte)Math.Clamp(s.B / s.Weight, 0, 255))))
                .ToList();

            // Segunda pasada: Flexible (si no hay colores válidos)
            if (colors.Count == 0)
            {
                swatches = CollectSwatches(pixels, width, height, centerX, centerY, maxDistance, stepX, stepY, flexible: true);
                colors = swatches.Values
                    .Where(s => s.Weight > 0)
                    .OrderByDescending(s => s.Weight)
                    .Take(5)
                    .Select(s => NormalizeBackdropColor(Color.FromRgb(
                        (byte)Math.Clamp(s.R / s.Weight, 0, 255),
                        (byte)Math.Clamp(s.G / s.Weight, 0, 255),
                        (byte)Math.Clamp(s.B / s.Weight, 0, 255))))
                    .ToList();
            }

            if (colors.Count == 0)
            {
                return GetFallbackColors();
            }

            var primary = colors[0];
            var primaryMetrics = AnalyzeColor(primary.R, primary.G, primary.B);
            bool isMonochromatic = primaryMetrics.Chroma < 0.06;

            var secondary = colors.Skip(1).OrderByDescending(c => ColorDistance(primary, c)).FirstOrDefault();
            if (secondary == default)
            {
                secondary = isMonochromatic
                    ? ScaleColor(primary, primaryMetrics.Lightness > 0.5 ? 0.75 : 1.3, (byte)(primaryMetrics.Lightness > 0.5 ? 0 : 10))
                    : ShiftHue(primary, 42);
            }

            var accent = colors.Skip(1).OrderByDescending(c => ColorDistance(secondary, c)).FirstOrDefault();
            if (accent == default)
            {
                accent = isMonochromatic
                    ? ScaleColor(primary, primaryMetrics.Lightness > 0.5 ? 0.5 : 1.6, (byte)(primaryMetrics.Lightness > 0.5 ? 0 : 20))
                    : ShiftHue(primary, -34);
            }

            var resultColors = new BackdropColors(primary, secondary, accent);
            _extractedColorsCache = (new WeakReference<ImageSource>(imageSource), resultColors);
            return resultColors;
        }
        catch
        {
            return GetFallbackColors();
        }
        finally
        {
            if (rentedPixels != null)
            {
                ArrayPool<byte>.Shared.Return(rentedPixels);
            }
        }
    }

    private static (double Chroma, double Lightness) AnalyzeColor(byte r, byte g, byte b)
    {
        double rn = r / 255.0;
        double gn = g / 255.0;
        double bn = b / 255.0;
        double max = Math.Max(rn, Math.Max(gn, bn));
        double min = Math.Min(rn, Math.Min(gn, bn));
        return (max - min, (max + min) / 2.0);
    }

    private static int Quantize(byte value, int bucketSize)
        => Math.Min(255, (value / bucketSize) * bucketSize);

    private static Color NormalizeBackdropColor(Color color)
    {
        var theme = Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme();
        return theme == Wpf.Ui.Appearance.ApplicationTheme.Dark
            ? ScaleColor(color, 1.16, 18)
            : ScaleColor(color, 0.82, 0);
    }

    private static Color ScaleColor(Color color, double multiplier, byte lift)
        => Color.FromRgb(
            (byte)Math.Clamp((color.R * multiplier) + lift, 0, 255),
            (byte)Math.Clamp((color.G * multiplier) + lift, 0, 255),
            (byte)Math.Clamp((color.B * multiplier) + lift, 0, 255));

    private static Color WithAlpha(Color color, byte alpha)
        => Color.FromArgb(alpha, color.R, color.G, color.B);

    private static double ColorDistance(Color a, Color b)
        => Math.Sqrt(Math.Pow(a.R - b.R, 2) + Math.Pow(a.G - b.G, 2) + Math.Pow(a.B - b.B, 2));

    private static Color ShiftHue(Color color, double degrees)
    {
        double hue = (GetHue(color) + degrees + 360) % 360;
        double saturation = Math.Max(0.45, GetHslSaturation(color));
        double lightness = Math.Clamp(GetHslLightness(color), 0.34, 0.74);
        return FromHsl(hue, saturation, lightness);
    }

    private static double GetHue(Color color)
    {
        double r = color.R / 255.0;
        double g = color.G / 255.0;
        double b = color.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double delta = max - min;

        if (delta == 0)
        {
            return 0;
        }

        double hue = max switch
        {
            var v when v == r => 60 * (((g - b) / delta) % 6),
            var v when v == g => 60 * (((b - r) / delta) + 2),
            _ => 60 * (((r - g) / delta) + 4)
        };

        return hue < 0 ? hue + 360 : hue;
    }

    private static double GetHslSaturation(Color color)
    {
        double r = color.R / 255.0;
        double g = color.G / 255.0;
        double b = color.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double lightness = (max + min) / 2.0;
        double delta = max - min;

        return delta == 0
            ? 0
            : delta / (1 - Math.Abs((2 * lightness) - 1));
    }

    private static double GetHslLightness(Color color)
    {
        double r = color.R / 255.0;
        double g = color.G / 255.0;
        double b = color.B / 255.0;
        return (Math.Max(r, Math.Max(g, b)) + Math.Min(r, Math.Min(g, b))) / 2.0;
    }

    private static Color FromHsl(double hue, double saturation, double lightness)
    {
        double chroma = (1 - Math.Abs((2 * lightness) - 1)) * saturation;
        double h = hue / 60.0;
        double x = chroma * (1 - Math.Abs((h % 2) - 1));
        (double r1, double g1, double b1) = h switch
        {
            >= 0 and < 1 => (chroma, x, 0d),
            >= 1 and < 2 => (x, chroma, 0d),
            >= 2 and < 3 => (0d, chroma, x),
            >= 3 and < 4 => (0d, x, chroma),
            >= 4 and < 5 => (x, 0d, chroma),
            _ => (chroma, 0d, x)
        };
        double m = lightness - (chroma / 2);
        return Color.FromRgb(
            (byte)Math.Clamp((r1 + m) * 255, 0, 255),
            (byte)Math.Clamp((g1 + m) * 255, 0, 255),
            (byte)Math.Clamp((b1 + m) * 255, 0, 255));
    }

    private static BackdropColors GetFallbackColors()
    {
        var theme = Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme();
        return theme == Wpf.Ui.Appearance.ApplicationTheme.Dark
            ? new BackdropColors(Color.FromRgb(70, 122, 190), Color.FromRgb(154, 76, 190), Color.FromRgb(48, 170, 158))
            : new BackdropColors(Color.FromRgb(70, 116, 176), Color.FromRgb(132, 80, 172), Color.FromRgb(50, 145, 140));
    }

    private static void SetBlurRadius(Image target, double blurRadius)
    {
        if (target.Effect is BlurEffect blurEffect)
        {
            blurEffect.Radius = blurRadius;
        }
        else
        {
            target.Effect = new BlurEffect { Radius = blurRadius };
        }
    }

    private static Brush? GetOpacityMask(
        MediaBackdropMaskKind maskKind,
        MediaBackdropSurface surface,
        double targetWidth = 0,
        double targetHeight = 0)
    {
        if (surface == MediaBackdropSurface.Taskbar ||
            maskKind == MediaBackdropMaskKind.None)
        {
            return null;
        }

        return maskKind switch
        {
            MediaBackdropMaskKind.CoverGlow => surface == MediaBackdropSurface.Home
                ? PageBackdropPositionService.CreateResponsiveHomePageOpacityMask(targetWidth)
                : CoverGlowFlyoutOpacityMask,
            MediaBackdropMaskKind.RisingGlow => RisingGlowOpacityMask,
            _ => throw new ArgumentOutOfRangeException(nameof(maskKind))
        };
    }

    private static void DrawArtworkComposition(
        DrawingContext dc,
        ImageSource source,
        MediaBackdropSurface surface,
        Rect targetRect,
        BackdropArtworkComposition composition)
    {
        if (composition.FillOpacity > 0)
        {
            ImageBrush fillBrush = surface == MediaBackdropSurface.Taskbar
                ? CreateImageBrush(source, Stretch.UniformToFill)
                : PageBackdropPositionService.CreateCenteredFillBrush(source);
            dc.PushOpacity(composition.FillOpacity);
            dc.DrawRectangle(fillBrush, null, targetRect);
            dc.Pop();
        }

        if (composition.ContainedOpacity <= 0 || composition.ContainedScale <= 0)
        {
            return;
        }

        (double sourceWidth, double sourceHeight) = ResolveImageDimensions(source);
        Rect artworkRect = PageBackdropPositionService.CalculateCenteredArtworkRect(
            sourceWidth,
            sourceHeight,
            targetRect,
            composition.ContainedScale);
        if (artworkRect.IsEmpty)
        {
            return;
        }

        dc.PushOpacity(composition.ContainedOpacity);
        dc.DrawImage(source, artworkRect);
        dc.Pop();
    }

    private static (double Width, double Height) ResolveImageDimensions(ImageSource source)
    {
        if (source is BitmapSource bitmap && bitmap.PixelWidth > 0 && bitmap.PixelHeight > 0)
        {
            return (bitmap.PixelWidth, bitmap.PixelHeight);
        }

        double width = double.IsFinite(source.Width) && source.Width > 0 ? source.Width : 1;
        double height = double.IsFinite(source.Height) && source.Height > 0 ? source.Height : 1;
        return (width, height);
    }

    #endregion

    #region Opacity Mask Builders

    private static Brush BuildCoverGlowFlyoutOpacityMask()
    {
        var mask = new RadialGradientBrush
        {
            Center = new Point(0.28, 0.54),
            GradientOrigin = new Point(0.28, 0.54),
            RadiusX = 0.72,
            RadiusY = 0.82,
            GradientStops =
            {
                new GradientStop(Colors.White, 0),
                new GradientStop(Color.FromArgb(220, 255, 255, 255), 0.48),
                new GradientStop(Color.FromArgb(0, 255, 255, 255), 1)
            }
        };
        mask.Freeze();
        return mask;
    }

    private static Brush BuildRisingGlowOpacityMask()
    {
        var mask = new LinearGradientBrush
        {
            StartPoint = new Point(0.5, 1),
            EndPoint = new Point(0.5, 0),
            GradientStops =
            {
                new GradientStop(Colors.White, 0),
                new GradientStop(Color.FromArgb(210, 255, 255, 255), 0.42),
                new GradientStop(Color.FromArgb(35, 255, 255, 255), 0.82),
                new GradientStop(Color.FromArgb(0, 255, 255, 255), 1)
            }
        };
        mask.Freeze();
        return mask;
    }

    #endregion

    #region Fallback Image & Color Utilities

    public static Brush GetFallbackBrush()
    {
        var theme = Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme();
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1)
        };

        if (theme == Wpf.Ui.Appearance.ApplicationTheme.Dark)
        {
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(30, 30, 35), 0.0));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(15, 15, 18), 1.0));
        }
        else
        {
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(240, 240, 245), 0.0));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(220, 220, 225), 1.0));
        }

        brush.Freeze();
        return brush;
    }

    public static ImageSource? GetFallbackImageSource()
    {
        try
        {
            var theme = Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme();
            if (FallbackImageCache.TryGetValue(theme, out var cached))
            {
                return cached;
            }

            var brush = GetFallbackBrush();
            var drawingVisual = new DrawingVisual();
            using (var drawingContext = drawingVisual.RenderOpen())
            {
                drawingContext.DrawRectangle(brush, null, new Rect(0, 0, 400, 400));
            }

            var renderTargetBitmap = new RenderTargetBitmap(
                400, 400, 96, 96, PixelFormats.Pbgra32);
            renderTargetBitmap.Render(drawingVisual);
            renderTargetBitmap.Freeze();

            FallbackImageCache[theme] = renderTargetBitmap;
            return renderTargetBitmap;
        }
        catch
        {
            return null;
        }
    }

    #endregion
}

#region Supporting Services

public sealed class AcrylicSupportService : FluentFlyoutWPF.Contracts.IAcrylicSupportService
{
    public bool IsSupported => FluentFlyoutWPF.Helpers.Native.WindowBlurHelper.IsAcrylicSupported;
    public string? FailureMessage => FluentFlyoutWPF.Helpers.Native.WindowBlurHelper.LastAcrylicFailureMessage;

    public event EventHandler? SupportChanged
    {
        add => FluentFlyoutWPF.Helpers.Native.WindowBlurHelper.AcrylicSupportChanged += value;
        remove => FluentFlyoutWPF.Helpers.Native.WindowBlurHelper.AcrylicSupportChanged -= value;
    }
}

#endregion

