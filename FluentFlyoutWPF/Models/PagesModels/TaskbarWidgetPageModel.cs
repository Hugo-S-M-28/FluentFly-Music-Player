using System;

namespace FluentFlyoutWPF.Models.PagesModels;

public sealed record TaskbarWidgetPageModel(
    double DefaultWidgetWidth = 240,
    double DefaultWidgetHeight = 44,
    double MinimumWidgetCornerRadius = 0,
    double MaximumWidgetCornerRadius = 24,
    int MinimumManualPadding = -9999,
    int MaximumManualPadding = 9999)
{
    public double ClampCornerRadius(double value) =>
        double.IsFinite(value)
            ? Math.Clamp(value, MinimumWidgetCornerRadius, MaximumWidgetCornerRadius)
            : MinimumWidgetCornerRadius;

    public int ValidateAndClampManualPadding(string? textInput, int fallbackValue)
    {
        if (int.TryParse(textInput, out var result))
        {
            return Math.Clamp(result, MinimumManualPadding, MaximumManualPadding);
        }
        return Math.Clamp(fallbackValue, MinimumManualPadding, MaximumManualPadding);
    }
}
