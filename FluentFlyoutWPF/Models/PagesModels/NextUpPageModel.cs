using System;

namespace FluentFlyoutWPF.Models.PagesModels;

public sealed record NextUpPageModel(
    int DefaultDisplayDurationMs = 4000,
    double PreferredWidth = 320,
    double PreferredHeight = 90)
{
    public int ValidateDuration(int durationMs) => Math.Clamp(durationMs, 0, 10000);

    public int ValidateAndClampDuration(string? textInput, int fallbackValue)
    {
        if (int.TryParse(textInput, out var result))
        {
            return ValidateDuration(result);
        }
        return ValidateDuration(fallbackValue);
    }
}
