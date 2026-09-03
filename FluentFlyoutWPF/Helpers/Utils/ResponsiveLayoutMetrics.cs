using System;
using System.Windows;

namespace FluentFlyoutWPF.Helpers.Utils;

#region Responsive Layout Metric Calculations

public static class ResponsiveLayoutMetrics
{
    public const double CompactBreakpointWidth = 768.0;

    public static bool IsCompactLayout(double targetWidth)
        => targetWidth <= 0 || targetWidth < CompactBreakpointWidth;

    public static int ResolveGridColumns(double availableWidth)
    {
        if (!double.IsFinite(availableWidth) || availableWidth <= 0)
        {
            return 5;
        }

        if (availableWidth < 540) return 1;
        if (availableWidth < 800) return 2;
        if (availableWidth < 1100) return 3;
        return 5;
    }

    public static double GetPageMargin(double width) => width switch
    {
        < 760 => 12.0,
        < 1200 => 18.0,
        < 1700 => 24.0,
        _ => 28.0
    };

    public static Size FitWindowToWorkArea(
        double requestedWidth,
        double requestedHeight,
        double workAreaWidth,
        double workAreaHeight,
        double edgeGap = 24)
    {
        double safeWorkAreaWidth = NormalizeDimension(workAreaWidth, requestedWidth);
        double safeWorkAreaHeight = NormalizeDimension(workAreaHeight, requestedHeight);
        double availableWidth = Math.Max(1, safeWorkAreaWidth - edgeGap);
        double availableHeight = Math.Max(1, safeWorkAreaHeight - edgeGap);

        return new Size(
            Math.Min(NormalizeDimension(requestedWidth, availableWidth), availableWidth),
            Math.Min(NormalizeDimension(requestedHeight, availableHeight), availableHeight));
    }

    private static double NormalizeDimension(double value, double fallback)
        => double.IsFinite(value) && value > 0 ? value : Math.Max(1, fallback);
}

#endregion
