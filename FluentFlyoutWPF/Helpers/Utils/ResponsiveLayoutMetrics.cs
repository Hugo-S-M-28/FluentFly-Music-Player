using System;
using System.Windows;

namespace FluentFlyoutWPF.Helpers.Utils;

#region Responsive Layout Metric Calculations

public static class ResponsiveLayoutMetrics
{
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
