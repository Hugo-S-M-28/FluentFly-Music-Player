using System;
using System.Buffers;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using FluentFlyoutWPF.Helpers.Utils;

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

public readonly record struct MediaForegroundCoverPreset(
    bool IsVisible,
    double Opacity,
    double Scale);

#endregion

public static class MediaBackdropStyleService
{
    #region Style Definitions & Presets

    private const int RenderWidth = 720;
    private const int RenderHeight = 420;
    private const int MaxBackdropRenderWidth = 1920;
    private const int MaxBackdropRenderHeight = 1080;
    private const int TaskbarRenderWidth = 360;
    private const int TaskbarRenderHeight = 120;
    private const double MinimumTaskbarOpacity = 0.70;
    private const double MaximumTaskbarOpacity = 0.82;
    private const double MaximumTaskbarBlurRadius = 12;

    internal const int ProcessedSourceCacheCapacity = 6;
    private static readonly object ProcessedSourceCacheGate = new();
    private static readonly List<ProcessedSourceCacheEntry> ProcessedSourceCache = [];
    private static readonly Dictionary<Wpf.Ui.Appearance.ApplicationTheme, ImageSource> FallbackImageCache = [];
    private static readonly Brush CoverGlowFlyoutOpacityMask = BuildCoverGlowFlyoutOpacityMask();
    private static readonly Brush RisingGlowOpacityMask = BuildRisingGlowOpacityMask(false);
    private static readonly Brush RisingGlowLightHomeOpacityMask = BuildRisingGlowOpacityMask(true);

    private readonly record struct ProcessedSourceCacheKey(
        int PresetId,
        MediaBackdropSurface Surface,
        int Width,
        int Height);

    private sealed class ProcessedSourceCacheEntry
    {
        public required WeakReference<ImageSource> Artwork { get; init; }
        public required WeakReference<ImageSource> ProcessedSource { get; init; }
        public required ProcessedSourceCacheKey Key { get; init; }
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

        var theme = Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme();
        bool isLightHome = theme == Wpf.Ui.Appearance.ApplicationTheme.Light && surface == MediaBackdropSurface.Home;

