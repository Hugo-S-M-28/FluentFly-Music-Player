using System;
using System.Windows;
using System.Windows.Media;
using FluentFlyoutWPF.Helpers.Utils;

namespace FluentFlyoutWPF.Services;

/// <summary>
/// Service dedicated to position calculations, responsive center alignment,
/// and dynamic aspect-ratio sizing for the shared artwork backdrops.
/// </summary>
public static class PageBackdropPositionService
{
    #region Breakpoint Constants, Shared Masks & Stretch Policies

    public const double CompactBreakpointWidth = ResponsiveLayoutMetrics.CompactBreakpointWidth;

    /// <summary>
    /// Stretch policy for a bitmap that was already rendered at the final
    /// surface size with its artwork centered by this service. Fill avoids a
    /// second aspect-ratio crop in MainWindow and TaskbarWindow.
    /// </summary>
    public static Stretch CenteredRenderedBackdropStretch => Stretch.Fill;

    private static readonly RadialGradientBrush CompactHomeOpacityMask =
        BuildResponsiveHomePageOpacityMask(isCompact: true, isLightMode: false);
    private static readonly RadialGradientBrush WideHomeOpacityMask =
        BuildResponsiveHomePageOpacityMask(isCompact: false, isLightMode: false);
    private static readonly RadialGradientBrush CompactHomeLightOpacityMask =
        BuildResponsiveHomePageOpacityMask(isCompact: true, isLightMode: true);
    private static readonly RadialGradientBrush WideHomeLightOpacityMask =
        BuildResponsiveHomePageOpacityMask(isCompact: false, isLightMode: true);

    #endregion

    #region Responsive Layout & Glow Center Queries

    /// <summary>
    /// Determines whether the page is operating in compact responsive layout mode.
    /// </summary>
    public static bool IsCompactLayout(double targetWidth) =>
        ResponsiveLayoutMetrics.IsCompactLayout(targetWidth);

    /// <summary>
    /// Returns the normalized relative center point (X, Y) for radial glow backdrops on pages.
    /// In compact mode, X = 0.50 (centered behind cover art). In wide mode, X = 0.30 (left column).
    /// </summary>
    public static Point GetNormalizedGlowCenter(double targetWidth)
    {
        bool isCompact = IsCompactLayout(targetWidth);
        return new Point(isCompact ? 0.50 : 0.30, 0.54);
    }

    #endregion

    #region Procedural Dynamic Render Sizing

    /// <summary>
    /// Calculates dynamic render bitmap dimensions for procedural patterns (like Alchemy fractals or glow maps)
    /// matching the exact aspect ratio of the page without horizontal or vertical stretching.
    /// </summary>
    public static (int Width, int Height) CalculateDynamicRenderSize(double targetWidth, double targetHeight, int defaultBaseResolution = 360)
    {
        if (targetWidth <= 0 || targetHeight <= 0 || double.IsNaN(targetWidth) || double.IsNaN(targetHeight))
        {
            return (defaultBaseResolution, (int)Math.Round(defaultBaseResolution * (9.0 / 16.0)));
        }

        double aspectRatio = targetWidth / targetHeight;
        int width;
        int height;

        if (aspectRatio >= 1.0)
        {
            width = defaultBaseResolution;
            height = Math.Max(64, (int)Math.Round(defaultBaseResolution / aspectRatio));
        }
        else
        {
            height = defaultBaseResolution;
            width = Math.Max(64, (int)Math.Round(defaultBaseResolution * aspectRatio));
        }

        return (width, height);
    }

    #endregion

    #region Responsive Opacity Mask Factory

    /// <summary>
    /// Generates a responsive RadialGradientBrush opacity mask specifically tuned for page backgrounds,
    /// ensuring full-bleed coverage without truncating or cutting off the right side.
    /// </summary>
    public static RadialGradientBrush CreateResponsiveHomePageOpacityMask(double targetWidth, bool isLightMode = false)
    {
        bool isCompact = IsCompactLayout(targetWidth);
        return isLightMode
            ? (isCompact ? CompactHomeLightOpacityMask : WideHomeLightOpacityMask)
            : (isCompact ? CompactHomeOpacityMask : WideHomeOpacityMask);
    }

    private static RadialGradientBrush BuildResponsiveHomePageOpacityMask(bool isCompact, bool isLightMode = false)
    {
        double centerX = isCompact ? 0.50 : 0.30;

        var mask = new RadialGradientBrush
        {
            Center = new Point(centerX, 0.54),
            GradientOrigin = new Point(centerX, 0.54),
            RadiusX = isCompact ? 1.35 : 1.10,
            RadiusY = 1.20,
            GradientStops =
            {
                new GradientStop(Colors.White, 0.0),
                new GradientStop(isLightMode ? Colors.White : Color.FromArgb(240, 255, 255, 255), 0.55),
                new GradientStop(isLightMode ? Colors.White : Color.FromArgb(190, 255, 255, 255), 1.0)
            }
        };

        mask.Freeze();
        return mask;
    }

    #endregion

    #region Artwork Geometry & Uniform Rect Calculations

    /// <summary>
    /// Creates the artwork brush used by generated page backdrops.
    /// UniformToFill deliberately crops a tall view from both horizontal edges;
    /// centering here keeps the artwork's visual center aligned with the cover.
    /// </summary>
    public static ImageBrush CreateCenteredFillBrush(ImageSource imageSource)
    {
        ArgumentNullException.ThrowIfNull(imageSource);

        var brush = new ImageBrush(imageSource)
        {
            Stretch = Stretch.UniformToFill,
            AlignmentX = AlignmentX.Center,
            AlignmentY = AlignmentY.Center
        };
        RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality);
        RenderOptions.SetEdgeMode(brush, EdgeMode.Unspecified);
        brush.Freeze();
        return brush;
    }

    /// <summary>
    /// Determines whether the page must preserve the complete artwork instead
    /// of applying a fill crop on a tall, narrow viewport.
    /// </summary>
    public static bool ShouldUseContainedArtwork(
        double targetWidth,
        double targetHeight)
    {
        if (!double.IsFinite(targetWidth) ||
            !double.IsFinite(targetHeight) ||
            targetWidth <= 0 ||
            targetHeight <= 0)
        {
            return false;
        }

        return targetHeight / targetWidth >= 1.15;
    }

    /// <summary>
    /// Calculates the centered Uniform bounds for cover artwork on pages.
    /// </summary>
    public static Rect CalculateCenteredArtworkRect(
        double sourceWidth,
        double sourceHeight,
        Rect targetRect,
        double containedScale = 1.0)
    {
        if (!double.IsFinite(sourceWidth) ||
            !double.IsFinite(sourceHeight) ||
            sourceWidth <= 0 ||
            sourceHeight <= 0 ||
            targetRect.Width <= 0 ||
            targetRect.Height <= 0)
        {
            return Rect.Empty;
        }

        double normalizedScale = double.IsFinite(containedScale)
            ? Math.Clamp(containedScale, 0.1, 1.0)
            : 1.0;
        double scale = Math.Min(
            targetRect.Width / sourceWidth,
            targetRect.Height / sourceHeight) * normalizedScale;
        double width = sourceWidth * scale;
        double height = sourceHeight * scale;

        return new Rect(
            targetRect.X + ((targetRect.Width - width) * 0.5),
            targetRect.Y + ((targetRect.Height - height) * 0.5),
            width,
            height);
    }

    #endregion
}