        double opacity = surface switch
        {
            MediaBackdropSurface.Home => isLightHome ? 0.95 : definition.HomeOpacity,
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

    public static MediaForegroundCoverPreset ResolveForegroundCoverPreset(
        int optionIndex,
        MediaBackdropSurface surface)
    {
        if (surface == MediaBackdropSurface.Taskbar)
        {
            return new MediaForegroundCoverPreset(false, 0.0, 0.0);
        }

        return (optionIndex, surface) switch
        {
            (1, MediaBackdropSurface.Home) => new MediaForegroundCoverPreset(true, 0.88, 0.82),
            (1, MediaBackdropSurface.Flyout) => new MediaForegroundCoverPreset(true, 0.85, 0.78),
            (2, MediaBackdropSurface.Home) => new MediaForegroundCoverPreset(true, 0.88, 0.82),
            (2, MediaBackdropSurface.Flyout) => new MediaForegroundCoverPreset(true, 0.85, 0.78),
            (3, MediaBackdropSurface.Home) => new MediaForegroundCoverPreset(true, 0.88, 0.82),
            (3, MediaBackdropSurface.Flyout) => new MediaForegroundCoverPreset(true, 0.85, 0.78),
            _ => new MediaForegroundCoverPreset(false, 0.0, 1.0)
        };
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

        if (imageSource == null || (imageSource is BitmapImage bi && bi.IsDownloading))
        {
            return GetFallbackImageSource();
        }

        var (width, height) = ResolveRenderSize(surface, targetWidth, targetHeight);
        var cacheKey = new ProcessedSourceCacheKey(
            definition.Id,
            surface,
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
            4 => AlchemyBackdropRenderer.CreateAlchemyFractalImageSource(imageSource, surface, width, height),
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
            (1, MediaBackdropSurface.Home) => new BackdropArtworkComposition(0.40, 0.85, 0.82),
            (1, _) => new BackdropArtworkComposition(0.36, 0.40, 0.78),
            (2, MediaBackdropSurface.Home) => new BackdropArtworkComposition(0.42, 0.85, 0.82),
            (2, _) => new BackdropArtworkComposition(0.36, 0.36, 0.78),
            (3, MediaBackdropSurface.Home) => new BackdropArtworkComposition(0.55, 0.85, 0.82),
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
                var entry = ProcessedSourceCache[index];
                if (!entry.Artwork.TryGetTarget(out var cachedArtwork) ||
                    !entry.ProcessedSource.TryGetTarget(out var cachedProcessedSource))
                {
                    ProcessedSourceCache.RemoveAt(index);
                    continue;
                }

                if (ReferenceEquals(cachedArtwork, artwork) && entry.Key == key)
                {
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
                var entry = ProcessedSourceCache[index];
                if (!entry.Artwork.TryGetTarget(out var cachedArtwork) ||
                    !entry.ProcessedSource.TryGetTarget(out _) ||
                    (ReferenceEquals(cachedArtwork, artwork) && entry.Key.Surface == key.Surface))
                {
                    ProcessedSourceCache.RemoveAt(index);
                }
            }

            if (ProcessedSourceCache.Count >= ProcessedSourceCacheCapacity)
            {
                ProcessedSourceCache.RemoveAt(0);
            }

            ProcessedSourceCache.Add(new ProcessedSourceCacheEntry
            {
                Artwork = new WeakReference<ImageSource>(artwork),
                ProcessedSource = new WeakReference<ImageSource>(processedSource),
                Key = key
            });
        }
    }

    private static void RemoveProcessedSources(ImageSource? artwork)
    {
        lock (ProcessedSourceCacheGate)
        {
            for (int index = ProcessedSourceCache.Count - 1; index >= 0; index--)
            {
                var entry = ProcessedSourceCache[index];
                if (!entry.Artwork.TryGetTarget(out var cachedArtwork) ||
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

        if (optionIndex != 4 || target.RenderTransform is not TransformGroup)
        {
            if (target.RenderTransform is ScaleTransform reusableScale && !reusableScale.IsFrozen)
            {
                reusableScale.ScaleX = preset.Scale;
                reusableScale.ScaleY = preset.Scale;
            }
            else
            {
                target.RenderTransform = new ScaleTransform(preset.Scale, preset.Scale);
            }
        }

        SetBlurRadius(
            target,
            ResolveEffectiveBlurRadius(
                optionIndex,
                surface,
                additionalBlurRadius));
    }

    public static void ApplyForegroundCoverPresetToImageStyle(
        Image? target,
        int optionIndex,
        MediaBackdropSurface surface)
    {
        if (target == null)
        {
            return;
        }

        var preset = ResolveForegroundCoverPreset(optionIndex, surface);
        if (!preset.IsVisible || preset.Opacity <= 0)
        {
            target.Visibility = Visibility.Collapsed;
            target.Opacity = 0.0;
            target.Source = null;
            target.OpacityMask = null;
            target.Effect = null;
            target.RenderTransform = Transform.Identity;
            return;
        }

        target.Visibility = Visibility.Visible;
        target.Opacity = preset.Opacity;
        target.OpacityMask = null;
        target.Effect = null;
        target.Stretch = Stretch.Uniform;
        target.HorizontalAlignment = HorizontalAlignment.Center;
        target.VerticalAlignment = VerticalAlignment.Center;
        target.RenderTransformOrigin = new Point(0.5, 0.5);

        if (target.RenderTransform is ScaleTransform reusableScale && !reusableScale.IsFrozen)
        {
            reusableScale.ScaleX = preset.Scale;
            reusableScale.ScaleY = preset.Scale;
        }
        else
        {
            target.RenderTransform = new ScaleTransform(preset.Scale, preset.Scale);
        }

        RenderOptions.SetBitmapScalingMode(target, BitmapScalingMode.HighQuality);
        RenderOptions.SetEdgeMode(target, EdgeMode.Unspecified);
        target.SnapsToDevicePixels = true;
        target.UseLayoutRounding = true;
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

        if (surface == MediaBackdropSurface.Taskbar)
        {
            return Math.Min(MaximumTaskbarBlurRadius, effectiveRadius);
        }

        if (surface == MediaBackdropSurface.Home && optionIndex is 1 or 2 or 3)
        {
            // Punto intermedio para la carátula central en Home: desenfoque moderado (6.5px)
            // en lugar del desenfoque global excesivo (16px), haciendo la carátula reconocible y nítida.
            return 6.5 + Math.Max(0, additionalBlurRadius);
        }

        return effectiveRadius;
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
            // 1. Base sólida oscura con tinte ambiental armónico
            DrawBackdropBase(dc, colors, width, height);

            if (imageSource != null)
            {
                // 2. Capa 2: Iluminación de Segunda Carátula proyectada como HALO RADIAL
                var composition = ResolveArtworkComposition(1, surface);
                var radialMask = new RadialGradientBrush
                {
                    Center = normCenter,
                    GradientOrigin = normCenter,
                    RadiusX = isCompactHome ? 0.76 : 0.68,
                    RadiusY = 0.65
                };
                radialMask.GradientStops.Add(new GradientStop(Color.FromArgb(235, 255, 255, 255), 0.0));
                radialMask.GradientStops.Add(new GradientStop(Color.FromArgb(160, 255, 255, 255), 0.42));
                radialMask.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0));
                radialMask.Freeze();

                dc.PushOpacityMask(radialMask);
                dc.PushOpacity(composition.FillOpacity);
                ImageBrush fillBrush = surface == MediaBackdropSurface.Taskbar
                    ? CreateImageBrush(imageSource, Stretch.UniformToFill)
                    : PageBackdropPositionService.CreateCenteredFillBrush(imageSource);
                dc.DrawRectangle(fillBrush, null, new Rect(0, 0, width, height));
                dc.Pop();
                dc.Pop();
            }

            // 3. Resplandores cromáticos radiales
            DrawRadialGlow(dc, center, width * (isCompactHome ? 0.92 : 0.86), height * 0.76, colors.Primary, 195, 110);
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

            // 4. Capa 1: Carátula central nítida con sombra ambiental suave
            DrawCenteredCoverArt(dc, imageSource, width, height, surface);
        }

        return RenderVisual(drawingVisual, width, height);
    }

    private static ImageSource CreateRisingGlowImageSource(ImageSource? imageSource, MediaBackdropSurface surface, int width, int height)
    {
        var colors = ExtractBackdropColors(imageSource);
        var drawingVisual = new DrawingVisual();

        using (var dc = drawingVisual.RenderOpen())
        {
            // 1. Base sólida oscura con tinte ambiental armónico
            DrawBackdropBase(dc, colors, width, height);

            if (imageSource != null)
            {
                // 2. Capa 2: Iluminación de Segunda Carátula proyectada como HALO INFERIOR (ascendente)
                var composition = ResolveArtworkComposition(2, surface);
                var risingMask = new LinearGradientBrush
                {
                    StartPoint = new Point(0.5, 1.0),
                    EndPoint = new Point(0.5, 0.0)
                };
                risingMask.GradientStops.Add(new GradientStop(Color.FromArgb(240, 255, 255, 255), 0.0));
                risingMask.GradientStops.Add(new GradientStop(Color.FromArgb(170, 255, 255, 255), 0.32));
                risingMask.GradientStops.Add(new GradientStop(Color.FromArgb(40, 255, 255, 255), 0.68));
                risingMask.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.95));
                risingMask.Freeze();

                dc.PushOpacityMask(risingMask);
                dc.PushOpacity(composition.FillOpacity);
                ImageBrush fillBrush = surface == MediaBackdropSurface.Taskbar
                    ? CreateImageBrush(imageSource, Stretch.UniformToFill)
                    : PageBackdropPositionService.CreateCenteredFillBrush(imageSource);
                dc.DrawRectangle(fillBrush, null, new Rect(0, 0, width, height));
                dc.Pop();
                dc.Pop();
            }

            // 3. Degradado ascendente y resplandor radial inferior
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0.5, 1.0),
                EndPoint = new Point(0.5, 0.0)
            };
            brush.GradientStops.Add(new GradientStop(WithAlpha(colors.Primary, 205), 0.0));
            brush.GradientStops.Add(new GradientStop(WithAlpha(colors.Secondary, 142), 0.28));
            brush.GradientStops.Add(new GradientStop(WithAlpha(colors.Accent, 70), 0.58));
            brush.GradientStops.Add(new GradientStop(WithAlpha(colors.Accent, 0), 0.95));
            brush.Freeze();

            dc.DrawRectangle(brush, null, new Rect(0, 0, width, height));
            DrawRadialGlow(dc, new Point(width * 0.5, height * 0.98), width * 0.70, height * 0.48, colors.Primary, 130, 0);

            // 4. Capa 1: Carátula central nítida con sombra ambiental suave
            DrawCenteredCoverArt(dc, imageSource, width, height, surface);
        }

        return RenderVisual(drawingVisual, width, height);
    }

    private static void DrawCenteredCoverArt(
        DrawingContext dc,
        ImageSource? imageSource,
        int width,
        int height,
        MediaBackdropSurface surface)
    {
        if (imageSource == null || surface == MediaBackdropSurface.Taskbar)
        {
            return;
        }

        (double sourceWidth, double sourceHeight) = ResolveImageDimensions(imageSource);
        double containedScale = surface == MediaBackdropSurface.Home ? 0.82 : 0.78;
        Rect artworkRect = PageBackdropPositionService.CalculateCenteredArtworkRect(
            sourceWidth,
            sourceHeight,
            new Rect(0, 0, width, height),
            containedScale);

        if (artworkRect.IsEmpty)
        {
            return;
        }

        // Sombra ambiental suave detrás de la carátula centrada para separarla del resplandor
        Point shadowCenter = new(
            artworkRect.X + (artworkRect.Width * 0.5),
            artworkRect.Y + (artworkRect.Height * 0.52));
        DrawRadialGlow(
            dc,
            shadowCenter,
            artworkRect.Width * 0.56,
            artworkRect.Height * 0.56,
            Color.FromRgb(0, 0, 0),
            95,
            30);

        double opacity = surface == MediaBackdropSurface.Home ? 0.88 : 0.85;
        dc.PushOpacity(opacity);
        dc.DrawImage(imageSource, artworkRect);
        dc.Pop();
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
            // 1. Base sólida oscura con tinte ambiental armónico
            DrawBackdropBase(dc, colors, width, height);

            // 2. Capa 2: Iluminación de Segunda Carátula como FONDO DIFUMINADO UNIFORME
            var composition = ResolveArtworkComposition(3, surface);
            ImageBrush fillBrush = surface == MediaBackdropSurface.Taskbar
                ? CreateImageBrush(imageSource, Stretch.UniformToFill)
                : PageBackdropPositionService.CreateCenteredFillBrush(imageSource);
            dc.PushOpacity(composition.FillOpacity);
            dc.DrawRectangle(fillBrush, null, new Rect(0, 0, width, height));
            dc.Pop();

            // 3. Overlay para contraste y legibilidad
            var theme = Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme();
            var readabilityOverlay = new SolidColorBrush(
                theme == Wpf.Ui.Appearance.ApplicationTheme.Dark
                    ? Color.FromArgb(42, 8, 8, 11)
                    : Color.FromArgb(55, 8, 8, 12));
            readabilityOverlay.Freeze();
            dc.DrawRectangle(readabilityOverlay, null, new Rect(0, 0, width, height));

            // 4. Capa 1: Carátula central nítida con sombra ambiental suave
            DrawCenteredCoverArt(dc, imageSource, width, height, surface);
        }

        return RenderVisual(drawingVisual, width, height);
    }

    #endregion

    #region Alchemy Compatibility Delegates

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
        => AlchemyBackdropRenderer.ComputeCoverArtJuliaFractalFrame(
            width, height, coverPixels, artW, artH, time, rotationAngle,
            bass, mid, treble, segmentCount, pixels, cancellationToken);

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
        => AlchemyBackdropRenderer.ComputeCoverArtJuliaFractalTunnelFrame(
            width, height, coverPixels, artW, artH, time, rotationAngle,
            bass, mid, treble, segmentCount, pixels, cancellationToken);

    internal static uint[] ExtractBitmapPixels(ImageSource? imageSource, out int width, out int height)
        => AlchemyBackdropRenderer.ExtractBitmapPixels(imageSource, out width, out height);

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
            const int SampleSize = 32;
            var scaleTransform = new ScaleTransform(
                (double)SampleSize / Math.Max(1, bitmapSource.PixelWidth),
                (double)SampleSize / Math.Max(1, bitmapSource.PixelHeight));
            scaleTransform.Freeze();

            var transformed = new TransformedBitmap(bitmapSource, scaleTransform);
            transformed.Freeze();

            var formatted = new FormatConvertedBitmap();
            formatted.BeginInit();
            formatted.Source = transformed;
            formatted.DestinationFormat = PixelFormats.Bgra32;
            formatted.EndInit();

            int stride = SampleSize * 4;
            int pixelLength = SampleSize * stride;
            byte[] pixels = rentedPixels = ArrayPool<byte>.Shared.Rent(pixelLength);
            formatted.CopyPixels(pixels, stride, 0);

            // Coarse quantization histogram to isolate dominant vibrant colors
            var buckets = new Dictionary<int, (double Weight, double R, double G, double B)>();
            for (int i = 0; i < pixelLength; i += 4)
            {
                byte b = pixels[i];
                byte g = pixels[i + 1];
                byte r = pixels[i + 2];
                byte a = pixels[i + 3];

                if (a < 150)
                {
                    continue;
                }

                var (chroma, lightness) = ThemeResourceHelper.AnalyzeColor(r, g, b);
                if (lightness < 0.05 || lightness > 0.95)
                {
                    continue;
                }

                int key = ((r >> 5) << 10) | ((g >> 5) << 5) | (b >> 5);
                double weight = 1.0 + (chroma * 2.5);

                if (!buckets.TryGetValue(key, out var current))
                {
                    current = default;
                }

                buckets[key] = (current.Weight + weight, current.R + (r * weight), current.G + (g * weight), current.B + (b * weight));
            }

            var dominantColors = new List<Color>();
            foreach (var s in buckets.Values)
            {
                if (s.Weight > 0)
                {
                    dominantColors.Add(NormalizeBackdropColor(Color.FromRgb(
                        (byte)Math.Clamp(s.R / s.Weight, 0, 255),
                        (byte)Math.Clamp(s.G / s.Weight, 0, 255),
                        (byte)Math.Clamp(s.B / s.Weight, 0, 255))));
                }
            }

            if (dominantColors.Count == 0)
            {
                return GetFallbackColors();
            }

            Color primary = dominantColors[0];
            Color secondary = default;
            double maxDist1 = -1;
            for (int i = 1; i < dominantColors.Count; i++)
            {
                double dist = ColorDistance(primary, dominantColors[i]);
                if (dist > maxDist1)
                {
                    maxDist1 = dist;
                    secondary = dominantColors[i];
                }
            }

            if (secondary == default || maxDist1 < 25)
            {
                secondary = ShiftColor(primary, 0.80, 20);
            }

            Color accent = default;
            double maxDist2 = -1;
            for (int i = 1; i < dominantColors.Count; i++)
            {
                if (dominantColors[i] == secondary) continue;
                double dist = ColorDistance(secondary, dominantColors[i]);
                if (dist > maxDist2)
                {
                    maxDist2 = dist;
                    accent = dominantColors[i];
                }
            }

            if (accent == default || maxDist2 < 25)
            {
                accent = ShiftColor(primary, 1.25, 40);
            }

            var result = new BackdropColors(primary, secondary, accent);
            _extractedColorsCache = (new WeakReference<ImageSource>(imageSource), result);
            return result;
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

    private static Color ShiftColor(Color c, double mult, byte offset)
        => Color.FromRgb(
            (byte)Math.Clamp((c.R * mult) + offset, 0, 255),
            (byte)Math.Clamp((c.G * mult) + (offset / 2), 0, 255),
            (byte)Math.Clamp((c.B * mult) + offset, 0, 255));

    private static Color NormalizeBackdropColor(Color color)
    {
        var theme = Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme();
        return theme == Wpf.Ui.Appearance.ApplicationTheme.Dark
            ? Color.FromRgb(
                (byte)Math.Clamp((color.R * 1.15) + 18, 0, 255),
                (byte)Math.Clamp((color.G * 1.15) + 18, 0, 255),
                (byte)Math.Clamp((color.B * 1.15) + 18, 0, 255))
            // En modo claro reducir más (75%) para obtener colores más profundos
            // que contrasten bien sobre la base oscura del backdrop.
            : Color.FromRgb(
                (byte)Math.Clamp(color.R * 0.75, 0, 255),
                (byte)Math.Clamp(color.G * 0.75, 0, 255),
                (byte)Math.Clamp(color.B * 0.75, 0, 255));
    }

    private static Color WithAlpha(Color color, byte alpha)
        => Color.FromArgb(alpha, color.R, color.G, color.B);

    private static double ColorDistance(Color a, Color b)
    {
        double dr = a.R - b.R;
        double dg = a.G - b.G;
        double db = a.B - b.B;
        return Math.Sqrt((dr * dr) + (dg * dg) + (db * db));
    }

    private static BackdropColors GetFallbackColors()
    {
        var theme = Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme();
        return theme == Wpf.Ui.Appearance.ApplicationTheme.Dark
            ? new BackdropColors(Color.FromRgb(70, 122, 190), Color.FromRgb(154, 76, 190), Color.FromRgb(48, 170, 158))
            : new BackdropColors(Color.FromRgb(70, 116, 176), Color.FromRgb(132, 80, 172), Color.FromRgb(50, 145, 140));
    }

    #endregion

    #region Layout & Composition Helpers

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
        if (surface == MediaBackdropSurface.Taskbar || maskKind == MediaBackdropMaskKind.None)
        {
            return null;
        }

        var theme = Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme();
        bool isLightHome = theme == Wpf.Ui.Appearance.ApplicationTheme.Light && surface == MediaBackdropSurface.Home;

        return maskKind switch
        {
            MediaBackdropMaskKind.CoverGlow => surface == MediaBackdropSurface.Home
                ? PageBackdropPositionService.CreateResponsiveHomePageOpacityMask(targetWidth, isLightHome)
                : CoverGlowFlyoutOpacityMask,
            MediaBackdropMaskKind.RisingGlow => isLightHome ? RisingGlowLightHomeOpacityMask : RisingGlowOpacityMask,
            _ => throw new ArgumentOutOfRangeException(nameof(maskKind))
        };
    }

    internal static void DrawArtworkComposition(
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

    private static void DrawBackdropBase(
        DrawingContext dc,
        BackdropColors colors,
        int width,
        int height)
    {
        var theme = Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme();
        // En modo claro se usa una base oscura profunda para que los glows
        // y degradados tengan alto contraste y saturación, sin lavarse de blanco.
        var baseColor = theme == Wpf.Ui.Appearance.ApplicationTheme.Dark
            ? Color.FromRgb(42, 44, 56)
            : Color.FromRgb(40, 42, 54);

        var baseBrush = new SolidColorBrush(baseColor);
        baseBrush.Freeze();
        dc.DrawRectangle(baseBrush, null, new Rect(0, 0, width, height));

        var tint = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1)
        };
        tint.GradientStops.Add(new GradientStop(WithAlpha(colors.Primary, theme == Wpf.Ui.Appearance.ApplicationTheme.Dark ? (byte)70 : (byte)70), 0.0));
        tint.GradientStops.Add(new GradientStop(WithAlpha(colors.Secondary, theme == Wpf.Ui.Appearance.ApplicationTheme.Dark ? (byte)52 : (byte)55), 0.52));
        tint.GradientStops.Add(new GradientStop(WithAlpha(colors.Accent, theme == Wpf.Ui.Appearance.ApplicationTheme.Dark ? (byte)38 : (byte)40), 1.0));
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

        int maxW = surface == MediaBackdropSurface.Taskbar ? TaskbarRenderWidth : MaxBackdropRenderWidth;
        int maxH = surface == MediaBackdropSurface.Taskbar ? TaskbarRenderHeight : MaxBackdropRenderHeight;

        double scale = Math.Min(1.0, Math.Min((double)maxW / targetWidth, (double)maxH / targetHeight));
        int width = Math.Clamp((int)Math.Ceiling(targetWidth * scale), 16, maxW);
        int height = Math.Clamp((int)Math.Ceiling(targetHeight * scale), 16, maxH);

        return surface == MediaBackdropSurface.Home
            ? (width, height)
            : (QuantizeSize(width), QuantizeSize(height));
    }

    private static int QuantizeSize(int value)
        => Math.Max(16, (int)Math.Ceiling(value / 16.0) * 16);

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

    private static Brush BuildRisingGlowOpacityMask(bool isLightHome = false)
    {
        var mask = new LinearGradientBrush
        {
            StartPoint = new Point(0.5, 1),
            EndPoint = new Point(0.5, 0),
            GradientStops =
            {
                new GradientStop(Colors.White, 0),
                new GradientStop(isLightHome ? Colors.White : Color.FromArgb(210, 255, 255, 255), 0.42),
                new GradientStop(isLightHome ? Colors.White : Color.FromArgb(35, 255, 255, 255), 0.82),
                new GradientStop(isLightHome ? Colors.White : Color.FromArgb(0, 255, 255, 255), 1)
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

            var fallbackBitmap = RenderVisual(drawingVisual, 400, 400);
            FallbackImageCache[theme] = fallbackBitmap;
            return fallbackBitmap;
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
